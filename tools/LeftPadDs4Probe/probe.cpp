#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <winsock2.h>
#include <windows.h>
#include <objbase.h>
#include <libvirtualhid/libvirtualhid.hpp>
#include <array>
#include <chrono>
#include <cmath>
#include <cstring>
#include <iostream>
#include <optional>
#include <stdexcept>
#include <string>

using namespace std::chrono_literals;
using Clock = std::chrono::steady_clock;
constexpr auto stopName = L"Local\\Rightpad.LeftDs4Probe.Stop";
constexpr std::array<unsigned char, 8> discoverHeader{'L','P','A','D',1,1,0,0};

void require(bool condition, const std::string& message) {
    if (!condition) throw std::runtime_error(message);
}

void checked(lvh::OperationStatus status) {
    require(status.ok(), status.message());
}

class Pad {
    std::unique_ptr<lvh::Runtime> runtime;
    std::unique_ptr<lvh::GamepadStateAdapter> adapter;
    lvh::GamepadState state{};
    std::optional<POINT> origin;
    std::optional<lvh::Stick> direction;
    lvh::Stick locked{};
public:
    explicit Pad(bool fake) {
        runtime = lvh::Runtime::create({.backend = fake ? lvh::BackendKind::fake : lvh::BackendKind::platform_default});
        require(runtime != nullptr, "Could not open runtime");
        auto created = lvh::GamepadStateAdapter::create(*runtime, {
            .profile = lvh::profiles::dualshock4(),
            .metadata = {.global_index = 1, .client_relative_index = 0,
                .client_type = lvh::ClientControllerType::playstation, .stable_id = "rightpad.leftpad.ds4.probe"}});
        checked(created.status);
        adapter = std::move(created.adapter);
        require(adapter && adapter->is_open(), "No DS4");
        if (!fake) {
            auto nodes = adapter->gamepad()->device_nodes();
            require(!nodes.empty() && !nodes.front().path.empty(), "No DS4 device node");
            std::cout << "DS4 node: " << nodes.front().path << std::endl;
        }
        reset();
    }
    void reset() {
        origin.reset();
        direction.reset();
        locked = {};
        state = {};
        checked(adapter->set_state(state));
    }
    bool aiming() const { return origin.has_value(); }
    void down(POINT cursor) {
        if (!origin) { origin = cursor; direction.reset(); }
    }
    void stick(lvh::Stick value) {
        if (state.left_stick.x == value.x && state.left_stick.y == value.y) return;
        state.left_stick = value;
        checked(adapter->set_state(state));
    }
    void sample(POINT cursor) {
        if (!origin) return;
        double x = double(cursor.x) - origin->x, y = double(origin->y) - cursor.y;
        double length = std::hypot(x, y);
        if (length > 2.0) {
            direction = lvh::Stick{float(x / length), float(y / length)};
            stick(*direction);
        } else stick(direction ? lvh::Stick{} : locked);
    }
    void up() {
        if (!origin) return;
        locked = direction.value_or(lvh::Stick{});
        origin.reset();
        direction.reset();
        stick(locked);
    }
    void stopMove() {
        origin.reset();
        direction.reset();
        locked = {};
        stick({});
    }
    auto submitted() const { return adapter->gamepad()->last_submitted_state(); }
    void button(lvh::GamepadButton button, bool pressed) {
        state.buttons.set(button, pressed);
        checked(adapter->set_state(state));
    }
};

POINT cursor() {
    POINT result{};
    require(GetCursorPos(&result), "Windows cursor unavailable");
    return result;
}

// Old Android OrderedMessageSender emits exactly these compact newline-delimited frames.
void frame(Pad& pad, const std::string& line) {
    if (line == R"({"button":"move","action":"down"})") { pad.down(cursor()); return; }
    if (line == R"({"button":"move","action":"up"})") { pad.up(); return; }
    if (line == R"({"button":"move","action":"stop"})") { pad.stopMove(); return; }
    static const std::pair<const char*,lvh::GamepadButton> faces[]{
        {"cross",lvh::GamepadButton::a},{"circle",lvh::GamepadButton::b},
        {"square",lvh::GamepadButton::x},{"triangle",lvh::GamepadButton::y}};
    for (auto [name, button] : faces) {
        auto prefix = std::string("{\"button\":\"") + name + "\",\"action\":\"";
        if (line == prefix + "down\"}") { pad.button(button,true); return; }
        if (line == prefix + "up\"}") { pad.button(button,false); return; }
    }
}

SOCKET listenOn(int port, int type) {
    SOCKET fd = socket(AF_INET,type,0);
    BOOL exclusive = TRUE;
    require(fd != INVALID_SOCKET && setsockopt(fd,SOL_SOCKET,SO_EXCLUSIVEADDRUSE,
        reinterpret_cast<char*>(&exclusive),sizeof(exclusive)) == 0,"Cannot open exclusive socket");
    sockaddr_in address{};
    address.sin_family = AF_INET;
    address.sin_port = htons(port);
    require(bind(fd,reinterpret_cast<sockaddr*>(&address),sizeof(address)) == 0,
        "Port unavailable: " + std::to_string(port));
    if (type == SOCK_STREAM) require(listen(fd,1) == 0,"TCP listen failed");
    return fd;
}

void serve(HANDLE stop) {
    WSADATA data{};
    require(WSAStartup(MAKEWORD(2,2),&data) == 0,"WSAStartup failed");
    SOCKET tcp = listenOn(8888,SOCK_STREAM), udp = listenOn(8889,SOCK_DGRAM);
    GUID id{};
    require(SUCCEEDED(CoCreateGuid(&id)), "Could not create discovery ID");
    Pad pad(false);
    SOCKET client = INVALID_SOCKET;
    sockaddr_in peer{};
    std::string partial;
    auto lastSeen = Clock::now();
    auto disconnect = [&] {
        if (client == INVALID_SOCKET) return;
        closesocket(client);
        client = INVALID_SOCKET;
        partial.clear();
        pad.reset();
        std::cout << "Phone disconnected, DS4 neutral" << std::endl;
    };
    std::cout << "Ready: discovery UDP 8889, controller TCP 8888" << std::endl;
    while (WaitForSingleObject(stop,0) == WAIT_TIMEOUT) {
        fd_set inputs;
        FD_ZERO(&inputs); FD_SET(tcp,&inputs); FD_SET(udp,&inputs);
        if (client != INVALID_SOCKET) FD_SET(client,&inputs);
        timeval delay{0,pad.aiming() ? 4000L : 100000L};
        require(select(0,&inputs,nullptr,nullptr,&delay) != SOCKET_ERROR,"select failed");
        if (FD_ISSET(udp,&inputs)) {
            sockaddr_in from{};
            int size = sizeof(from);
            unsigned char bytes[64]{};
            int n = recvfrom(udp,reinterpret_cast<char*>(bytes),sizeof(bytes),0,
                reinterpret_cast<sockaddr*>(&from),&size);
            if (n == 16 && std::memcmp(bytes,discoverHeader.data(),8) == 0) {
                bytes[5] = 2;
                std::memcpy(bytes+16,&id,16);
                bytes[32] = 8888 & 255; bytes[33] = 8888 >> 8; bytes[34] = 1;
                sendto(udp,reinterpret_cast<char*>(bytes),40,0,reinterpret_cast<sockaddr*>(&from),size);
                if (from.sin_addr.s_addr == peer.sin_addr.s_addr) lastSeen = Clock::now();
            }
        }
        if (client != INVALID_SOCKET && FD_ISSET(client,&inputs)) {
            char bytes[1024];
            int n = recv(client,bytes,sizeof(bytes),0);
            if (n <= 0) disconnect();
            else {
                lastSeen = Clock::now();
                for (int i=0; i<n; ++i) {
                    if (bytes[i]=='\n') { frame(pad,partial); partial.clear(); }
                    else if (partial.size() < 512) partial.push_back(bytes[i]);
                    else { disconnect(); break; }
                }
            }
        }
        if (FD_ISSET(tcp,&inputs)) {
            sockaddr_in next{};
            int size = sizeof(next);
            SOCKET accepted = accept(tcp,reinterpret_cast<sockaddr*>(&next),&size);
            if (accepted != INVALID_SOCKET) {
                disconnect();
                client = accepted;
                peer = next;
                lastSeen = Clock::now();
                std::cout << "Phone connected: " << inet_ntoa(peer.sin_addr) << std::endl;
            }
        }
        if (client != INVALID_SOCKET && Clock::now()-lastSeen > 5s) disconnect();
        if (pad.aiming()) pad.sample(cursor());
    }
    disconnect();
    closesocket(tcp); closesocket(udp);
    WSACleanup();
}

int main(int argc, char** argv) {
    try {
        if (argc == 2 && std::string(argv[1]) == "--self-test") {
            Pad pad(true);
            pad.down({10,10}); pad.sample({10,0}); pad.up();
            require(pad.submitted().left_stick.y == 1,"forward lock");
            frame(pad,R"({"button":"cross","action":"down"})");
            require(pad.submitted().left_stick.y == 1 && pad.submitted().buttons.test(lvh::GamepadButton::a),"button and stick");
            pad.down({10,10}); pad.up();
            require(pad.submitted().left_stick.y == 0,"stop");
            pad.reset();
            require(pad.submitted().buttons.raw_bits() == 0,"neutral");
            std::cout << "PASS fake DS4: forward lock, button, tap stop, reset\n";
        } else if (argc == 2 && std::string(argv[1]) == "--stop") {
            HANDLE stop = OpenEventW(EVENT_MODIFY_STATE,FALSE,stopName);
            require(stop && SetEvent(stop),"No running probe in this session");
            CloseHandle(stop);
        } else {
            require(argc == 1,"Usage: LeftPadDs4Probe [--self-test|--stop]");
            HANDLE stop = CreateEventW(nullptr,TRUE,FALSE,stopName);
            require(stop && GetLastError()!=ERROR_ALREADY_EXISTS,"Probe already running or unavailable");
            serve(stop);
            CloseHandle(stop);
        }
        return 0;
    } catch (const std::exception& error) {
        std::cerr << error.what() << std::endl;
        return 1;
    }
}

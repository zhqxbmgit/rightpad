#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#define DIRECTINPUT_VERSION 0x0800
#include <windows.h>
#include <dinput.h>
#include <wrl/client.h>
#include <array>
#include <chrono>
#include <cstdio>
#include <string>
#include <vector>

using Microsoft::WRL::ComPtr;
using Clock = std::chrono::steady_clock;

struct Pad {
    ComPtr<IDirectInputDevice8W> device;
    std::wstring name;
    DWORD product;
};
struct Inventory {
    IDirectInput8W* api;
    HWND window;
    std::vector<Pad> pads;
};

BOOL CALLBACK attach(const DIDEVICEINSTANCEW* info, void* opaque) {
    auto& list = *static_cast<Inventory*>(opaque);
    const DWORD product = info->guidProduct.Data1;
    if (product != MAKELONG(0x054c,0x05c4) && product != MAKELONG(0x045e,0x028e))
        return DIENUM_CONTINUE;
    ComPtr<IDirectInputDevice8W> device;
    HRESULT result = list.api->CreateDevice(info->guidInstance,&device,nullptr);
    if (SUCCEEDED(result)) result = device->SetDataFormat(&c_dfDIJoystick2);
    if (SUCCEEDED(result))
        result = device->SetCooperativeLevel(list.window,DISCL_NONEXCLUSIVE | DISCL_BACKGROUND);
    if (FAILED(result)) {
        std::fprintf(stderr,"setup %08lx: %08lx\n",product,static_cast<DWORD>(result));
        return DIENUM_CONTINUE;
    }
    list.pads.push_back({device,info->tszProductName,product});
    return DIENUM_CONTINUE;
}

std::string readPad(Pad& pad) {
    DIJOYSTATE2 state{};
    HRESULT result = pad.device->Poll();
    if (result == DIERR_NOTACQUIRED || result == DIERR_INPUTLOST) {
        result = pad.device->Acquire();
        if (SUCCEEDED(result)) result = pad.device->Poll();
    }
    if (SUCCEEDED(result)) result = pad.device->GetDeviceState(sizeof(state),&state);
    char value[96];
    if (FAILED(result)) {
        std::snprintf(value,sizeof(value),"err_%08lx,,",static_cast<DWORD>(result));
    } else {
        unsigned mask = 0;
        for (unsigned i=0; i<32; ++i) if (state.rgbButtons[i]&0x80) mask |= 1u<<i;
        std::snprintf(value,sizeof(value),"%ld,%ld,%08x",state.lX,state.lY,mask);
    }
    return value;
}

int main(int argc,char** argv) {
    const bool observeSpace = argc == 3 && std::string(argv[2]) == "--observe-w-space";
    const bool observeW = observeSpace || (argc == 3 && std::string(argv[2]) == "--observe-w");
    if (argc != 2 && !observeW) return 2;
    char* end=nullptr;
    long seconds=std::strtol(argv[1],&end,10);
    if (*end || seconds<1 || seconds>180) return 2;
    HWND window=CreateWindowExW(0,L"STATIC",L"LeftPad input observer",WS_POPUP,
                                0,0,1,1,nullptr,nullptr,GetModuleHandleW(nullptr),nullptr);
    if (!window) return 3;
    ComPtr<IDirectInput8W> api;
    if (FAILED(DirectInput8Create(GetModuleHandleW(nullptr),DIRECTINPUT_VERSION,IID_IDirectInput8W,
                                  reinterpret_cast<void**>(api.GetAddressOf()),nullptr))) return 4;
    Inventory list{api.Get(),window,{}};
    if (FAILED(api->EnumDevices(DI8DEVCLASS_GAMECTRL,attach,&list,DIEDFL_ATTACHEDONLY))) return 5;
    for (size_t i=0;i<list.pads.size();++i)
        std::fprintf(stderr,"pad%zu vid=%04x pid=%04x\n",i,LOWORD(list.pads[i].product),HIWORD(list.pads[i].product));
    if (list.pads.empty()) return 6;
    std::printf("time,foreground,cursorX,cursorY");
    for(size_t i=0;i<list.pads.size();++i) std::printf(",p%zuX,p%zuY,p%zuButtons",i,i,i);
    if (observeW) std::printf(",wDown");
    if (observeSpace) std::printf(",spaceDown");
    std::puts("");
    std::string previous;
    auto last=Clock::now()-std::chrono::seconds(1);
    const auto until=Clock::now()+std::chrono::seconds(seconds);
    while (Clock::now()<until) {
        MSG msg;
        while (PeekMessageW(&msg,nullptr,0,0,PM_REMOVE)) DispatchMessageW(&msg);
        std::string states;
        for(auto& pad:list.pads) states += ","+readPad(pad);
        if (observeW) states += (GetAsyncKeyState('W') & 0x8000) ? ",1" : ",0";
        if (observeSpace) states += (GetAsyncKeyState(VK_SPACE) & 0x8000) ? ",1" : ",0";
        if (states!=previous || Clock::now()-last>=std::chrono::milliseconds(40)) {
            POINT pos{};
            BOOL haveCursor=GetCursorPos(&pos);
            DWORD foreground=0;
            GetWindowThreadProcessId(GetForegroundWindow(),&foreground);
            SYSTEMTIME t; GetLocalTime(&t);
            std::printf("%02u:%02u:%02u.%03u,%lu,",t.wHour,t.wMinute,t.wSecond,t.wMilliseconds,foreground);
            if (haveCursor) std::printf("%ld,%ld",pos.x,pos.y); else std::printf(",");
            std::puts(states.c_str()); std::fflush(stdout);
            previous=states; last=Clock::now();
        }
        Sleep(3);
    }
    for(auto& p:list.pads) p.device->Unacquire();
    return 0;
}

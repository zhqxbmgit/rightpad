#include "Watch.h"
#include <atomic>
#include <vector>
#include <string>

namespace gamecheck {
#ifdef RP_PAIR
constexpr DWORD gameGuard=70000, sessionLimit=66000, simulatedCount=6420;
#else
constexpr DWORD gameGuard=16000, sessionLimit=12500, simulatedCount=1120;
#endif
#ifndef RP_SIMULATE
static bool TestSource(const Selected& s) noexcept {
    if (!s.pid || !s.process || GetProcessId(s.process)!=s.pid ||
        WaitForSingleObject(s.process,0)!=WAIT_TIMEOUT) return false;
    wchar_t ours[MAX_PATH]{},target[MAX_PATH]{};
    DWORD n=ARRAYSIZE(target);
    auto count=GetModuleFileNameW(nullptr,ours,ARRAYSIZE(ours));
    if (!count || count>=ARRAYSIZE(ours) ||
        !QueryFullProcessImageNameW(s.process,0,target,&n)) return false;
    auto last=wcsrchr(ours,L'\\');
    if (!last) return false;
    *last=0;
    return SUCCEEDED(StringCchCatW(ours,ARRAYSIZE(ours),L"\\CheckFrames.exe")) &&
        _wcsicmp(ours,target)==0;
}
#endif

// Expose only start ticks for successful presents after the session and
// consumer have both stopped. No addresses, process identities or images.
struct Capture {
    GuardProcess guard;
    Session session;
    HANDLE thread=nullptr;
    Packet begin{},first{};
    int64_t last=0;
    std::vector<int64_t> times;
    bool test=false,finished=false;
    std::atomic<int> invalid{0};
    bool Reject(int reason) noexcept { invalid.store(reason); return false; }
    Capture() { times.reserve(32768); }
    static bool ReceiveFrame(void* self,const Packet& p) noexcept {
        auto& c=*static_cast<Capture*>(self);
        if (p.ticks<c.last) return c.Reject(40);
        c.last=p.ticks;
        if (p.eventId==42 || p.eventId==55) {
            if (c.begin.eventId) return c.Reject(41);
            c.begin=p;
            return true;
        }
        if (!c.begin.eventId) return (!c.test && c.times.empty()) || c.Reject(40);
        Packet a=c.begin;
        c.begin={};
        if (a.thread!=p.thread || a.eventId+1!=p.eventId) return c.Reject(40);
        if (a.flags&1) return true;
        if (p.result || (a.flags&4) || c.times.size()>=32768) return c.Reject(42);
        if (!c.first.eventId) c.first=a;
        if (c.first.chain!=a.chain || c.first.eventId!=a.eventId) return c.Reject(43);
        if (c.first.flags!=a.flags || c.first.sync!=a.sync) return c.Reject(44);
        if (!c.times.empty() && c.times.back()>=a.ticks) return c.Reject(40);
        c.times.push_back(a.ticks);
        return true;
    }
    static bool Protect(void* ptr,const GUID& id,CONTROLTRACE_ID own) noexcept {
        auto& c=*static_cast<Capture*>(ptr);
        return own ? c.guard.Bind(own) : c.guard.Start(id,c.test?8000:gameGuard);
    }
    bool Start(const Selected& target,bool fixture) {
        test=fixture;
#ifdef RP_SIMULATE
        (void)target;
        GUID id{};
        return SUCCEEDED(CoCreateGuid(&id)) && Protect(this,id,0) && Protect(this,id,123);
#else
        if (Prepare(session,target,ReceiveFrame,this,Protect,fixture ? TestSource : VerifySelection)!=ERROR_SUCCESS)
            return false;
        thread=CreateThread(nullptr,0,[](LPVOID arg)->DWORD {
            return Consume(*static_cast<Session*>(arg));
        },&session,0,nullptr);
        if (!thread) {
            StopOwned(session);
            CloseTrace(session.reader);
            return false;
        }
        return true;
#endif
    }
    bool Running() const {
        return guard.Pulse() && !session.failed.load() &&
            (!thread || WaitForSingleObject(thread,0)==WAIT_TIMEOUT);
    }
    int Failure(int fallback) const {
        const int code=invalid.load();
        return code ? code : session.failed.load() ? 45 : fallback;
    }
    bool Finish() {
        if (finished) return false;
        finished=true;
        bool ok=Running();
#ifndef RP_SIMULATE
        if (!session.owner || StopOwned(session)!=ERROR_SUCCESS) ok=false;
        auto deadline=GetTickCount64()+2500;
        while(thread && WaitForSingleObject(thread,15)==WAIT_TIMEOUT && GetTickCount64()<deadline)
            guard.Pulse();
        if (thread && WaitForSingleObject(thread,0)!=WAIT_OBJECT_0) {
            // Never destroy a live callback context. The independent guard
            // has its own copy of the identity and a bounded deadline.
            ExitProcess(47);
        }
        if (thread) CloseHandle(thread);
        if (!thread || session.failed.load() || (test && begin.eventId)) ok=false;
#endif
        return guard.Finish(ok)==Watch::Released && ok;
    }
    ~Capture() {
        if (!finished && guard.child) Finish();
        if (!times.empty()) SecureZeroMemory(times.data(),times.size()*sizeof(int64_t));
    }
};

struct Channel {
    HANDLE io=INVALID_HANDLE_VALUE;
    ULONG controller{};
    ULONGLONG hard{};
    bool Send(const char* text) const {
        DWORD n=0,size=DWORD(strlen(text));
        return WriteFile(io,text,size,&n,nullptr) && n==size;
    }
    std::string Next(DWORD timeout,Capture* active=nullptr) const {
        auto end=GetTickCount64()+timeout;
        std::string text;
        while (GetTickCount64()<end && GetTickCount64()<hard && text.size()<100) {
            if (active && !active->Running()) return {};
            DWORD pending=0;
            if (!PeekNamedPipe(io,nullptr,0,nullptr,&pending,nullptr)) return {};
            if (!pending) { Sleep(active?5:15); continue; }
            char ch=0;
            if (!ReadFile(io,&ch,1,&pending,nullptr) || pending!=1) return {};
            if (ch=='\n') return text;
            if (ch<' ' || ch>'~') return {};
            text+=ch;
        }
        return {};
    }
    ~Channel() { if (io!=INVALID_HANDLE_VALUE) CloseHandle(io); }
};

struct Selection {
    Selected s{};
    ~Selection() { if(s.process) CloseHandle(s.process); }
    bool Load(const std::string& command,bool test) {
        unsigned long pid=0;
        unsigned long long window=0,created=0;
        int parsed=sscanf_s(command.c_str(),test?"TEST %lu":"GAME %lu %llu %llu",&pid,&window,&created);
        if (parsed!=(test?1:3) || !pid || (!test && (!window || !created))) return false;
        DWORD ours=0;
        if (!ProcessIdToSessionId(pid,&s.session) || !ProcessIdToSessionId(GetCurrentProcessId(),&ours) ||
            ours!=s.session || !ours) return false;
        s.window=reinterpret_cast<HWND>(window);
        s.pid=pid;
        s.created=created;
        s.process=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION|SYNCHRONIZE,FALSE,pid);
        return s.process!=nullptr;
    }
};

static bool Publish(Channel& pipe,const Capture& c) {
#ifdef RP_SIMULATE
    if (c.test) return pipe.Send("SIMULATED\n");
#endif
    if (c.times.empty()) return false;
    char line[80]{};
    sprintf_s(line,"DATA %zu %lld\n",c.times.size(),c.begin.ticks);
    if (!pipe.Send(line)) return false;
    std::string buffer;
    for (auto tick:c.times) {
        sprintf_s(line,"%lld\n",tick);
        buffer+=line;
    }
    return pipe.Send(buffer.c_str());
}

// This short foreground check is independent of the paired gameplay test.
// Only the first foreground acquisition is allowed to start a countdown.
struct Entry {
    ULONGLONG until, start=0, since=0;
    Cue previous=Unknown;
    bool menu=false,transition=false;
    enum { Wait=-1, Timeout=-2, Lost=-3, Go=0 };
    constexpr int Step(ULONGLONG now,bool front,Cue cue) {
        if (!start) {
            if (now>=until) return Timeout;
            if (!front) return Wait;
            start=now;
        }
        if (!front || now<start || now-start>=31500) return Lost;
        if (previous!=cue) { previous=cue; since=now; }
        if (cue==MenuCandidate && now-since>=250) menu=true;
        if (menu && cue==PlayCandidate && now-since>=400) transition=true;
        if (now-start>=30000) return Go;
        return int((30000-(now-start)+999)/1000);
    }
};

static_assert([] {
    Entry late{180000},expired{180000},lost{180000},signal{180000};
    return late.Step(179998,false,Unknown)==Entry::Wait &&
        late.Step(179999,true,Unknown)==30 && late.Step(209998,true,Unknown)==1 &&
        late.Step(209999,true,Unknown)==Entry::Go && !late.transition &&
        expired.Step(180000,true,PlayCandidate)==Entry::Timeout &&
        lost.Step(10,true,MenuCandidate)==30 && lost.Step(11,false,Unknown)==Entry::Lost &&
        signal.Step(10,true,MenuCandidate)==30 && signal.Step(260,true,MenuCandidate)==30 &&
        signal.Step(300,true,PlayCandidate)==30 && signal.Step(700,true,PlayCandidate)==30 &&
        signal.transition && signal.Step(30010,true,PlayCandidate)==Entry::Go;
}());

static int Run(Channel& pipe) {
    if (!ExerciseGuard()) return 20;
    if (!pipe.Send("GUARD\n")) return 21;
    {
        Selection test;
        if (!test.Load(pipe.Next(15000),true)) return 22;
        Capture c;
        if (!c.Start(test.s,true) || !pipe.Send("GO\n")) return 23;
        if (pipe.Next(6000,&c)!="DRAIN" || !c.Finish()) return 24;
        if (!Publish(pipe,c)) return 25;
    }
    if (pipe.Next(5000)!="VERIFIED" || !pipe.Send("READY\n")) return 26;
    Selection game;
    auto request=pipe.Next(900000);
    if (request=="QUIT") return 0;
#ifdef RP_SIMULATE
    if (request!="GAME 30 20 40") return 28;
#else
    if (!game.Load(request,false)) return 28;
#endif
    Entry entry{GetTickCount64()+180000};
    if (!pipe.Send("ARMED\n")) return 27;
    for (;;) {
        auto cmd=pipe.Next(500);
        if (cmd=="QUIT") return 0;
        if (cmd!="P") return 30;
        Cue cue=Unknown;
#ifdef RP_SIMULATE
        const bool front=GetTickCount64()+179400>=entry.until;
#else
        DWORD pid=0;
        if (WaitForSingleObject(game.s.process,0)!=WAIT_TIMEOUT ||
            !GetWindowThreadProcessId(game.s.window,&pid) || pid!=game.s.pid) return 31;
        const bool front=GetForegroundWindow()==game.s.window;
        if (front) {
            if (!VerifySelection(game.s)) return 31;
            if (!ReadCue(game.s,cue)) cue=Unknown;
            if (!Matches(game.s)) return 31;
        }
#endif
        const int left=entry.Step(GetTickCount64(),front,cue);
        if (left==Entry::Timeout) return 29;
        if (left==Entry::Lost) return 31;
        if (left==Entry::Go) break;
        char line[24]="WAIT\n";
        if (left>0) sprintf_s(line,"PREP %d\n",left);
        if (!pipe.Send(line)) return 32;
    }
#ifdef RP_PAIR
    Packet baseline{};
    for (int pass=0;pass<2;++pass) {
        if (pass) {
            // No provider runs across the transition. The second workload
            // starts only after both sides accepted a complete first pass.
            if (pipe.Next(500)!="NEXT") return 48;
#ifndef RP_SIMULATE
            if (!VerifySelection(game.s)) return 35;
#endif
            if (!pipe.Send("PREPARE\n")) return 36;
            const auto limit=GetTickCount64()+25000;
            for (;;) {
                auto cmd=pipe.Next(500);
                if (GetTickCount64()>=limit) return 49;
#ifndef RP_SIMULATE
                if (!VerifySelection(game.s)) return 35;
#endif
                if (cmd=="ON") break;
                if (cmd!="P" || !pipe.Send("ALIVE\n")) return 36;
            }
        }
#endif
    Capture c;
    if (!c.Start(game.s,false)) return 33;
#ifdef RP_SIMULATE
    LARGE_INTEGER first{},hz{};
    QueryPerformanceFrequency(&hz);
    QueryPerformanceCounter(&first);
#endif
    if (!pipe.Send(entry.transition?"START 1\n":"START 0\n")) return 33;
    const auto deadline=GetTickCount64()+sessionLimit;
    for (;;) {
        auto cmd=pipe.Next(500,&c);
        if (cmd=="QUIT") return 0;
        if (GetTickCount64()>=deadline) return c.Failure(34);
#ifndef RP_SIMULATE
        if (!VerifySelection(game.s)) return 35;
#endif
        if (cmd=="DRAIN") break;
        if (cmd!="P" || !pipe.Send("ACTIVE\n")) return c.Failure(36);
    }
#ifdef RP_SIMULATE
    for (DWORD i=0;i<simulatedCount;i++) {
        Packet a{first.QuadPart+i*hz.QuadPart/100,120,7,42,0,0,0,0};
        Packet b{a.ticks+3,0,7,43,0,0,0,0};
        if (!Capture::ReceiveFrame(&c,a) || !Capture::ReceiveFrame(&c,b)) return 37;
    }
#endif
    if (!c.Finish()) return c.Failure(37);
#ifndef RP_SIMULATE
    if (!VerifySelection(game.s)) return 35;
#endif
#ifdef RP_PAIR
    if (!c.first.eventId) return 38;
    if (!pass) baseline=c.first;
    else if (baseline.chain!=c.first.chain || baseline.eventId!=c.first.eventId ||
        baseline.flags!=c.first.flags || baseline.sync!=c.first.sync) return 50;
#endif
    if (!Publish(pipe,c)) return 38;
#ifdef RP_PAIR
    }
#endif
    return 0;
}
}

int wmain(int argc,wchar_t** argv) {
    using namespace gamecheck;
    SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_SYSTEM32);
    if (argc==4 && !wcscmp(argv[1],L"--watch"))
        return WatchOwned(reinterpret_cast<HANDLE>(_wcstoui64(argv[2],nullptr,10)),
                          reinterpret_cast<HANDLE>(_wcstoui64(argv[3],nullptr,10)));
    if (argc!=3 || wcscmp(argv[1],L"--once") || wcslen(argv[2])!=32 ||
        wcsspn(argv[2],L"0123456789abcdef")!=32) return 64;
    wchar_t name[128]{};
    if (FAILED(StringCchPrintfW(name,ARRAYSIZE(name),L"\\\\.\\pipe\\Rightpad.GameCheck.%s",argv[2]))) return 64;
    Channel pipe;
    pipe.hard=GetTickCount64()+1300000;
    pipe.io=CreateFileW(name,GENERIC_READ|GENERIC_WRITE,0,nullptr,OPEN_EXISTING,
        SECURITY_SQOS_PRESENT|SECURITY_ANONYMOUS,nullptr);
    if (pipe.io==INVALID_HANDLE_VALUE || !GetNamedPipeServerProcessId(pipe.io,&pipe.controller)) return 65;
    return Run(pipe);
}

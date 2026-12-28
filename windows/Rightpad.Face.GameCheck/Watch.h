#pragma once
#include "../Rightpad.Face.GameProbe/WindowsSource.cpp"
#include <memory>
#include <cstdio>

namespace gamecheck {
using namespace gameprobe;

// Unnamed objects. Only this copy of the program and its child share them.
// The child can query/release only a newly agreed Rightpad.GameProbe GUID.
struct Link {
    GUID id;
    volatile LONG armed, bound, done, proof;
    volatile LONG64 handle, pulse;
    DWORD duration;
};
inline LONG Read(volatile LONG& n) { return InterlockedCompareExchange(&n,0,0); }
inline LONG64 Read(volatile LONG64& n) { return InterlockedCompareExchange64(&n,0,0); }

inline int WatchOwned(HANDLE mapping,HANDLE owner) {
    auto* link=static_cast<Link*>(MapViewOfFile(mapping,FILE_MAP_WRITE,0,0,sizeof(Link)));
    if (!link || !GetProcessId(owner) || WaitForSingleObject(owner,0)!=WAIT_TIMEOUT) return 61;
    Guard guard;
    auto now=GetTickCount64();
#ifdef RP_PAIR
    constexpr DWORD cap=70000;
#else
    constexpr DWORD cap=17000;
#endif
    if (!link->duration || link->duration>cap || !guard.Arm(link->id,now,now+link->duration)) return 62;
    auto last=Read(link->pulse);
    InterlockedExchange(&link->armed,1);
    Watch proof=Watch::Active;
    while (proof==Watch::Active) {
        auto value=Read(link->pulse);
        auto id=Read(link->handle);
        if (id && !guard.known) {
            if (!guard.Bind(CONTROLTRACE_ID(id))) break;
            InterlockedExchange(&link->bound,1);
        }
        bool alive=WaitForSingleObject(owner,0)==WAIT_TIMEOUT;
        bool closed=Read(link->done)==1;
#ifdef RP_SIMULATE
        struct Virtual {
            bool open;
            Lookup Query(const GUID& token,Observed& actual) const {
                actual={token,123};
                return open ? Lookup::Found : Lookup::Gone;
            }
            void Stop(CONTROLTRACE_ID) { open=false; }
        } v{!closed};
        proof=guard.Poll(v,GetTickCount64(),value!=last,alive,closed);
#else
        proof=VerifyRelease(guard,GetTickCount64(),value!=last,alive,closed);
#endif
        last=value;
        if (proof==Watch::Active) Sleep(15);
    }
    InterlockedExchange(&link->proof,LONG(proof));
    UnmapViewOfFile(link);
    CloseHandle(mapping);
    CloseHandle(owner);
    return proof==Watch::Active ? 63 : 0;
}

struct GuardProcess {
    HANDLE mapping{},child{};
    Link* link{};
    bool Pulse() const {
        if (!child || WaitForSingleObject(child,0)!=WAIT_TIMEOUT || Read(link->proof)) return false;
        InterlockedIncrement64(&link->pulse);
        return true;
    }
    bool Wait(volatile LONG& value) const {
        auto until=GetTickCount64()+1500;
        while (!Read(value) && GetTickCount64()<until && Pulse()) Sleep(3);
        return Read(value)==1 && Pulse();
    }
    bool Start(const GUID& id,DWORD duration) {
        if (link) return false;
        SECURITY_ATTRIBUTES sa{sizeof(sa),nullptr,TRUE};
        mapping=CreateFileMappingW(INVALID_HANDLE_VALUE,&sa,PAGE_READWRITE,0,sizeof(Link),nullptr);
        if (!mapping) return false;
        link=static_cast<Link*>(MapViewOfFile(mapping,FILE_MAP_WRITE,0,0,sizeof(Link)));
        if (!link) return false;
        link->id=id;
        link->duration=duration;
        HANDLE parent=OpenProcess(SYNCHRONIZE|PROCESS_QUERY_LIMITED_INFORMATION,TRUE,GetCurrentProcessId());
        if (!parent) return false;
        wchar_t image[MAX_PATH]{},line[768]{};
        STARTUPINFOW si{};
        si.cb=sizeof(si);
        PROCESS_INFORMATION pi{};
        const DWORD n=GetModuleFileNameW(nullptr,image,ARRAYSIZE(image));
        bool ok=n && n<ARRAYSIZE(image) &&
            SUCCEEDED(StringCchPrintfW(line,ARRAYSIZE(line),L"\"%s\" --watch %llu %llu",
                image,reinterpret_cast<UINT_PTR>(mapping),reinterpret_cast<UINT_PTR>(parent))) &&
            CreateProcessW(image,line,nullptr,nullptr,TRUE,CREATE_NO_WINDOW,nullptr,nullptr,&si,&pi);
        CloseHandle(parent);
        SetHandleInformation(mapping,HANDLE_FLAG_INHERIT,0);
        if (!ok) return false;
        CloseHandle(pi.hThread);
        child=pi.hProcess;
        return Wait(link->armed);
    }
    bool Bind(CONTROLTRACE_ID trace) const {
        if (!trace || !Pulse()) return false;
        InterlockedExchange64(&link->handle,LONG64(trace));
        return Wait(link->bound);
    }
    Watch Finish(bool clean) const {
        if (!child) return Watch::Unconfirmed;
        if (clean) InterlockedExchange(&link->done,1);
        DWORD exit=1;
        if (WaitForSingleObject(child,3500)!=WAIT_OBJECT_0 ||
            !GetExitCodeProcess(child,&exit) || exit) return Watch::Unconfirmed;
        return Watch(Read(link->proof));
    }
    ~GuardProcess() {
        if (child) { WaitForSingleObject(child,3500); CloseHandle(child); }
        if (link) UnmapViewOfFile(link);
        if (mapping) CloseHandle(mapping);
    }
};

inline bool ExerciseGuard() {
    GUID token{};
    GuardProcess guard;
    if (FAILED(CoCreateGuid(&token)) || !guard.Start(token,3500)) return false;
#ifdef RP_SIMULATE
    return guard.Bind(123) && guard.Finish(false)==Watch::Recovered;
#else
    wchar_t name[128]{};
    TraceProps data;
    data.props.Wnode.Guid=token;
    CONTROLTRACE_ID own=0;
    if (!NameOf(token,name) || StartTraceW(&own,name,&data.props)!=ERROR_SUCCESS) return false;
    // Empty session, no provider. Withhold heartbeat to test actual rescue.
    bool ok=guard.Bind(own) && guard.Finish(false)==Watch::Recovered;
    Rescue rescue;
    Observed check;
    if (rescue.Query(token,check)!=Lookup::Gone) {
        TraceProps out;
        ControlTraceW(own,nullptr,&out.props,EVENT_TRACE_CONTROL_STOP);
        return false;
    }
    return ok;
#endif
}
}

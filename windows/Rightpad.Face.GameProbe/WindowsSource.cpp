// GameProbe compiles only. The separately approved GameCheck owner supplies
// target verification, a deadline, a stop guard and a consumer thread.
#include "Decode.h"
#include "SessionGuard.h"
#include <atomic>
#include <objbase.h>
#include <cwchar>
#include <strsafe.h>

namespace gameprobe {
struct Selected {
    HWND window;
    DWORD pid, session;
    uint64_t created;
    HANDLE process; // borrowed query/synchronise handle held by the owner
};

static bool Matches(const Selected& s) noexcept {
    DWORD pid=0,session=0,ours=0;
    FILETIME born{},exit{},kernel{},user{};
    if (!s.window || !s.pid || !s.process || !s.created || s.window!=GetForegroundWindow() ||
        !IsWindowVisible(s.window) || IsIconic(s.window) ||
        !GetWindowThreadProcessId(s.window,&pid) || pid!=s.pid || GetProcessId(s.process)!=pid ||
        !ProcessIdToSessionId(pid,&session) || session!=s.session ||
        !ProcessIdToSessionId(GetCurrentProcessId(),&ours) || session!=ours ||
        WaitForSingleObject(s.process,0)!=WAIT_TIMEOUT ||
        !GetProcessTimes(s.process,&born,&exit,&kernel,&user)) return false;
    return ((uint64_t(born.dwHighDateTime)<<32)|born.dwLowDateTime)==s.created;
}

bool VerifySelection(const Selected& s) noexcept {
    if (!Matches(s)) return false;
    wchar_t name[2048]{};
    DWORD count=ARRAYSIZE(name);
    bool valid=false;
    if (QueryFullProcessImageNameW(s.process,0,name,&count)) {
        const wchar_t* last=std::wcsrchr(name,L'\\');
        valid=last && _wcsicmp(last+1,L"Cyberpunk2077.exe")==0;
    }
    SecureZeroMemory(name,sizeof(name));
    return valid && Matches(s);
}

bool ReadCue(const Selected& s,Cue& cue) noexcept {
    cue=Unknown;
    if (!Matches(s)) return false;
    POINT origin{};
    RECT client{},clip{};
    CURSORINFO info{};
    info.cbSize=sizeof(info);
    if (!GetClientRect(s.window,&client) || !ClientToScreen(s.window,&origin) ||
        !GetClipCursor(&clip) || !GetCursorInfo(&info) || !Matches(s)) return false;
    OffsetRect(&client,origin.x,origin.y);
    LONG left=GetSystemMetrics(SM_XVIRTUALSCREEN),top=GetSystemMetrics(SM_YVIRTUALSCREEN);
    RECT desktop{left,top,left+GetSystemMetrics(SM_CXVIRTUALSCREEN),top+GetSystemMetrics(SM_CYVIRTUALSCREEN)};
    cue=Classify(desktop,client,clip,info.flags);
    return true;
}

struct TraceProps {
    EVENT_TRACE_PROPERTIES props{};
    wchar_t name[128]{};
    wchar_t noFile[128]{};
    TraceProps() noexcept {
        props.Wnode.BufferSize=sizeof(TraceProps);
        props.Wnode.Flags=WNODE_FLAG_TRACED_GUID;
        props.Wnode.ClientContext=1; // QPC
        props.BufferSize=64;
        props.MinimumBuffers=4;
        props.MaximumBuffers=64;
        props.FlushTimer=1;
        props.LogFileMode=EVENT_TRACE_REAL_TIME_MODE | EVENT_TRACE_INDEPENDENT_SESSION_MODE;
        props.LoggerNameOffset=offsetof(TraceProps,name);
    }
};

static bool NameOf(const GUID& id,wchar_t (&name)[128]) noexcept {
    wchar_t tag[42]{};
    return !IsEqualGUID(id,GUID{}) && StringFromGUID2(id,tag,ARRAYSIZE(tag)) &&
        SUCCEEDED(StringCchPrintfW(name,ARRAYSIZE(name),L"Rightpad.GameProbe.%s",tag));
}

// For the independent guard only. Query exactly the token agreed before
// creation. No session enumeration, no stopping by name or by a stale PID.
struct Rescue {
    Lookup Query(const GUID& token,Observed& actual) noexcept {
        wchar_t name[128]{};
        if (!NameOf(token,name)) return Lookup::Failed;
        TraceProps out;
        out.props.LogFileNameOffset=offsetof(TraceProps,noFile);
        ULONG code=ControlTraceW(0,name,&out.props,EVENT_TRACE_CONTROL_QUERY);
        if (code==ERROR_WMI_INSTANCE_NOT_FOUND) return Lookup::Gone;
        if (code!=ERROR_SUCCESS) return Lookup::Failed;
        actual={out.props.Wnode.Guid,out.props.Wnode.HistoricalContext};
        return Lookup::Found;
    }
    void Stop(CONTROLTRACE_ID owned) noexcept {
        TraceProps out;
        ControlTraceW(owned,nullptr,&out.props,EVENT_TRACE_CONTROL_STOP);
    }
};

Watch VerifyRelease(Guard& guard,uint64_t ms,bool fresh,bool alive,bool closed) noexcept {
    Rescue rescue;
    return guard.Poll(rescue,ms,fresh,alive,closed);
}

using Receive=bool (*)(void*,const Packet&) noexcept;
// Future host supplies the already-verified private guard channel. If the
// guard cannot acknowledge both creation intent and ownership, fail closed.
using Acknowledge=bool (*)(void*,const GUID&,CONTROLTRACE_ID) noexcept;

struct Session {
    DWORD pid=0;
    CONTROLTRACE_ID owner=0;
    PROCESSTRACE_HANDLE reader=INVALID_PROCESSTRACE_HANDLE;
    std::atomic<bool> failed=false;
    Receive emit=nullptr;
    void* context=nullptr;
    wchar_t name[128]{};
    EVENT_TRACE_LOGFILEW stream{};
};

static void WINAPI OnEvent(EVENT_RECORD* r) noexcept {
    auto* s=static_cast<Session*>(r->UserContext);
    if (!s || s->failed.load()) return;
    Packet packet{};
    const auto status=Decode(*r,s->pid,packet);
    if (status==Bad || (status==Accepted && !s->emit(s->context,packet))) s->failed=true;
}

static ULONG WINAPI OnBuffer(EVENT_TRACE_LOGFILEW* stream) noexcept {
    auto* s=static_cast<Session*>(stream->Context);
    if (!s) return FALSE;
    if (stream->EventsLost) s->failed=true;
    return !s->failed.load();
}

// Only stop our freshly created session, by handle, never by an external name.
// Check loss counters before discarding the handle. The reader must then drain
// and join before its state, delegate or cancellation token can be released.
ULONG StopOwned(Session& s) noexcept {
    if (!s.owner) return ERROR_INVALID_HANDLE;
    TraceProps data;
    const ULONG code=ControlTraceW(s.owner,nullptr,&data.props,EVENT_TRACE_CONTROL_STOP);
    if (code==ERROR_SUCCESS || code==ERROR_WMI_INSTANCE_NOT_FOUND) s.owner=0;
    if (code!=ERROR_SUCCESS || data.props.EventsLost || data.props.RealTimeBuffersLost ||
        data.props.LogBuffersLost) s.failed=true;
    return code;
}

using Validate=bool (*)(const Selected&) noexcept;
ULONG Prepare(Session& s,const Selected& selected,Receive emit,void* context,Acknowledge ack,
              Validate valid=VerifySelection) noexcept {
    if (s.pid || !emit || !context || !ack || !valid || !valid(selected)) return ERROR_INVALID_PARAMETER;
    s.pid=selected.pid;
    s.emit=emit;
    s.context=context;
    TraceProps data;
    GUID id{};
    if (FAILED(CoCreateGuid(&id)) || !NameOf(id,s.name)) return ERROR_INVALID_DATA;
    if (!ack(context,id,0) || !valid(selected)) return ERROR_CANCELLED;
    data.props.Wnode.Guid=id;
    CONTROLTRACE_ID own=0;
    ULONG code=StartTraceW(&own,s.name,&data.props);
    if (code!=ERROR_SUCCESS) return code; // no takeover or fallback
    s.owner=own;
    if (!ack(context,id,own) || !valid(selected)) {
        StopOwned(s);
        return ERROR_CANCELLED;
    }
    s.stream.LoggerName=s.name;
    s.stream.ProcessTraceMode=PROCESS_TRACE_MODE_REAL_TIME | PROCESS_TRACE_MODE_EVENT_RECORD |
        PROCESS_TRACE_MODE_RAW_TIMESTAMP;
    s.stream.EventRecordCallback=&OnEvent;
    s.stream.BufferCallback=&OnBuffer;
    s.stream.Context=&s;
    s.reader=OpenTraceW(&s.stream);
    if (s.reader==INVALID_PROCESSTRACE_HANDLE) {
        code=GetLastError();
        StopOwned(s);
        return code ? code : ERROR_INVALID_HANDLE;
    }
    Filter only(s.pid);
    code=valid(selected) ? EnableTraceEx2(s.owner,&Dxgi,EVENT_CONTROL_CODE_ENABLE_PROVIDER,
        TRACE_LEVEL_VERBOSE,2,0,1000,&only.settings) : ERROR_CANCELLED;
    if (code!=ERROR_SUCCESS) {
        StopOwned(s);
        CloseTrace(s.reader);
        s.reader=INVALID_PROCESSTRACE_HANDLE;
        s.failed=true;
    }
    return code;
}

ULONG Consume(Session& s) noexcept {
    if (s.reader==INVALID_PROCESSTRACE_HANDLE) return ERROR_INVALID_HANDLE;
    auto reader=s.reader;
    const ULONG code=ProcessTrace(&reader,1,nullptr,nullptr);
    if (CloseTrace(reader)!=ERROR_SUCCESS || code!=ERROR_SUCCESS) s.failed=true;
    s.reader=INVALID_PROCESSTRACE_HANDLE;
    return code;
}
}

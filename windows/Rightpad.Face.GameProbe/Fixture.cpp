#include "Decode.h"
#include "SessionGuard.h"
// Only this DLL enters the fixture kit. It has no live source or OS sampling.
extern "C" __declspec(dllexport) int Replay(ULONG pid, ULONG sender, ULONG tid, USHORT id,
    int64_t ticks, const void* data, USHORT length, ULONG defect, Packet* output) noexcept {
    if (!pid || !output) return Bad;
    Filter filter(pid);
    if (filter.settings.FilterDescCount!=2 || filter.ids.events[3]!=56 ||
        filter.descriptors[0].Type!=EVENT_FILTER_TYPE_PID ||
        filter.descriptors[1].Type!=EVENT_FILTER_TYPE_EVENT_ID) return Bad;
    EVENT_RECORD r{};
    auto& h=r.EventHeader;
    h.ProviderId=Dxgi;
    h.ProcessId=sender;
    h.ThreadId=tid;
    h.TimeStamp.QuadPart=ticks;
    h.Flags=EVENT_HEADER_FLAG_64_BIT_HEADER;
    h.EventDescriptor={id,0,16,0,static_cast<UCHAR>(id==42 || id==55 ? 1:2),
        static_cast<USHORT>(id==42 || id==43 ? 9:14),0x8000000000000002ULL};
    switch (defect) {
        case 0:break;
        case 1:h.ProviderId={};break;
        case 2:h.EventDescriptor.Version=1;break;
        case 3:h.EventDescriptor.Opcode=0;break;
        case 4:h.Flags=EVENT_HEADER_FLAG_32_BIT_HEADER;break;
        case 5:h.EventDescriptor.Task=80;break;
        case 6:h.EventDescriptor.Channel=17;break;
        default:return Bad;
    }
    r.UserData=const_cast<void*>(data);
    r.UserDataLength=length;
    return Decode(r,pid,*output);
}

extern "C" __declspec(dllexport) int RectangleCue(const RECT* desktop,const RECT* client,
    const RECT* clip,DWORD flags) noexcept {
    return Classify(*desktop,*client,*clip,flags);
}

namespace gameprobe {
// Pure in-memory transport. No library calls, identifiers or handles from the OS.
struct Mock {
    Observed item{};
    bool present=true, fault=false;
    unsigned refused=0, stops=0, queries=0;
    Lookup Query(const GUID&,Observed& actual) noexcept {
        ++queries;
        if (fault) return Lookup::Failed;
        actual=item;
        return present ? Lookup::Found : Lookup::Gone;
    }
    void Stop(CONTROLTRACE_ID id) noexcept {
        if (id!=100) { stops=100; return; }
        if (++stops>refused) present=false;
    }
};

extern "C" __declspec(dllexport) int CheckGuard(unsigned scenario,unsigned* stops) noexcept {
    if (!stops || scenario>12) return -1;
    Guard g;
    const GUID ours{777,333,888,{}};
    Mock source{{ours,100}};
    if (g.Arm({},100,200) || g.Arm(ours,100,70101) || !g.Arm(ours,100,66100) ||
        g.Arm(ours,100,66100) || g.Bind(0)) return -1;
    if (scenario!=2 && (!g.Bind(100) || g.Bind(101))) return -1;
    bool alive=false, closed=false;
    uint64_t now=120;
    switch (scenario) {
        case 0: alive=true; closed=true; source.present=false; break;
        case 1: break; // owner lost
        case 2: break; // owner lost between start and receipt
        case 3: source.item.token={}; break;
        case 4: source.item.handle=101; break;
        case 5: source.refused=1; break;
        case 6: source.refused=3; break;
        case 7: source.fault=true; break;
        case 8: alive=true; now=600; break;
        case 9: alive=true; now=99; break;
        case 10: alive=true; closed=true; break;
        case 11:
            for (uint64_t t=200;t<66100;t+=100)
                if (g.Poll(source,t,true,true,false)!=Watch::Active) return -1;
            alive=true; now=66100; break;
        case 12: source.present=false; break;
    }
    if (source.queries || (scenario==8 && g.Poll(source,599,false,true,false)!=Watch::Active)) return -1;
    Watch result=g.Poll(source,now,true,alive,closed);
    if (result==Watch::Active || g.Bind(100)) return -1;
    unsigned seen=source.queries;
    if (g.Poll(source,now+100,true,true,false)!=result || source.queries!=seen) return -1;
    *stops=source.stops;
    return int(result);
}

// Single serial test owner, with a fake ledger in this process only.
// The other test process has no access to the ledger or to this guard.
extern "C" __declspec(dllexport) int StepGuard(unsigned action,uint64_t ms,unsigned* stops) noexcept {
    static Guard g;
    static Mock source;
    const GUID ours{777,333,888,{}};
    if (!stops) return -1;
    *stops=0;
    if (action==0) {
        if (g.state==Watch::Active) return -1;
        g=Guard{};
        source=Mock{{ours,100}};
        source.present=false;
        return g.Arm(ours,ms,ms+3000) ? 0 : -1;
    }
    if (g.state!=Watch::Active || action>5) return -1;
    if (action==1) {
        source.present=true;
        if (!g.Bind(100)) return -1;
    }
    if (action==5) source.present=false;
    Watch result=g.Poll(source,ms,action==1 || action==2,action!=4,action==5);
    *stops=source.stops;
    return int(result);
}
}

// A bounded empty-session check. This executable has no provider enable call,
// game lookup, elevation, fallback or persistent tracing.
#include "../Rightpad.Face.GameProbe/WindowsSource.cpp"
#include <cstdio>

int wmain(int argc,wchar_t** argv) {
    using namespace gameprobe;
    if (argc!=2 || wcscmp(argv[1],L"--empty-check")!=0) return 64;
    GUID id{};
    wchar_t name[128]{};
    if (FAILED(CoCreateGuid(&id)) || !NameOf(id,name)) return 11;
    Guard check;
    const auto now=GetTickCount64();
    if (!check.Arm(id,now,now+3000)) return 12;
    TraceProps empty;
    empty.props.Wnode.Guid=id;
    CONTROLTRACE_ID own=0;
    const ULONG code=StartTraceW(&own,name,&empty.props);
    if (code!=ERROR_SUCCESS) {
        printf("StartTraceW=%lu created=0 providers=0 files=0\n",code);
        return code==ERROR_ACCESS_DENIED ? 5 : 13;
    }
    Rescue rescue;
    Observed actual;
    bool bound=check.Bind(own);
    bool matched=rescue.Query(id,actual)==Lookup::Found && actual.handle==own &&
        IsEqualGUID(actual.token,id);
    TraceProps result;
    ULONG stop=ControlTraceW(own,nullptr,&result.props,EVENT_TRACE_CONTROL_STOP);
    auto proof=VerifyRelease(check,GetTickCount64(),true,true,true);
    printf("StartTraceW=0 created=1 providers=0 files=0 bound=%d matched=%d stop=%lu release=%d\n",
        int(bound),int(matched),stop,int(proof));
    return bound && matched && stop==ERROR_SUCCESS && proof==Watch::Released ? 0 : 14;
}

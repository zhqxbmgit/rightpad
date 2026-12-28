#pragma once
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <evntrace.h>
#include <evntcons.h>
#include <dxgi.h>
#include <cstdint>
#include <cstring>

// These four v0 descriptors and payloads are from the local publisher metadata.
// Events are delivered to this decoder only. No reading from the swap chain.
constexpr GUID Dxgi{0xca11c036,0x0102,0x4a2d,{0xa6,0xad,0xf0,0x3c,0xfe,0xd5,0xd3,0xc9}};
struct StartData { uint64_t chain; uint32_t flags, sync, extra1, extra2; };
struct Packet {
    int64_t ticks;
    uint64_t chain;
    uint32_t thread, eventId, flags, sync, result, reserved;
};
static_assert(sizeof(Packet)==40 && sizeof(StartData)==24 && sizeof(void*)==8);
static_assert(DXGI_PRESENT_TEST==1 && DXGI_PRESENT_RESTART==4);
enum Route : int { Bad=-1, Ignore=0, Accepted=1 };

static Route Decode(const EVENT_RECORD& r, ULONG pid, Packet& p) noexcept {
    const auto& h=r.EventHeader;
    const auto& d=h.EventDescriptor;
    p={};
    if (h.ProcessId!=pid || !IsEqualGUID(h.ProviderId,Dxgi)) return Ignore;
    const bool normal=d.Id==42 || d.Id==43;
    if (!normal && d.Id!=55 && d.Id!=56) return Ignore;
    const bool begin=d.Id==42 || d.Id==55;
    if (d.Version || d.Channel!=16 || d.Task!=(normal?9:14) || d.Opcode!=(begin?1:2) ||
        h.TimeStamp.QuadPart<=0 || !h.ThreadId || !r.UserData ||
        !(h.Flags & EVENT_HEADER_FLAG_64_BIT_HEADER) || h.Flags & EVENT_HEADER_FLAG_32_BIT_HEADER ||
        r.UserDataLength!=(begin?sizeof(StartData):sizeof(uint32_t))) return Bad;
    p.ticks=h.TimeStamp.QuadPart;
    p.eventId=d.Id;
    p.thread=h.ThreadId;
    if (begin) {
        StartData a{};
        std::memcpy(&a,r.UserData,sizeof(a));
        if (!a.chain || a.sync>4) return Bad;
        p.chain=a.chain;
        p.flags=a.flags;
        p.sync=a.sync;
    } else {
        std::memcpy(&p.result,r.UserData,sizeof(p.result));
    }
    return Accepted;
}

// Keep the PID and the ID allow-list alive for the entire enable call.
struct Filter {
    ULONG pid;
    struct IdList { BOOLEAN include; UCHAR pad; USHORT count; USHORT events[4]; };
    IdList ids{TRUE,0,4,{42,43,55,56}};
    EVENT_FILTER_DESCRIPTOR descriptors[2]{};
    ENABLE_TRACE_PARAMETERS settings{};
    explicit Filter(ULONG selected):pid(selected) {
        static_assert(offsetof(IdList,events)==offsetof(EVENT_FILTER_EVENT_ID,Events));
        descriptors[0]={reinterpret_cast<ULONGLONG>(&pid),sizeof(pid),EVENT_FILTER_TYPE_PID};
        descriptors[1]={reinterpret_cast<ULONGLONG>(&ids),sizeof(ids),EVENT_FILTER_TYPE_EVENT_ID};
        settings.Version=ENABLE_TRACE_PARAMETERS_VERSION_2;
        settings.EnableFilterDesc=descriptors;
        settings.FilterDescCount=2;
    }
    Filter(const Filter&)=delete;
    Filter& operator=(const Filter&)=delete;
};

// Return only a candidate cue. No titles, cursor coordinates, input or pixels.
enum Cue : int { Unknown=0, MenuCandidate=1, PlayCandidate=2 };
static Cue Classify(const RECT& desktop,const RECT& client,const RECT& clip,DWORD cursor) noexcept {
    auto valid=[](const RECT& r){return r.right>r.left && r.bottom>r.top;};
    if (!valid(desktop) || !valid(client) || !valid(clip) ||
        client.left<desktop.left || client.top<desktop.top ||
        client.right>desktop.right || client.bottom>desktop.bottom) return Unknown;
    const bool free=clip.left==desktop.left && clip.top==desktop.top &&
        clip.right==desktop.right && clip.bottom==desktop.bottom;
    const bool inside=clip.left>=client.left && clip.top>=client.top &&
        clip.right<=client.right && clip.bottom<=client.bottom;
    if (cursor==CURSOR_SHOWING && free) return MenuCandidate;
    if (cursor==0 && !free && inside) return PlayCandidate;
    return Unknown;
}

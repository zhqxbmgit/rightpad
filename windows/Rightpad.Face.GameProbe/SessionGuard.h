#pragma once
#include "Decode.h"

// Decision logic shared by the compile-only Windows binding and fake transport.
// The independent guard gets a new random token before creation. It never
// accepts an arbitrary process, session name or session ID to stop.
namespace gameprobe {
enum class Watch { Active, Released, Recovered, Foreign, Unconfirmed };
enum class Lookup { Found, Gone, Failed };
struct Observed { GUID token{}; CONTROLTRACE_ID handle=0; };

struct Guard {
    GUID token{};
    CONTROLTRACE_ID known=0;
    uint64_t last=0, observed=0, until=0;
    Watch state=Watch::Unconfirmed;
    bool expired=false;

    bool Arm(const GUID& id,uint64_t ms,uint64_t deadline) noexcept {
        // Per session only. The paired measurement needs 4 s warm-up and
        // 60 s recording. The independent 500 ms heartbeat is unchanged.
        if (until || deadline<=ms || deadline-ms>70'000 || IsEqualGUID(id,GUID{})) return false;
        token=id;
        observed=last=ms;
        until=deadline;
        state=Watch::Active;
        return true;
    }

    // Once a receipt arrives the handle cannot change. A crash before
    // receipt still leaves the guard with its own pre-announced GUID.
    bool Bind(CONTROLTRACE_ID id) noexcept {
        if (!id || expired || state!=Watch::Active || known) return false;
        known=id;
        return true;
    }

    template<class Transport>
    Watch Poll(Transport& transport,uint64_t ms,bool pulse,bool ownerAlive,bool closed) noexcept {
        if (state!=Watch::Active) return state;
        if (!ownerAlive || ms<observed || ms>=until || ms-last>=500) expired=true;
        observed=ms;
        if (pulse && !expired) last=ms;
        if (!expired && !closed) return state;
        // A normal release is verified as well. A remaining session makes
        // this sample unusable, even when a fallback stop succeeds.
        for (int attempt=0; attempt<3; ++attempt) {
            Observed actual;
            auto result=transport.Query(token,actual);
            if (result==Lookup::Gone)
                return state=(!expired && closed && known ? Watch::Released : Watch::Recovered);
            if (result==Lookup::Failed) continue;
            if (!actual.handle || (known && actual.handle!=known) || !IsEqualGUID(actual.token,token))
                return state=Watch::Foreign;
            expired=true;
            known=actual.handle;
            transport.Stop(known);
        }
        Observed after;
        return state=transport.Query(token,after)==Lookup::Gone ? Watch::Recovered : Watch::Unconfirmed;
    }
};
}

// Live-object counters for leak tests (spec section 11). Built only with -DNSKIA_TRACK_LIVE; otherwise the
// exports report -1 so tests can tell that tracking is off.
#include "nskia_common.h"

#ifdef NSKIA_TRACK_LIVE
#include <map>
#include <mutex>

namespace {
std::mutex& tracking_mutex() {
    static std::mutex m;
    return m;
}
std::map<std::string, int64_t>& tracking_counts() {
    static std::map<std::string, int64_t> counts;
    return counts;
}
}  // namespace

namespace nskia {
void track(const char* type, int delta) noexcept {
    std::lock_guard<std::mutex> lock(tracking_mutex());
    tracking_counts()[type] += delta;
}
}  // namespace nskia
#endif

extern "C" {

NSKIA_API int64_t nskia_live_count(const char* type) noexcept {
#ifdef NSKIA_TRACK_LIVE
    std::lock_guard<std::mutex> lock(tracking_mutex());
    auto it = tracking_counts().find(type);
    return it == tracking_counts().end() ? 0 : it->second;
#else
    (void)type;
    return -1;
#endif
}

NSKIA_API int64_t nskia_live_total() noexcept {
#ifdef NSKIA_TRACK_LIVE
    std::lock_guard<std::mutex> lock(tracking_mutex());
    int64_t total = 0;
    for (auto& kv : tracking_counts()) total += kv.second;
    return total;
#else
    return -1;
#endif
}

}  // extern "C"

// Hand-written thunks used by the managed runtime (src/NSkia/Runtime).
#include "nskia_common.h"

#include <cstdio>

void nskia::unavailable(const char* name) noexcept {
    std::fprintf(stderr, "NSkia: %s is not in this platform's Skia build\n", name);
    std::abort();
}

extern "C" {

NSKIA_API void nskia_SkRefCnt_unref(const SkRefCntBase* self) noexcept { self->unref(); }

NSKIA_API void nskia_SkRefCnt_ref(const SkRefCntBase* self) noexcept { self->ref(); }

NSKIA_API uint8_t nskia_SkRefCnt_unique(const SkRefCntBase* self) noexcept { return self->unique() ? 1 : 0; }

NSKIA_API void nskia_string_free(nskia_string* s) noexcept { std::free(s); }

NSKIA_API void nskia_vector_free(nskia_vector* v) noexcept { std::free(v); }

}  // extern "C"

extern "C" {

// Benchmarks: an empty export, to compare the cost of a thunk with the bare P/Invoke transition.
NSKIA_API void nskia_bench_noop(void*) noexcept {}

}  // extern "C"

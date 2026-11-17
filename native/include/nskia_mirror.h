// Native twins of the C# mirror structs SkColorInfo, SkImageInfo and SkPixmap.
// C# fills a twin on its stack; the thunk builds the C++ object on its own stack. A returned twin carries
// one reference to its color space, which C# interns.
#pragma once

#include <cstddef>
#include <cstdint>

#include "include/core/SkColorSpace.h"
#include "include/core/SkImageInfo.h"
#include "include/core/SkPixmap.h"

extern "C" {

struct nskia_SkColorInfo {
    SkColorSpace* colorSpace;
    int32_t colorType;
    int32_t alphaType;
};

struct nskia_SkImageInfo {
    nskia_SkColorInfo colorInfo;
    int32_t width;
    int32_t height;
};

struct nskia_SkPixmap {
    nskia_SkImageInfo info;
    const void* addr;
    size_t rowBytes;
};

}  // extern "C"

static_assert(sizeof(nskia_SkColorInfo) == (sizeof(void*) == 8 ? 16 : 12), "twin layout");
static_assert(sizeof(nskia_SkImageInfo) == (sizeof(void*) == 8 ? 24 : 20), "twin layout");
static_assert(sizeof(nskia_SkPixmap) == (sizeof(void*) == 8 ? 40 : 28), "twin layout");

namespace nskia {

inline SkColorInfo from_twin(const nskia_SkColorInfo& t) {
    return SkColorInfo(static_cast<SkColorType>(t.colorType), static_cast<SkAlphaType>(t.alphaType), sk_ref_sp(t.colorSpace));
}

inline SkImageInfo from_twin(const nskia_SkImageInfo& t) {
    return SkImageInfo::Make(SkISize::Make(t.width, t.height), from_twin(t.colorInfo));
}

inline SkPixmap from_twin(const nskia_SkPixmap& t) {
    return SkPixmap(from_twin(t.info), t.addr, t.rowBytes);
}

inline void to_twin(const SkColorInfo& info, nskia_SkColorInfo* out) {
    out->colorSpace = info.refColorSpace().release();
    out->colorType = static_cast<int32_t>(info.colorType());
    out->alphaType = static_cast<int32_t>(info.alphaType());
}

inline void to_twin(const SkImageInfo& info, nskia_SkImageInfo* out) {
    to_twin(info.colorInfo(), &out->colorInfo);
    out->width = info.width();
    out->height = info.height();
}

inline void to_twin(const SkPixmap& pixmap, nskia_SkPixmap* out) {
    to_twin(pixmap.info(), &out->info);
    out->addr = pixmap.addr();
    out->rowBytes = pixmap.rowBytes();
}

// A twin made from a value, for passing its address within one expression (director arguments).
template <typename Twin, typename S>
inline Twin make_twin(const S& s) {
    Twin t{};
    to_twin(s, &t);
    return t;
}

template <typename T>
inline T& as_lvalue(T&& t) { return t; }

}  // namespace nskia

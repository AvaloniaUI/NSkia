// Adapters used by the generated thunks. This is the only place where ownership rules are coded in C++
// (spec section 4.2).
#pragma once

#include <algorithm>
#include <cstddef>
#include <cstdint>
#include <cstdlib>
#include <cstring>
#include <memory>
#include <optional>
#include <string>
#include <string_view>
#include <utility>
#include <vector>

#include "include/core/SkRefCnt.h"
#include "include/core/SkSpan.h"
#include "include/core/SkString.h"

#define NSKIA_API __attribute__((visibility("default")))

extern "C" {

// A heap copy of a string returned to C#. C# reads it, then calls nskia_string_free.
// utf16 != 0 means data holds char16_t code units; otherwise UTF-8 bytes.
struct nskia_string {
    const void* data;
    size_t length;
    int32_t utf16;
};

// A heap copy of a std::vector of blittable elements. C# copies it, then calls nskia_vector_free.
struct nskia_vector {
    const void* data;
    size_t count;
    size_t element_size;
};

}  // extern "C"

namespace nskia {

// sk_sp<T> return → +1 raw pointer. An lvalue argument is copied first, so the caller always gets its own reference.
template <typename T>
inline T* release(sk_sp<T> p) noexcept { return p.release(); }

template <typename T>
inline T* release(std::unique_ptr<T> p) noexcept { return p.release(); }

// A borrowed pointer of an interned type, returned with +1 reference so C# can intern it uniformly.
template <typename T>
inline T* ref_raw(const T* p) noexcept {
    SkSafeRef(p);
    return const_cast<T*>(p);
}

inline nskia_string* alloc_string(const void* data, size_t length, size_t unit, bool utf16) noexcept {
    auto* s = static_cast<nskia_string*>(std::malloc(sizeof(nskia_string) + length * unit + unit));
    if (!s) return nullptr;
    auto* buffer = reinterpret_cast<char*>(s + 1);
    if (length) std::memcpy(buffer, data, length * unit);
    std::memset(buffer + length * unit, 0, unit);
    s->data = buffer;
    s->length = length;
    s->utf16 = utf16 ? 1 : 0;
    return s;
}

inline nskia_string* make_string(const SkString& s) noexcept { return alloc_string(s.c_str(), s.size(), 1, false); }
inline nskia_string* make_string(const std::string& s) noexcept { return alloc_string(s.data(), s.size(), 1, false); }
inline nskia_string* make_string(std::string_view s) noexcept { return alloc_string(s.data(), s.size(), 1, false); }
inline nskia_string* make_string(const std::u16string& s) noexcept { return alloc_string(s.data(), s.size(), 2, true); }

template <typename T>
inline nskia_vector* make_vector(const std::vector<T>& v) noexcept {
    static_assert(std::is_trivially_copyable_v<T>, "nskia_vector holds blittable elements only");
    auto* r = static_cast<nskia_vector*>(std::malloc(sizeof(nskia_vector) + v.size() * sizeof(T)));
    if (!r) return nullptr;
    auto* buffer = reinterpret_cast<T*>(r + 1);
    if (!v.empty()) std::memcpy(static_cast<void*>(buffer), v.data(), v.size() * sizeof(T));
    r->data = buffer;
    r->count = v.size();
    r->element_size = sizeof(T);
    return r;
}

// An array of sk_sp<T> built from raw pointers (SkSpan<const sk_sp<T>> and std::vector<sk_sp<T>> parameters).
template <typename T>
class sp_array {
public:
    sp_array(T* const* items, size_t count) {
        fItems.reserve(count);
        for (size_t i = 0; i < count; ++i) fItems.push_back(sk_ref_sp(items[i]));
    }
    const sk_sp<T>* data() const noexcept { return fItems.data(); }
    size_t size() const noexcept { return fItems.size(); }
    std::vector<sk_sp<T>> vector() const { return fItems; }

private:
    std::vector<sk_sp<T>> fItems;
};

// True when a pointer to Derived and the same pointer converted to Base have the same address.
// C# wrappers pass a derived pointer where a base pointer is expected, so this must hold for every edge used.
template <typename Derived, typename Base>
inline bool base_at_zero() noexcept {
    alignas(Derived) static unsigned char storage[sizeof(Derived)];
    auto* d = reinterpret_cast<Derived*>(storage);
    Base* b = static_cast<Base*>(d);
    return static_cast<void*>(b) == static_cast<void*>(d);
}

}  // namespace nskia

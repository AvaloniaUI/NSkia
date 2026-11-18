// Adapters used by the generated thunks. This is the only place where ownership rules are coded in C++.
#pragma once

#include <algorithm>
#include <cstddef>
#include <cstdint>
#include <cstdlib>
#include <cstring>
#include <functional>
#include <memory>
#include <optional>
#include <string>
#include <string_view>
#include <type_traits>
#include <utility>
#include <vector>

#include "include/core/SkRefCnt.h"
#include "include/core/SkSpan.h"
#include "include/core/SkString.h"

#if defined(_WIN32)
#define NSKIA_API __declspec(dllexport)
#else
#define NSKIA_API __attribute__((visibility("default")))
#endif

// Leak tests: a build with -DNSKIA_TRACK_LIVE counts owned objects handed to C# and deleted by C#.
#ifdef NSKIA_TRACK_LIVE
namespace nskia { void track(const char* type, int delta) noexcept; }
#define NSKIA_TRACK(type, delta) ::nskia::track(type, delta)
#else
#define NSKIA_TRACK(type, delta) ((void)0)
#endif

// Static builds (WebAssembly) link every thunk C# references. Stubs of thunks whose Skia code the platform's build
// lacks call this: it reports the thunk's name and aborts.
namespace nskia { [[noreturn]] void unavailable(const char* name) noexcept; }

extern "C" {

// A heap copy of a string returned to C#. C# reads it, then calls nskia_string_free.
// utf16 != 0 means data holds char16_t code units; otherwise UTF-8 bytes.
struct nskia_string {
    const void* data;
    size_t length;
    int32_t utf16;
};

// A view of contiguous elements owned by native code, valid during a callback.
struct nskia_span {
    const void* data;
    size_t length;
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

// A heap copy of any contiguous container of blittable elements (skia_private::TArray).
template <typename C, typename T = std::remove_cv_t<std::remove_pointer_t<decltype(std::declval<const C&>().data())>>>
inline nskia_vector* make_vector(const C& v) noexcept {
    return make_vector(std::vector<T>(v.data(), v.data() + v.size()));
}

// A list of strings (SkString or std::string) as one heap block: an nskia_vector of {data, length} entries, followed by
// the UTF-8 bytes they point to. C# decodes it, then calls nskia_vector_free.
struct string_ref {
    const char* data;
    size_t length;
};

template <typename C>
inline nskia_vector* make_string_list(const C& items) noexcept {
    size_t count = 0, bytes = 0;
    for (const auto& s : items) {
        ++count;
        bytes += s.size();
    }
    auto* r = static_cast<nskia_vector*>(std::malloc(sizeof(nskia_vector) + count * sizeof(string_ref) + bytes));
    if (!r) return nullptr;
    auto* refs = reinterpret_cast<string_ref*>(r + 1);
    auto* text = reinterpret_cast<char*>(refs + count);
    size_t i = 0;
    for (const auto& s : items) {
        if (s.size()) std::memcpy(text, s.data(), s.size());
        refs[i++] = {text, s.size()};
        text += s.size();
    }
    r->data = refs;
    r->count = count;
    r->element_size = sizeof(string_ref);
    return r;
}

// A vector of strings (SkString or std::string) built from NUL-terminated UTF-8 strings.
template <typename S>
inline std::vector<S> string_vector(const char* const* items, size_t count) {
    std::vector<S> v;
    v.reserve(count);
    for (size_t i = 0; i < count; ++i) v.emplace_back(items[i] ? items[i] : "");
    return v;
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
    sk_sp<T>* data() noexcept { return fItems.data(); }
    size_t size() const noexcept { return fItems.size(); }
    std::vector<sk_sp<T>> vector() const { return fItems; }

private:
    std::vector<sk_sp<T>> fItems;
};

// Copies of value-class objects, passed from C# as an array of handles.
template <typename T>
inline std::vector<T> copy_array(const T* const* items, size_t count) {
    std::vector<T> v;
    v.reserve(count);
    for (size_t i = 0; i < count; ++i) v.push_back(*items[i]);
    return v;
}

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

namespace nskia {

// The function type R(A...); fn_t<R, A...>* is a function pointer. Used by generated thunks so that function
// pointer types nest (a function pointer that returns a function pointer).
template <typename R, typename... A>
using fn_t = R(A...);

// A callback argument as C# receives it: unique_ptr<T> and sk_sp<T> become T* that C# owns; others pass unchanged.
template <typename A>
struct cb_arg {
    using type = A;
    static A to(A a) { return static_cast<A>(a); }
};
template <typename T>
struct cb_arg<std::unique_ptr<T>> {
    using type = T*;
    static T* to(std::unique_ptr<T> p) { return p.release(); }
};
template <typename T>
struct cb_arg<sk_sp<T>> {
    using type = T*;
    static T* to(sk_sp<T> p) { return p.release(); }
};
template <>
struct cb_arg<const std::string&> {
    using type = const char*;
    static const char* to(const std::string& s) { return s.c_str(); }
};
template <typename T>
struct cb_arg<const std::vector<T>&> {
    using type = nskia_span;
    static nskia_span to(const std::vector<T>& v) { return {v.data(), v.size()}; }
};

// A callback result as C# returns it: a std::unique_ptr<T> is a T* that C# hands over.
template <typename R>
struct cb_ret {
    using type = R;
    static R from(R r) { return r; }
};
template <typename T>
struct cb_ret<std::unique_ptr<T>> {
    using type = T*;
    static std::unique_ptr<T> from(T* p) { return std::unique_ptr<T>(p); }
};
template <typename T>
struct cb_ret<sk_sp<T>> {
    using type = T*;
    static sk_sp<T> from(T* p) { return sk_sp<T>(p); }
};

// A C callback without a context argument (a process-wide factory): the C# dispatcher is kept in a static slot,
// one per binding site, and invoke converts the arguments and the result.
template <typename F, int Slot>
struct static_trampoline;

template <typename R, typename... A, int Slot>
struct static_trampoline<R(A...), Slot> {
    using callback = typename cb_ret<R>::type (*)(typename cb_arg<A>::type...);
    static inline callback fn = nullptr;
    static R invoke(A... args) {
        if constexpr (std::is_void_v<R>) fn(cb_arg<A>::to(std::forward<A>(args))...);
        else return cb_ret<R>::from(fn(cb_arg<A>::to(std::forward<A>(args))...));
    }
};

// A C callback R(void* ctx, A...) whose arguments C# cannot take directly (unique_ptr, sk_sp). The thunk passes
// invoke as the callback and a heap pair of the C# dispatcher and its context as the context. The callback runs once
// (asynchronous results), so invoke frees the pair.
template <typename F>
struct c_trampoline;

template <typename R, typename... A>
struct c_trampoline<R(void*, A...)> {
    using callback = R (*)(void*, typename cb_arg<A>::type...);
    struct pair {
        callback fn;
        void* ctx;
    };
    static void* make_ctx(callback fn, void* ctx) { return fn ? new pair{fn, ctx} : nullptr; }
    static R invoke(void* p, A... args) {
        std::unique_ptr<pair> pr(static_cast<pair*>(p));
        return pr->fn(pr->ctx, cb_arg<A>::to(std::forward<A>(args))...);
    }
};

template <typename Sig>
struct function_adapter;

// std::function<R(A...)> parameter or field: C# passes a dispatcher fn(ctx, A...), a context (a GCHandle) and a
// release dispatcher. The std::function holds a ref-counted box; when its last copy is destroyed, the box calls
// release(ctx), which frees the GCHandle.
template <typename R, typename... A>
struct function_adapter<std::function<R(A...)>> {
    using callback = R (*)(void*, typename cb_arg<A>::type...);
    using release_fn = void (*)(void*);

    struct box {
        void* ctx = nullptr;
        release_fn release = nullptr;
        box() = default;
        box(const box&) = delete;
        box& operator=(const box&) = delete;
        ~box() {
            if (release && ctx) release(ctx);
        }
    };

    static std::function<R(A...)> make(callback fn, void* ctx, release_fn release) {
        if (!fn) {
            if (release && ctx) release(ctx);
            return {};
        }
        auto b = std::make_shared<box>();
        b->ctx = ctx;
        b->release = release;
        return [fn, b](A... args) -> R { return fn(b->ctx, cb_arg<A>::to(std::forward<A>(args))...); };
    }
};

template <typename F>
inline F make_function(typename function_adapter<F>::callback fn, void* ctx, typename function_adapter<F>::release_fn release) {
    return function_adapter<F>::make(fn, ctx, release);
}

}  // namespace nskia

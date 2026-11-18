// Stubs of the hand-written thunks whose Skia code a static build lacks (see nskia::unavailable).
#include "nskia_common.h"

#if defined(__EMSCRIPTEN__)

extern "C" {

#if !defined(SK_GANESH)
NSKIA_API void* nskia_manual_GrRecordingContext_asDirectContext(void*) noexcept {
    nskia::unavailable("nskia_manual_GrRecordingContext_asDirectContext");
}
#endif

#if !defined(SK_GRAPHITE)
NSKIA_API uint8_t nskia_manual_graphite_Context_readPixels(void*, const void*, const void*, void*, size_t, int32_t,
                                                           int32_t) noexcept {
    nskia::unavailable("nskia_manual_graphite_Context_readPixels");
}

NSKIA_API void* nskia_manual_PromiseTextureFrom(void*, int32_t, int32_t, const void*, const void*, int32_t, uint8_t,
                                                const void*, void*, const char*, size_t) noexcept {
    nskia::unavailable("nskia_manual_PromiseTextureFrom");
}

NSKIA_API void* nskia_manual_PromiseTextureFromYUVA(void*, const void*, void*, uint8_t, const void*, void*, const char*,
                                                    size_t) noexcept {
    nskia::unavailable("nskia_manual_PromiseTextureFromYUVA");
}
#endif

#if !defined(SK_METAL)
NSKIA_API void* nskia_manual_GrDirectContexts_MakeMetal(const void*, const void*, const void*) noexcept {
    nskia::unavailable("nskia_manual_GrDirectContexts_MakeMetal");
}

NSKIA_API void* nskia_manual_GrBackendRenderTargets_MakeMtl(int32_t, int32_t, const void*) noexcept {
    nskia::unavailable("nskia_manual_GrBackendRenderTargets_MakeMtl");
}

NSKIA_API void* nskia_manual_GrBackendTextures_MakeMtl(int32_t, int32_t, uint8_t, const void*) noexcept {
    nskia::unavailable("nskia_manual_GrBackendTextures_MakeMtl");
}
#endif

#if !defined(SK_METAL) || !defined(SK_GRAPHITE)
NSKIA_API void* nskia_manual_graphite_ContextFactory_MakeMetal(const void*, const void*, const void*) noexcept {
    nskia::unavailable("nskia_manual_graphite_ContextFactory_MakeMetal");
}
#endif

#if !defined(SK_VULKAN)
NSKIA_API void* nskia_manual_VulkanMemoryAllocators_Make(const void*, uint8_t) noexcept {
    nskia::unavailable("nskia_manual_VulkanMemoryAllocators_Make");
}
#endif

}  // extern "C"

#endif  // defined(__EMSCRIPTEN__)

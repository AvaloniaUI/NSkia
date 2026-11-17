// Metal for Ganesh and Graphite. The Metal headers hold the device, queue and texture in sk_cfp, which exists only on
// Apple platforms, so these thunks take the Objective-C objects as raw pointers and retain them.
#include "nskia_common.h"

#if defined(SK_METAL)

#include "include/core/SkSize.h"
#include "include/gpu/ganesh/GrBackendSurface.h"
#include "include/gpu/ganesh/GrContextOptions.h"
#include "include/gpu/ganesh/GrDirectContext.h"
#include "include/gpu/ganesh/mtl/GrMtlBackendContext.h"
#include "include/gpu/ganesh/mtl/GrMtlBackendSurface.h"
#include "include/gpu/ganesh/mtl/GrMtlDirectContext.h"
#include "include/gpu/ganesh/mtl/GrMtlTypes.h"

#if defined(SK_GRAPHITE)
#include "include/gpu/graphite/BackendTexture.h"
#include "include/gpu/graphite/Context.h"
#include "include/gpu/graphite/ContextOptions.h"
#include "include/gpu/graphite/mtl/MtlBackendContext.h"
#include "include/gpu/graphite/mtl/MtlGraphiteTypes_cpp.h"
#endif

extern "C" {

NSKIA_API GrDirectContext* nskia_manual_GrDirectContexts_MakeMetal(const void* device, const void* queue,
                                                                   const GrContextOptions* options) noexcept {
    GrMtlBackendContext backend;
    backend.fDevice.retain(device);
    backend.fQueue.retain(queue);
    auto context = options ? GrDirectContexts::MakeMetal(backend, *options) : GrDirectContexts::MakeMetal(backend);
    return nskia::release(std::move(context));
}

NSKIA_API GrBackendRenderTarget* nskia_manual_GrBackendRenderTargets_MakeMtl(int32_t width, int32_t height,
                                                                             const void* texture) noexcept {
    GrMtlTextureInfo info;
    info.fTexture.retain(texture);
    auto* r = new GrBackendRenderTarget(GrBackendRenderTargets::MakeMtl(width, height, info));
    NSKIA_TRACK("GrBackendRenderTarget", 1);
    return r;
}

NSKIA_API GrBackendTexture* nskia_manual_GrBackendTextures_MakeMtl(int32_t width, int32_t height, uint8_t mipmapped,
                                                                   const void* texture) noexcept {
    GrMtlTextureInfo info;
    info.fTexture.retain(texture);
    auto* r = new GrBackendTexture(
            GrBackendTextures::MakeMtl(width, height, static_cast<skgpu::Mipmapped>(mipmapped), info));
    NSKIA_TRACK("GrBackendTexture", 1);
    return r;
}

NSKIA_API GrBackendFormat* nskia_manual_GrBackendFormats_MakeMtl(uint32_t pixelFormat) noexcept {
    auto* r = new GrBackendFormat(GrBackendFormats::MakeMtl(pixelFormat));
    NSKIA_TRACK("GrBackendFormat", 1);
    return r;
}

#if defined(SK_GRAPHITE)

NSKIA_API skgpu::graphite::Context* nskia_manual_graphite_ContextFactory_MakeMetal(
        const void* device, const void* queue, const skgpu::graphite::ContextOptions* options) noexcept {
    skgpu::graphite::MtlBackendContext backend;
    backend.fDevice.retain(device);
    backend.fQueue.retain(queue);
    auto* r = skgpu::graphite::ContextFactory::MakeMetal(backend, *options).release();
    if (r) NSKIA_TRACK("skgpu::graphite::Context", 1);
    return r;
}

NSKIA_API skgpu::graphite::BackendTexture* nskia_manual_graphite_BackendTextures_MakeMetal(int32_t width, int32_t height,
                                                                                         const void* texture) noexcept {
    auto* r = new skgpu::graphite::BackendTexture(
            skgpu::graphite::BackendTextures::MakeMetal(SkISize::Make(width, height), texture));
    NSKIA_TRACK("skgpu::graphite::BackendTexture", 1);
    return r;
}

#endif  // defined(SK_GRAPHITE)

}  // extern "C"

#endif  // defined(SK_METAL)

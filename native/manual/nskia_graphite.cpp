// Synchronous pixel readback for Graphite. Graphite only offers asyncRescaleAndReadPixels, whose callback
// receives a std::unique_ptr<const AsyncReadResult>; this thunk waits for it with submit(SyncToCpu::kYes).
#include "nskia_common.h"
#include "nskia_mirror.h"
#include "include/core/SkImage.h"
#include "include/core/SkSurface.h"
#include "include/gpu/graphite/Context.h"
#include "include/gpu/graphite/GraphiteTypes.h"

#if defined(SK_GRAPHITE)

namespace {

struct ReadState {
    void* pixels;
    size_t rowBytes;
    size_t minRowBytes;
    int height;
    bool done = false;
    bool ok = false;
};

void on_read(void* ctx, std::unique_ptr<const SkImage::AsyncReadResult> result) {
    auto* s = static_cast<ReadState*>(ctx);
    s->done = true;
    if (!result || result->count() < 1) return;
    auto* src = static_cast<const char*>(result->data(0));
    size_t srcRowBytes = result->rowBytes(0);
    for (int y = 0; y < s->height; ++y)
        std::memcpy(static_cast<char*>(s->pixels) + y * s->rowBytes, src + y * srcRowBytes, s->minRowBytes);
    s->ok = true;
}

}  // namespace

extern "C" {

NSKIA_API uint8_t nskia_manual_graphite_Context_readPixels(skgpu::graphite::Context* context, const SkSurface* surface,
                                                           const nskia_SkImageInfo* dstInfo, void* pixels, size_t rowBytes,
                                                           int32_t srcX, int32_t srcY) noexcept {
    SkImageInfo info = nskia::from_twin(*dstInfo);
    if (rowBytes < info.minRowBytes()) return 0;
    ReadState state{pixels, rowBytes, info.minRowBytes(), info.height()};
    context->asyncRescaleAndReadPixels(surface, info, SkIRect::MakeXYWH(srcX, srcY, info.width(), info.height()),
                                       SkImage::RescaleGamma::kSrc, SkImage::RescaleMode::kNearest, on_read, &state);
    skgpu::graphite::SubmitInfo submit;
    submit.fSync = skgpu::graphite::SyncToCpu::kYes;
    context->submit(submit);
    for (int i = 0; i < 1000 && !state.done; ++i) context->checkAsyncWorkCompletion();
    return state.ok ? 1 : 0;
}

}  // extern "C"

#endif  // defined(SK_GRAPHITE)

// Promise textures: Skia calls fulfill when it needs the texture, then releases the texture and the image. One state object
// holds the C# dispatchers and context; each plane of a YUVA image gets its own fulfill context.
#if defined(SK_GRAPHITE)

#include "include/gpu/graphite/BackendTexture.h"
#include "include/gpu/graphite/Image.h"
#include "include/gpu/graphite/YUVABackendTextures.h"

extern "C" {

struct nskia_promise_procs {
    const skgpu::graphite::BackendTexture* (*fulfill)(void* ctx, int32_t plane, void** releaseCtx);
    void (*image_release)(void* ctx);
    void (*texture_release)(void* releaseCtx);
};

}  // extern "C"

namespace {

struct PromiseState;

struct PromisePlane {
    PromiseState* state;
    int32_t index;
};

struct PromiseState {
    nskia_promise_procs procs;
    void* ctx;
    PromisePlane planes[SkYUVAInfo::kMaxPlanes];
};

struct PromiseRelease {
    void (*release)(void*);
    void* ctx;
};

std::tuple<skgpu::graphite::BackendTexture, void*> promise_fulfill(void* fulfillCtx) {
    auto* plane = static_cast<PromisePlane*>(fulfillCtx);
    void* release = nullptr;
    auto* texture = plane->state->procs.fulfill(plane->state->ctx, plane->index, &release);
    if (!texture) return {skgpu::graphite::BackendTexture(), nullptr};
    return {*texture, new PromiseRelease{plane->state->procs.texture_release, release}};
}

// A single texture: Skia passes the image context, which is the state, to fulfill as well.
std::tuple<skgpu::graphite::BackendTexture, void*> promise_fulfill_single(void* imageCtx) {
    return promise_fulfill(&static_cast<PromiseState*>(imageCtx)->planes[0]);
}

void promise_texture_release(void* releaseCtx) {
    auto* r = static_cast<PromiseRelease*>(releaseCtx);
    if (!r) return;
    r->release(r->ctx);
    delete r;
}

void promise_image_release(void* imageCtx) {
    auto* s = static_cast<PromiseState*>(imageCtx);
    s->procs.image_release(s->ctx);
    delete s;
}

PromiseState* promise_state(const nskia_promise_procs* procs, void* ctx) {
    auto* s = new PromiseState{*procs, ctx, {}};
    for (int32_t i = 0; i < SkYUVAInfo::kMaxPlanes; ++i) s->planes[i] = {s, i};
    return s;
}

}  // namespace

extern "C" NSKIA_API SkImage* nskia_manual_PromiseTextureFrom(skgpu::graphite::Recorder* recorder, int32_t width, int32_t height,
                                                              const skgpu::graphite::TextureInfo* textureInfo,
                                                              const nskia_SkColorInfo* colorInfo, int32_t origin, uint8_t isVolatile,
                                                              const nskia_promise_procs* procs, void* ctx,
                                                              const char* label, size_t labelLength) noexcept {
    auto* s = promise_state(procs, ctx);
    return SkImages::PromiseTextureFrom(recorder, SkISize::Make(width, height), *textureInfo, nskia::from_twin(*colorInfo),
                                        static_cast<skgpu::Origin>(origin), static_cast<skgpu::graphite::Volatile>(isVolatile),
                                        promise_fulfill_single, promise_image_release, promise_texture_release, s,
                                        std::string_view(label ? label : "", labelLength))
            .release();
}

extern "C" NSKIA_API SkImage* nskia_manual_PromiseTextureFromYUVA(skgpu::graphite::Recorder* recorder,
                                                                  const skgpu::graphite::YUVABackendTextureInfo* info,
                                                                  SkColorSpace* colorSpace, uint8_t isVolatile,
                                                                  const nskia_promise_procs* procs, void* ctx,
                                                                  const char* label, size_t labelLength) noexcept {
    auto* s = promise_state(procs, ctx);
    void* planeContexts[SkYUVAInfo::kMaxPlanes];
    for (int32_t i = 0; i < SkYUVAInfo::kMaxPlanes; ++i) planeContexts[i] = &s->planes[i];
    return SkImages::PromiseTextureFromYUVA(recorder, *info, sk_ref_sp(colorSpace), static_cast<skgpu::graphite::Volatile>(isVolatile),
                                            promise_fulfill, promise_image_release, promise_texture_release, s, planeContexts,
                                            std::string_view(label ? label : "", labelLength))
            .release();
}

#endif  // defined(SK_GRAPHITE)

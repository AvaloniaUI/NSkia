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

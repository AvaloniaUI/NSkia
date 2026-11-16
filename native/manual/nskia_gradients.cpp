// Gradient factories. SkGradient::Colors keeps SkSpans that point at the caller's arrays, so it cannot be built
// from C# and kept. These thunks build the descriptor on the native stack for the duration of one call; Skia
// copies the colors and positions into the shader.
#include "nskia_common.h"
#include "include/effects/SkGradient.h"
#include "include/core/SkMatrix.h"

namespace {

SkGradient make_gradient(const SkColor4f* colors, const float* pos, size_t count, int32_t tileMode, SkColorSpace* cs,
                         const SkGradient::Interpolation* interp) {
    SkGradient::Colors c({colors, count}, pos ? SkSpan<const float>(pos, count) : SkSpan<const float>(),
                         static_cast<SkTileMode>(tileMode), sk_ref_sp(cs));
    return SkGradient(c, interp ? *interp : SkGradient::Interpolation());
}

}  // namespace

extern "C" {

NSKIA_API SkShader* nskia_manual_SkShaders_LinearGradient(const SkPoint* pts, const SkColor4f* colors, const float* pos, size_t count,
                                                          int32_t tileMode, SkColorSpace* cs, const SkGradient::Interpolation* interp,
                                                          const SkMatrix* lm) noexcept {
    return SkShaders::LinearGradient(pts, make_gradient(colors, pos, count, tileMode, cs, interp), lm).release();
}

NSKIA_API SkShader* nskia_manual_SkShaders_RadialGradient(const SkPoint* center, float radius, const SkColor4f* colors, const float* pos,
                                                          size_t count, int32_t tileMode, SkColorSpace* cs,
                                                          const SkGradient::Interpolation* interp, const SkMatrix* lm) noexcept {
    return SkShaders::RadialGradient(*center, radius, make_gradient(colors, pos, count, tileMode, cs, interp), lm).release();
}

NSKIA_API SkShader* nskia_manual_SkShaders_TwoPointConicalGradient(const SkPoint* start, float startRadius, const SkPoint* end,
                                                                   float endRadius, const SkColor4f* colors, const float* pos,
                                                                   size_t count, int32_t tileMode, SkColorSpace* cs,
                                                                   const SkGradient::Interpolation* interp, const SkMatrix* lm) noexcept {
    return SkShaders::TwoPointConicalGradient(*start, startRadius, *end, endRadius,
                                              make_gradient(colors, pos, count, tileMode, cs, interp), lm).release();
}

NSKIA_API SkShader* nskia_manual_SkShaders_SweepGradient(const SkPoint* center, float startAngle, float endAngle, const SkColor4f* colors,
                                                         const float* pos, size_t count, int32_t tileMode, SkColorSpace* cs,
                                                         const SkGradient::Interpolation* interp, const SkMatrix* lm) noexcept {
    return SkShaders::SweepGradient(*center, startAngle, endAngle, make_gradient(colors, pos, count, tileMode, cs, interp), lm)
            .release();
}

}  // extern "C"

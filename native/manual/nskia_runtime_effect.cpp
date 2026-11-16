// SkRuntimeEffectBuilder::BuilderUniform and BuilderChild assign through templates and operator=, which the
// generator does not bind. These thunks call them; the size check is the one BuilderUniform::set makes.
#include "nskia_common.h"
#include "include/effects/SkRuntimeEffect.h"

extern "C" {

NSKIA_API uint8_t nskia_manual_SkRuntimeEffectBuilder_setUniform(SkRuntimeEffectBuilder* self, const char* name, size_t nameLength,
                                                                 const void* data, size_t size) noexcept {
    auto uniform = self->uniform(std::string_view(name, nameLength));
    if (!uniform.fVar || uniform.fVar->sizeInBytes() != size) return 0;
    return uniform.set<uint8_t>(static_cast<const uint8_t*>(data), static_cast<int>(size)) ? 1 : 0;
}

NSKIA_API uint8_t nskia_manual_SkRuntimeEffectBuilder_setUniformMatrix(SkRuntimeEffectBuilder* self, const char* name, size_t nameLength,
                                                                       const SkMatrix* matrix) noexcept {
    auto uniform = self->uniform(std::string_view(name, nameLength));
    if (!uniform.fVar || uniform.fVar->sizeInBytes() != 9 * sizeof(float)) return 0;
    uniform = *matrix;
    return 1;
}

// kind: 0 shader, 1 color filter, 2 blender. A null child clears the slot.
NSKIA_API uint8_t nskia_manual_SkRuntimeEffectBuilder_setChild(SkRuntimeEffectBuilder* self, const char* name, size_t nameLength,
                                                               int32_t kind, SkFlattenable* child) noexcept {
    auto slot = self->child(std::string_view(name, nameLength));
    if (!slot.fChild) return 0;
    if (!child) {
        slot = nullptr;
    } else if (kind == 0) {
        slot = sk_ref_sp(static_cast<SkShader*>(child));
    } else if (kind == 1) {
        slot = sk_ref_sp(static_cast<SkColorFilter*>(child));
    } else {
        slot = sk_ref_sp(static_cast<SkBlender*>(child));
    }
    return 1;
}

}  // extern "C"

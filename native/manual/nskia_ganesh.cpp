// GrContext_Base::asDirectContext is declared in include/private, which the generator does not bind.
#include "nskia_common.h"
#include "include/gpu/ganesh/GrDirectContext.h"
#include "include/gpu/ganesh/GrRecordingContext.h"

#if defined(SK_GANESH)

extern "C" NSKIA_API GrDirectContext* nskia_manual_GrRecordingContext_asDirectContext(GrRecordingContext* self) noexcept {
    return self->asDirectContext();
}

#endif  // defined(SK_GANESH)

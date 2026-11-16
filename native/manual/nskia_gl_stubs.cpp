// The GL backend falls back to GrGLMakeNativeInterface() when it gets no interface. That fallback is the
// GLX loader, which needs libGL and libX11. NSkia always builds the interface from a caller-supplied
// GetProc (GrGLInterface.Create), so this definition replaces the GLX one and keeps libnskia.so free of
// libGL, libEGL and libX11 (spec section 4.6).
#include "include/gpu/ganesh/gl/GrGLInterface.h"

sk_sp<const GrGLInterface> GrGLMakeNativeInterface() { return nullptr; }

// On Linux, replaces Skia's GLX fallback for GrGLMakeNativeInterface() so libnskia.so does not need libGL or libX11.
// NSkia builds the interface from a caller-supplied GetProc (GrGLInterface.Create).
#if defined(SK_GL) && defined(__linux__) && !defined(__ANDROID__)
#include "include/gpu/ganesh/gl/GrGLInterface.h"

sk_sp<const GrGLInterface> GrGLMakeNativeInterface() { return nullptr; }

#endif

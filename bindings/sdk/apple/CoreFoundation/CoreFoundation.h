#pragma once
typedef const void* CFTypeRef;
extern "C" CFTypeRef CFRetain(CFTypeRef);
extern "C" void CFRelease(CFTypeRef);
#ifndef nil
#define nil nullptr
#endif

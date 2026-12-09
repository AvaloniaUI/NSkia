cmake_minimum_required(VERSION 3.20)
project(nskia LANGUAGES C CXX)

set(NSKIA_SKIA_DIR "" CACHE PATH "Unpacked Skia archive or Skia checkout (headers and out/<config>/ libraries)")
set(NSKIA_SKIA_LIB_DIR "" CACHE PATH "Directory with the Skia static libraries (default: the only out/*/ directory)")
set(NSKIA_RID "linux-x64" CACHE STRING "Native target: linux-*, android-*, win-*, osx-*, ios*, tvos*, maccatalyst-*, browser-wasm-*")
set(NSKIA_DEFINES_FILE "" CACHE FILEPATH "The archive's defines.txt (every target but Linux, which uses bindings/defines.*.rsp)")
set(NSKIA_APPLE_TARGET "" CACHE STRING "Clang target triple of an Apple slice, for example arm64-apple-ios15.0-simulator")
set(NSKIA_SKIA_CONFIG "Release" CACHE STRING "Release (the pinned archive) or Debug (a BuildSkiaLocal build)")
set(NSKIA_TRACK_LIVE OFF CACHE BOOL "Count new/delete of owned types (leak tests)")

if(NOT NSKIA_SKIA_DIR)
  message(FATAL_ERROR "Set NSKIA_SKIA_DIR (./build.sh Native does this)")
endif()
if(NOT NSKIA_SKIA_LIB_DIR)
  file(GLOB _outs LIST_DIRECTORIES true "${NSKIA_SKIA_DIR}/out/*")
  list(LENGTH _outs _n)
  if(NOT _n EQUAL 1)
    message(FATAL_ERROR "Expected one directory under ${NSKIA_SKIA_DIR}/out, found: ${_outs}")
  endif()
  set(NSKIA_SKIA_LIB_DIR "${_outs}")
endif()

if(NSKIA_RID MATCHES "^linux-")
  set(_platform linux)
elseif(NSKIA_RID MATCHES "^android-")
  set(_platform android)
elseif(NSKIA_RID MATCHES "^win-")
  set(_platform windows)
elseif(NSKIA_RID MATCHES "^browser-wasm")
  set(_platform wasm)
elseif(NSKIA_RID MATCHES "^(osx|ios|iossimulator|tvos|tvossimulator|maccatalyst)-")
  set(_platform apple)
else()
  message(FATAL_ERROR "Unknown NSKIA_RID ${NSKIA_RID}")
endif()

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)
set(CMAKE_POSITION_INDEPENDENT_CODE ON)
if(NOT CMAKE_BUILD_TYPE)
  set(CMAKE_BUILD_TYPE Release)
endif()

set(_bindings "${CMAKE_CURRENT_SOURCE_DIR}/../bindings")
if(_platform STREQUAL "linux")
  file(STRINGS "${_bindings}/defines.linux.rsp" _defines)
  if(EXISTS "${_bindings}/defines.${NSKIA_RID}.rsp")
    file(STRINGS "${_bindings}/defines.${NSKIA_RID}.rsp" _rid_defines)
    list(APPEND _defines ${_rid_defines})
  endif()
else()
  if(NOT NSKIA_DEFINES_FILE)
    message(FATAL_ERROR "Set NSKIA_DEFINES_FILE to the archive's defines.txt")
  endif()
  file(STRINGS "${NSKIA_DEFINES_FILE}" _defines)
  list(APPEND _defines "-DSK_USE_INTERNAL_VULKAN_HEADERS")
endif()
if(NSKIA_SKIA_CONFIG STREQUAL "Debug")
  list(REMOVE_ITEM _defines "-DNDEBUG")
  list(APPEND _defines "-DSK_DEBUG")
endif()

file(GLOB NSKIA_GENERATED CONFIGURE_DEPENDS "${CMAKE_CURRENT_SOURCE_DIR}/generated/*.g.cpp")
file(GLOB NSKIA_MANUAL CONFIGURE_DEPENDS "${CMAKE_CURRENT_SOURCE_DIR}/manual/*.cpp")
if(NOT NSKIA_GENERATED)
  message(FATAL_ERROR "native/generated is empty: run ./build.sh GenerateBindings")
endif()

if(_platform STREQUAL "wasm")
  add_library(nskia STATIC ${NSKIA_GENERATED} ${NSKIA_MANUAL})
else()
  add_library(nskia SHARED ${NSKIA_GENERATED} ${NSKIA_MANUAL})
endif()
target_include_directories(nskia PRIVATE
  "${CMAKE_CURRENT_SOURCE_DIR}/include"
  "${CMAKE_CURRENT_SOURCE_DIR}/generated"
  "${NSKIA_SKIA_DIR}"
  "${NSKIA_SKIA_DIR}/include/third_party/vulkan")
target_compile_options(nskia PRIVATE ${_defines})
if(NSKIA_TRACK_LIVE)
  target_compile_definitions(nskia PRIVATE NSKIA_TRACK_LIVE=1)
endif()

if(_platform STREQUAL "windows")
  file(GLOB NSKIA_SKIA_LIBS "${NSKIA_SKIA_LIB_DIR}/*.lib")
else()
  file(GLOB NSKIA_SKIA_LIBS "${NSKIA_SKIA_LIB_DIR}/*.a")
endif()

if(_platform STREQUAL "linux" OR _platform STREQUAL "android")
  set(CMAKE_CXX_FLAGS_RELEASE "-O2")
  target_compile_options(nskia PRIVATE
    -fno-rtti -fno-exceptions -fvisibility=hidden -fvisibility-inlines-hidden
    -ffunction-sections -fdata-sections -Wno-attributes)
  target_link_options(nskia PRIVATE
    -Wl,--gc-sections
    "-Wl,--version-script=${CMAKE_CURRENT_SOURCE_DIR}/nskia.map"
    -Wl,--exclude-libs,ALL
    -Wl,-z,defs
    -Wl,--as-needed)
  set_target_properties(nskia PROPERTIES LINK_DEPENDS "${CMAKE_CURRENT_SOURCE_DIR}/nskia.map")
  if(_platform STREQUAL "linux")
    if(NSKIA_RID STREQUAL "linux-arm64")
      target_compile_options(nskia PRIVATE -mno-outline-atomics)
    endif()
    target_link_options(nskia PRIVATE -static-libstdc++ -static-libgcc)
    target_link_libraries(nskia PRIVATE -Wl,--start-group ${NSKIA_SKIA_LIBS} -Wl,--end-group fontconfig pthread dl m)
  else()
    # 16 KB pages for Android 15.
    target_link_options(nskia PRIVATE -Wl,-z,max-page-size=16384 -Wl,-z,common-page-size=16384)
    target_link_libraries(nskia PRIVATE -Wl,--start-group ${NSKIA_SKIA_LIBS} -Wl,--end-group log android EGL GLESv2 m dl)
  endif()
elseif(_platform STREQUAL "wasm")
  set(CMAKE_CXX_FLAGS_RELEASE "-O2")
  # The default font of SkFontMgr.Default: a browser has no font files Skia can read.
  set(_font "${CMAKE_CURRENT_SOURCE_DIR}/fonts/NotoMono-Regular.ttf")
  file(READ "${_font}" _font_hex HEX)
  string(LENGTH "${_font_hex}" _font_hex_length)
  math(EXPR _font_size "${_font_hex_length} / 2")
  string(REGEX REPLACE "([0-9a-f][0-9a-f])" "0x\\1," _font_bytes "${_font_hex}")
  file(WRITE "${CMAKE_CURRENT_BINARY_DIR}/nskia_default_font.cpp"
    "#include <cstddef>\nextern \"C\" const unsigned char nskia_default_font[] = {${_font_bytes}};\n"
    "extern \"C\" const size_t nskia_default_font_size = ${_font_size};\n")
  set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS "${_font}")
  target_sources(nskia PRIVATE "${CMAKE_CURRENT_BINARY_DIR}/nskia_default_font.cpp")
  target_compile_options(nskia PRIVATE -fno-rtti -fno-exceptions -msimd128 -sSUPPORT_LONGJMP=wasm -ffunction-sections -fdata-sections -Wno-attributes)
elseif(_platform STREQUAL "apple")
  set(CMAKE_CXX_FLAGS_RELEASE "-O2")
  if(NSKIA_APPLE_TARGET)
    target_compile_options(nskia PRIVATE "--target=${NSKIA_APPLE_TARGET}")
    target_link_options(nskia PRIVATE "--target=${NSKIA_APPLE_TARGET}")
  endif()
  target_compile_options(nskia PRIVATE
    -fno-rtti -fno-exceptions -fvisibility=hidden -fvisibility-inlines-hidden
    -ffunction-sections -fdata-sections -Wno-attributes)
  if(NSKIA_RID MATCHES "^maccatalyst-")
    target_compile_options(nskia PRIVATE
      -isystem "${CMAKE_OSX_SYSROOT}/System/iOSSupport/usr/include"
      -iframework "${CMAKE_OSX_SYSROOT}/System/iOSSupport/System/Library/Frameworks")
    target_link_options(nskia PRIVATE
      "-F${CMAKE_OSX_SYSROOT}/System/iOSSupport/System/Library/Frameworks"
      "-L${CMAKE_OSX_SYSROOT}/System/iOSSupport/usr/lib")
  endif()
  target_link_options(nskia PRIVATE
    -Wl,-dead_strip
    "-Wl,-exported_symbols_list,${CMAKE_CURRENT_SOURCE_DIR}/nskia.exports")
  set_target_properties(nskia PROPERTIES LINK_DEPENDS "${CMAKE_CURRENT_SOURCE_DIR}/nskia.exports")
  set(_frameworks Foundation CoreFoundation CoreGraphics CoreText ImageIO Metal)
  if(NSKIA_RID MATCHES "^osx-")
    # Thunks of macOS-only Skia code (the CoreText shaper, the CGL interface) are compiled under NSKIA_MACOS.
    target_compile_definitions(nskia PRIVATE NSKIA_MACOS=1)
    list(APPEND _frameworks ApplicationServices OpenGL AppKit)
    set_target_properties(nskia PROPERTIES INSTALL_NAME_DIR "@rpath")
  else()
    list(APPEND _frameworks UIKit)
    set_target_properties(nskia PROPERTIES OUTPUT_NAME nskia SUFFIX "")
    if(NSKIA_RID MATCHES "^maccatalyst-")
      target_link_options(nskia PRIVATE "-Wl,-install_name,@rpath/libnskia.framework/Versions/A/libnskia")
    else()
      target_link_options(nskia PRIVATE "-Wl,-install_name,@rpath/libnskia.framework/libnskia")
    endif()
  endif()
  foreach(_f ${_frameworks})
    target_link_options(nskia PRIVATE "SHELL:-framework ${_f}")
  endforeach()
  target_link_libraries(nskia PRIVATE ${NSKIA_SKIA_LIBS})
elseif(_platform STREQUAL "windows")
  set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded")
  set_property(TARGET nskia PROPERTY MSVC_RUNTIME_LIBRARY "MultiThreaded")
  set(CMAKE_CXX_FLAGS_RELEASE "/O2")
  target_compile_options(nskia PRIVATE /GR- /EHsc /Gy /Gw /Z7 /guard:cf
    -Wno-attributes -Wno-ignored-pragma-intrinsic -Wno-microsoft-cast)
  # Direct3D 12 is loaded when a D3D context is first made, so the library also loads where it is missing.
  target_link_options(nskia PRIVATE /OPT:REF /OPT:ICF /DEBUG:FULL /guard:cf
    /DELAYLOAD:d3d12.dll /DELAYLOAD:dxgi.dll /DELAYLOAD:D3DCOMPILER_47.dll)
  target_link_libraries(nskia PRIVATE ${NSKIA_SKIA_LIBS}
    user32 gdi32 ole32 oleaut32 shell32 advapi32 usp10 dwrite d3d12 dxgi d3dcompiler opengl32 fontsub delayimp)
  # libnskia.dll: Windows file names ignore case, so nskia.dll would be the managed NSkia.dll.
  set_target_properties(nskia PROPERTIES PREFIX "" OUTPUT_NAME libnskia)
endif()

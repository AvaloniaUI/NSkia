cmake_minimum_required(VERSION 3.20)
project(nskia LANGUAGES CXX)

set(NSKIA_SKIA_DIR "" CACHE PATH "Unpacked Skia archive (headers and out/<config>-linux-<arch>/*.a)")
set(NSKIA_SKIA_LIB_DIR "" CACHE PATH "Directory with the Skia static libraries (default: the only out/*/ directory)")
set(NSKIA_RID "linux-x64" CACHE STRING "Runtime identifier")
set(NSKIA_SKIA_CONFIG "Release" CACHE STRING "Release or Debug Skia archive")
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

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)
set(CMAKE_POSITION_INDEPENDENT_CODE ON)
if(NOT CMAKE_BUILD_TYPE)
  set(CMAKE_BUILD_TYPE Release)
endif()
set(CMAKE_CXX_FLAGS_RELEASE "-O2")

set(_bindings "${CMAKE_CURRENT_SOURCE_DIR}/../bindings")
file(STRINGS "${_bindings}/defines.linux.rsp" _defines)
if(EXISTS "${_bindings}/defines.${NSKIA_RID}.rsp")
  file(STRINGS "${_bindings}/defines.${NSKIA_RID}.rsp" _rid_defines)
  list(APPEND _defines ${_rid_defines})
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

add_library(nskia SHARED ${NSKIA_GENERATED} ${NSKIA_MANUAL})
target_include_directories(nskia PRIVATE
  "${CMAKE_CURRENT_SOURCE_DIR}/include"
  "${CMAKE_CURRENT_SOURCE_DIR}/generated"
  "${NSKIA_SKIA_DIR}"
  "${NSKIA_SKIA_DIR}/include/third_party/vulkan")
target_compile_options(nskia PRIVATE
  -fno-rtti -fno-exceptions -fvisibility=hidden -fvisibility-inlines-hidden
  -ffunction-sections -fdata-sections -D_GLIBCXX_USE_CXX11_ABI=0 -Wno-attributes ${_defines}
  $<$<CXX_COMPILER_ID:Clang>:-Wno-unknown-attributes>)
if(NSKIA_RID STREQUAL "linux-arm64")
  target_compile_options(nskia PRIVATE -mno-outline-atomics)
endif()
if(NSKIA_TRACK_LIVE)
  target_compile_definitions(nskia PRIVATE NSKIA_TRACK_LIVE=1)
endif()

file(GLOB NSKIA_SKIA_LIBS "${NSKIA_SKIA_LIB_DIR}/*.a")
target_link_options(nskia PRIVATE
  -Wl,--gc-sections
  "-Wl,--version-script=${CMAKE_CURRENT_SOURCE_DIR}/nskia.map"
  -Wl,--exclude-libs,ALL
  -Wl,-z,defs
  -Wl,--as-needed
  -static-libstdc++
  -static-libgcc)
target_link_libraries(nskia PRIVATE -Wl,--start-group ${NSKIA_SKIA_LIBS} -Wl,--end-group fontconfig pthread dl m)
set_target_properties(nskia PROPERTIES LINK_DEPENDS "${CMAKE_CURRENT_SOURCE_DIR}/nskia.map")

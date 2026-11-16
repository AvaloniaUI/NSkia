# Cross-compiles libnskia.so for linux-arm64 on an x64 host: clang with the arm64 gcc-11 libstdc++ and glibc 2.31
# from the Ubuntu 20.04 multiarch packages in the native build image.
set(CMAKE_SYSTEM_NAME Linux)
set(CMAKE_SYSTEM_PROCESSOR aarch64)
set(CMAKE_CXX_COMPILER clang++-18)
set(CMAKE_CXX_COMPILER_TARGET aarch64-linux-gnu)
set(CMAKE_SHARED_LINKER_FLAGS_INIT "--ld-path=/usr/bin/ld.lld-18")
set(CMAKE_EXE_LINKER_FLAGS_INIT "--ld-path=/usr/bin/ld.lld-18")
set(CMAKE_FIND_ROOT_PATH_MODE_PROGRAM NEVER)

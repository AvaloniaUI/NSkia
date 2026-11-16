# Native build image on Ubuntu 20.04 (glibc 2.31): gcc-11 for libnskia.so; Clang 20 with the same libstdc++ for
# BuildSkiaLocal, as the pinned Skia archives are built.
FROM ubuntu:20.04
ENV DEBIAN_FRONTEND=noninteractive
RUN apt-get update \
 && apt-get install -y --no-install-recommends software-properties-common gnupg ca-certificates curl \
 && add-apt-repository -y ppa:ubuntu-toolchain-r/test \
 && apt-get update \
 && apt-get install -y --no-install-recommends gcc-11 g++-11 make ninja-build python3 binutils file libfontconfig1-dev pkg-config \
    libgl1-mesa-dev libegl1-mesa-dev libgles2-mesa-dev libx11-dev patch \
 && curl -fsSL https://github.com/Kitware/CMake/releases/download/v3.31.6/cmake-3.31.6-linux-$(uname -m).tar.gz | tar -xz -C /opt \
 && ln -s /opt/cmake-3.31.6-linux-$(uname -m)/bin/* /usr/local/bin/ \
 && curl -fsSL https://apt.llvm.org/llvm-snapshot.gpg.key | apt-key add - \
 && echo "deb http://apt.llvm.org/focal/ llvm-toolchain-focal-18 main" > /etc/apt/sources.list.d/llvm.list \
 && echo "deb http://apt.llvm.org/focal/ llvm-toolchain-focal-20 main" >> /etc/apt/sources.list.d/llvm.list \
 && apt-get update \
 && apt-get install -y --no-install-recommends libclang-common-18-dev clang-20 \
 && rm -rf /var/lib/apt/lists/*
RUN ln -sf /usr/bin/gcc-11 /usr/local/bin/gcc && ln -sf /usr/bin/g++-11 /usr/local/bin/g++ \
 && ln -sf /usr/bin/gcc-11 /usr/local/bin/cc && ln -sf /usr/bin/g++-11 /usr/local/bin/c++
ENV CC=gcc-11 CXX=g++-11

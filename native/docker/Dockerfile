# Native build image: gcc-11 on Ubuntu 20.04 (glibc 2.31), the toolchain the Skia archives were built with.
# The x64 image can also cross-compile linux-arm64 with clang against the arm64 gcc-11 libstdc++ and glibc 2.31
# (native/cmake/aarch64-linux-gnu-clang.cmake). No gcc-11 aarch64 cross compiler exists for Ubuntu 20.04, and the
# Ubuntu 22.04 one links a libstdc++ that needs glibc 2.32 or newer.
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
 && apt-get update \
 && apt-get install -y --no-install-recommends libclang-common-18-dev \
 && if [ "$(uname -m)" = "x86_64" ]; then \
      dpkg --add-architecture arm64 \
      && sed -i 's|^deb http|deb [arch=amd64] http|' /etc/apt/sources.list \
      && sed -i 's|^deb http|deb [arch=amd64,arm64] http|' /etc/apt/sources.list.d/*toolchain*.list \
      && printf 'deb [arch=arm64] http://ports.ubuntu.com/ubuntu-ports focal main universe\ndeb [arch=arm64] http://ports.ubuntu.com/ubuntu-ports focal-updates main universe\ndeb [arch=arm64] http://ports.ubuntu.com/ubuntu-ports focal-security main universe\n' >> /etc/apt/sources.list \
      && apt-get update \
      && apt-get install -y --no-install-recommends clang-18 lld-18 libstdc++-11-dev:arm64 libgcc-11-dev:arm64 libc6-dev:arm64 libfontconfig1-dev:arm64; \
    fi \
 && rm -rf /var/lib/apt/lists/*
RUN ln -sf /usr/bin/gcc-11 /usr/local/bin/gcc && ln -sf /usr/bin/g++-11 /usr/local/bin/g++ \
 && ln -sf /usr/bin/gcc-11 /usr/local/bin/cc && ln -sf /usr/bin/g++-11 /usr/local/bin/c++
ENV CC=gcc-11 CXX=g++-11

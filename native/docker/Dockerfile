# Native build image: gcc-11 on Ubuntu 20.04 (glibc 2.31), the toolchain the Skia archives were built with.
FROM ubuntu:20.04
ENV DEBIAN_FRONTEND=noninteractive
RUN apt-get update \
 && apt-get install -y --no-install-recommends software-properties-common gnupg ca-certificates curl \
 && add-apt-repository -y ppa:ubuntu-toolchain-r/test \
 && apt-get update \
 && apt-get install -y --no-install-recommends gcc-11 g++-11 make ninja-build python3 binutils file libfontconfig1-dev pkg-config \
 && curl -fsSL https://github.com/Kitware/CMake/releases/download/v3.31.6/cmake-3.31.6-linux-$(uname -m).tar.gz | tar -xz -C /opt \
 && ln -s /opt/cmake-3.31.6-linux-$(uname -m)/bin/* /usr/local/bin/ \
 && curl -fsSL https://apt.llvm.org/llvm-snapshot.gpg.key | apt-key add - \
 && echo "deb http://apt.llvm.org/focal/ llvm-toolchain-focal-18 main" > /etc/apt/sources.list.d/llvm.list \
 && apt-get update \
 && apt-get install -y --no-install-recommends libclang-common-18-dev \
 && rm -rf /var/lib/apt/lists/*
ENV CC=gcc-11 CXX=g++-11

#!/usr/bin/env bash
# Builds libnskia.so inside the native build image. Usage: native/build-native.sh <rid> <skia dir relative to the repo> [cmake args...]
set -euo pipefail
cd "$(dirname "$0")/.."
RID=${1:-linux-x64}
SKIA=${2:?skia dir}
shift 2 || true
OUT=native/out/$RID
mkdir -p "$OUT"
cmake -S native -B "native/obj/$RID" -G Ninja -DCMAKE_BUILD_TYPE=Release -DNSKIA_RID="$RID" -DNSKIA_SKIA_DIR="$PWD/$SKIA" "$@"
cmake --build "native/obj/$RID"
cp "native/obj/$RID/libnskia.so" "$OUT/libnskia.so"

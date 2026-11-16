#!/usr/bin/env bash
# Builds libnskia.so inside the native build image. Usage: native/build-native.sh <rid> <skia dir relative to the repo> [cmake args...]
set -euo pipefail
cd "$(dirname "$0")/.."
RID=${1:-linux-x64}
SKIA=${2:?skia dir}
shift 2 || true
OUT=native/out/$RID
# One build directory per variant (archive, Debug or Release, tracking), so variants do not rebuild each other.
VARIANT=$(printf '%s ' "$SKIA" "$@" | md5sum | cut -c1-8)
OBJ="native/obj/$RID-$VARIANT"
mkdir -p "$OUT"
cmake -S native -B "$OBJ" -G Ninja -DCMAKE_BUILD_TYPE=Release -DNSKIA_RID="$RID" -DNSKIA_SKIA_DIR="$(cd "$SKIA" && pwd)" "$@"
cmake --build "$OBJ"
cp "$OBJ/libnskia.so" "$OUT/libnskia.so"

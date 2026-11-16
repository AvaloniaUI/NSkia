#!/usr/bin/env bash
#
# Runs the tests with software GPU drivers, as CI does:
#   Ganesh GL on EGL surfaceless with Mesa llvmpipe, Ganesh Vulkan and Graphite Vulkan on lavapipe.
#
#   ./test-headless.sh                          all test projects
#   ./test-headless.sh --filter-class "*GpuGoldenTests"   extra arguments go to `dotnet test`
#   UPDATE_GOLDENS=1 ./test-headless.sh         rewrite the goldens
set -euo pipefail
cd "$(dirname "$0")"

export LIBGL_ALWAYS_SOFTWARE=1
export GALLIUM_DRIVER=llvmpipe
export EGL_PLATFORM=surfaceless
export __EGL_VENDOR_LIBRARY_FILENAMES="${__EGL_VENDOR_LIBRARY_FILENAMES:-/usr/share/glvnd/egl_vendor.d/50_mesa.json}"

lvp=""
for f in /usr/share/vulkan/icd.d/lvp_icd*.json; do
    [[ -e "$f" ]] && lvp="$f" && break
done
if [[ -z "$lvp" ]]; then
    echo "error: lavapipe (lvp_icd*.json) not found. Install it (Arch: vulkan-swrast, Debian/Ubuntu: mesa-vulkan-drivers)." >&2
    exit 1
fi
export VK_ICD_FILENAMES="$lvp"
export VK_DRIVER_FILES="$lvp"

# GPU tests fail instead of skipping when a backend is missing.
export CI=true

configuration="${CONFIGURATION:-Release}"
dotnet test tests/NSkia.Tests/NSkia.Tests.csproj -c "$configuration" "$@"
dotnet test tests/NSkia.Gpu.Tests/NSkia.Gpu.Tests.csproj -c "$configuration" "$@"

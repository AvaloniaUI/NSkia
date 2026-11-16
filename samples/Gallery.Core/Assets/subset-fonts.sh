#!/usr/bin/env bash
# Subsets Noto Sans CJK, Devanagari and Thai to the characters the paragraph page (GalleryScene.cs) uses, so the
# gallery shows every script where the platform has no such fonts (WebAssembly). The fonts keep their copyright and
# SIL Open Font License entries; Noto.LICENSE is the license text. Needs fontTools (pyftsubset).
set -euo pipefail
cd "$(dirname "$0")"
FONTS=${NOTO_FONTS:-/usr/share/fonts}
pyftsubset "$FONTS/noto-cjk/NotoSansCJK-Regular.ttc" --font-number=0 --text="日本語한국어" \
    --layout-features='*' --name-IDs='*' --output-file=NotoSansCJKjp-Gallery.otf
pyftsubset "$FONTS/noto/NotoSansDevanagari-Regular.ttf" --text="हिन्दी" \
    --layout-features='*' --name-IDs='*' --output-file=NotoSansDevanagari-Gallery.ttf
pyftsubset "$FONTS/noto/NotoSansThai-Regular.ttf" --text="ไทย" \
    --layout-features='*' --name-IDs='*' --output-file=NotoSansThai-Gallery.ttf

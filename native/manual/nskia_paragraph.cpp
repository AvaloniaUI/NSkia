// Paragraph line metrics without allocation on the managed side. skia::textlayout::LineMetrics holds a std::map,
// so it is not blittable; this thunk copies the scalar fields into nskia_LineMetrics (C#: NSkia.Paragraph.LineMetricsData).
#include "nskia_common.h"
#include "modules/skparagraph/include/Paragraph.h"

extern "C" {

struct nskia_LineMetrics {
    size_t startIndex;
    size_t endIndex;
    size_t endExcludingWhitespaces;
    size_t endIncludingNewline;
    double ascent;
    double descent;
    double unscaledAscent;
    double height;
    double width;
    double left;
    double baseline;
    size_t lineNumber;
    uint8_t hardBreak;
};

static_assert(sizeof(nskia_LineMetrics) == (sizeof(void*) == 8 ? 104 : 80), "nskia_LineMetrics layout");

// Copies up to capacity line metrics into out and returns the number of lines.
NSKIA_API size_t nskia_manual_Paragraph_getLineMetrics(skia::textlayout::Paragraph* self, nskia_LineMetrics* out,
                                                       size_t capacity) noexcept {
    size_t count = self->lineNumber();
    for (size_t i = 0; i < count && i < capacity; ++i) {
        skia::textlayout::LineMetrics m;
        if (!self->getLineMetricsAt(static_cast<int>(i), &m)) return i;
        out[i] = {m.fStartIndex, m.fEndIndex, m.fEndExcludingWhitespaces, m.fEndIncludingNewline,
                  m.fAscent, m.fDescent, m.fUnscaledAscent, m.fHeight, m.fWidth, m.fLeft, m.fBaseline,
                  m.fLineNumber, static_cast<uint8_t>(m.fHardBreak ? 1 : 0)};
    }
    return count;
}

}  // extern "C"

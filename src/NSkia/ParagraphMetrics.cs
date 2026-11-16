using System.Runtime.InteropServices;

namespace NSkia.Interop
{
    public static unsafe partial class Native
    {
        public static unsafe partial class Manual
        {
            [LibraryImport(Library, EntryPoint = "nskia_manual_Paragraph_getLineMetrics")]
            public static partial nuint Paragraph_getLineMetrics(nint self, NSkia.Paragraph.LineMetricsData* output, nuint capacity);
        }
    }
}

namespace NSkia.Paragraph
{
    /// <summary>The scalar fields of <c>skia::textlayout::LineMetrics</c> (the per-style map is not included).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct LineMetricsData
    {
        public nuint StartIndex;
        public nuint EndIndex;
        public nuint EndExcludingWhitespaces;
        public nuint EndIncludingNewline;
        public double Ascent;
        public double Descent;
        public double UnscaledAscent;
        public double Height;
        public double Width;
        public double Left;
        public double Baseline;
        public nuint LineNumber;
        public byte HardBreakValue;

        /// <summary>True if the line ends with a hard break.</summary>
        public readonly bool HardBreak => HardBreakValue != 0;
    }

    public partial class Paragraph
    {
        /// <summary>
        /// Copies the metrics of up to <c>destination.Length</c> lines and returns the number of lines.
        /// Call it with an empty span first to size the buffer. Allocates nothing.
        /// </summary>
        public unsafe int GetLineMetrics(Span<LineMetricsData> destination)
        {
            nuint n;
            fixed (LineMetricsData* p = destination)
                n = Interop.Native.Manual.Paragraph_getLineMetrics(Handle, p, (nuint)destination.Length);
            GC.KeepAlive(this);
            return checked((int)n);
        }
    }
}

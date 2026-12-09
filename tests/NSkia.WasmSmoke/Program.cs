// Prints one line that ./build.sh WasmSmoke checks.
using Avalonia.NSkia;
using Avalonia.NSkia.Runtime;

using var surface = SkSurfaces.Raster(SkImageInfo.MakeN32Premul(64, 64, SkColorSpace.SRGB))!;
var canvas = surface.Canvas;
canvas.Clear(SkColors.White);
using var paint = new SkPaint { Color = new SkColor(0xFFFF0000), AntiAlias = true };
canvas.DrawCircle(32, 32, 20, paint);
using var image = surface.MakeImageSnapshot()!;
using var png = SkPngEncoder.Encode(null, image, new SkPngEncoder.Options());
Span<byte> pixel = stackalloc byte[4];
var info = new SkImageInfo(1, 1, SkColorType.RGBA_8888, SkAlphaType.Premul, SkColorSpace.SRGB);
unsafe
{
    fixed (byte* p = pixel) surface.ReadPixels(info, (nint)p, 4, 32, 32);
}
using var path = SkPath.Circle(10, 10, 5);
var bounds = path.Bounds;
using var family = new SkString();
SkTypeface.Default.GetFamilyName(family);
Console.WriteLine($"hash={NativeLoader.NativeBindingHash} png={png?.Size ?? 0} center={pixel[0]:x2}{pixel[1]:x2}{pixel[2]:x2}{pixel[3]:x2} bounds={bounds.Left},{bounds.Top},{bounds.Right},{bounds.Bottom} families={SkFontMgr.Default.CountFamilies()} default={family.CStr()}");

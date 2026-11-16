namespace NSkia.Tests;

/// <summary>Compares the C# size of every blittable struct with the size from the generator's parse (spec section 11).</summary>
public partial class LayoutTests
{
    [Theory]
    [MemberData(nameof(BlittableStructs))]
    public void Blittable_struct_size_matches_native(string cppName, int nativeSize, int managedSize)
    {
        Assert.True(nativeSize == managedSize, $"{cppName}: native {nativeSize} bytes, managed {managedSize} bytes");
    }

    [Fact]
    public void Mirror_twins_match_native_layout()
    {
        Assert.Equal(16, System.Runtime.CompilerServices.Unsafe.SizeOf<Interop.SkColorInfoTwin>());
        Assert.Equal(24, System.Runtime.CompilerServices.Unsafe.SizeOf<Interop.SkImageInfoTwin>());
        Assert.Equal(40, System.Runtime.CompilerServices.Unsafe.SizeOf<Interop.SkPixmapTwin>());
    }

    [Fact]
    public void Binding_hash_matches_native_library()
    {
        using var paint = new SkPaint();
        Assert.Equal(Interop.Native.BindingHash, Runtime.NativeLoader.NativeBindingHash);
    }
}

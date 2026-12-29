using System.Windows.Media;
using BluetoothMonitor.Services;

namespace BluetoothMonitor.Tests;

[TestClass]
public sealed class TrayIconRendererTests
{
    [TestMethod]
    [DataRow(16)]
    [DataRow(20)]
    [DataRow(24)]
    [DataRow(32)]
    public void RenderBitmap_FillGrowsWithChargeAndIsAbsentWhenUnknown(int size)
    {
        var unknown = CountFilledPixels(null, size);
        var low = CountFilledPixels(1, size);
        var half = CountFilledPixels(50, size);
        var full = CountFilledPixels(100, size);

        Assert.AreEqual(0, unknown);
        Assert.IsTrue(low > 0);
        Assert.IsTrue(half > low);
        Assert.IsTrue(full > half);
    }

    private static int CountFilledPixels(int? level, int size)
    {
        var bitmap = TrayIconRenderer.RenderBitmap(level, Colors.Red, lightTaskbar: false, size);
        var pixels = new byte[size * size * 4];
        bitmap.CopyPixels(pixels, size * 4, 0);
        // Pixels are stored as blue, green, red, alpha.
        return pixels.Chunk(4).Count(pixel => pixel is [0, 0, 255, 255]);
    }
}

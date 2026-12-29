using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Color = System.Windows.Media.Color;
using Pen = System.Windows.Media.Pen;

namespace BluetoothMonitor.Services;

/// <summary>Draws the tray icon: the app's battery shape, filled to a charge level.</summary>
public static class TrayIconRenderer
{
    private const double GridSize = 16d;
    private static readonly Color DarkOutline = Color.FromRgb(0x17, 0x16, 0x15);
    private static readonly Color LightOutline = Color.FromRgb(0xF3, 0xEF, 0xE7);

    /// <param name="level">Charge from 0 to 100, or null for an empty battery.</param>
    /// <param name="fill">Colour of the charge.</param>
    /// <param name="lightTaskbar">Draws a dark outline that stays visible on a light taskbar.</param>
    /// <param name="size">Icon size in pixels.</param>
    public static System.Drawing.Icon Render(int? level, Color fill, bool lightTaskbar, int size)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(RenderBitmap(level, fill, lightTaskbar, size)));
        using var png = new MemoryStream();
        encoder.Save(png);

        // An .ico file: header, one directory entry, then the PNG itself.
        using var ico = new MemoryStream();
        using var writer = new BinaryWriter(ico);
        writer.Write((short)0);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write((byte)size);
        writer.Write((byte)size);
        writer.Write((short)0);
        writer.Write((short)1);
        writer.Write((short)32);
        writer.Write((int)png.Length);
        writer.Write(22);
        writer.Write(png.ToArray());
        ico.Position = 0;
        return new System.Drawing.Icon(ico);
    }

    public static BitmapSource RenderBitmap(int? level, Color fill, bool lightTaskbar, int size)
    {
        // Whole-pixel edges keep the shape crisp at every display scale.
        double Px(double units) => Math.Max(1d, Math.Round(units * size / GridSize));

        var stroke = Px(1.4);
        var gap = Px(1);
        var terminal = Px(1);
        var top = Px(1);
        var body = new Rect(0, top, size - terminal, size - (2 * top));
        var inner = Rect.Inflate(body, -(stroke + gap), -(stroke + gap));
        var terminalHeight = body.Height - (2 * Px(4.5));

        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            var outline = new SolidColorBrush(lightTaskbar ? DarkOutline : LightOutline);
            var ring = Rect.Inflate(body, -stroke / 2d, -stroke / 2d);
            var radius = 3.2 * size / GridSize;
            context.DrawRoundedRectangle(null, new Pen(outline, stroke), ring, radius, radius);
            context.DrawRectangle(outline, null, new Rect(size - terminal, body.Top + Px(4.5), terminal, terminalHeight));

            if (level is int value)
            {
                // A sliver narrower than this disappears in the taskbar.
                var width = Math.Max(Px(2), Math.Round(inner.Width * Math.Clamp(value, 0, 100) / 100d));
                context.DrawRoundedRectangle(new SolidColorBrush(fill), null, new Rect(inner.Left, inner.Top, width, inner.Height), size / GridSize, size / GridSize);
            }
        }

        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }
}

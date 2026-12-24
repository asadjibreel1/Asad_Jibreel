namespace GameTranslator.Core;

/// <summary>Physical pixels, relative to the captured monitor.</summary>
public readonly record struct PixelRect(int X, int Y, int Width, int Height);

/// <summary>One captured image, 4 bytes per pixel (blue, green, red, alpha).</summary>
public sealed record Frame(byte[] Bgra, int Width, int Height, int Stride)
{
    public Frame Crop(PixelRect r)
    {
        var stride = r.Width * 4;
        var pixels = new byte[stride * r.Height];
        for (var row = 0; row < r.Height; row++)
            Buffer.BlockCopy(Bgra, (r.Y + row) * Stride + r.X * 4, pixels, row * stride, stride);
        return new Frame(pixels, r.Width, r.Height, stride);
    }
}

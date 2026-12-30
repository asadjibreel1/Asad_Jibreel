namespace GameTranslator.Core.Pipeline;

/// <summary>A 64 by 64 grey summary of a picture: a cheap way to tell whether anything changed.</summary>
internal static class Thumbnail
{
    private const int Side = 64;
    private const int Tolerance = 8;

    public static byte[] Of(Frame frame)
    {
        var cells = new byte[Side * Side];
        for (var row = 0; row < Side; row++)
        for (var column = 0; column < Side; column++)
            cells[row * Side + column] = AverageGrey(frame,
                column * frame.Width / Side, (column + 1) * frame.Width / Side,
                row * frame.Height / Side, (row + 1) * frame.Height / Side);
        return cells;
    }

    public static bool Differ(byte[] a, byte[] b)
    {
        for (var i = 0; i < a.Length; i++)
            if (Math.Abs(a[i] - b[i]) > Tolerance) return true;
        return false;
    }

    private static byte AverageGrey(Frame frame, int left, int right, int top, int bottom)
    {
        // Regions smaller than the thumbnail still give every cell at least one pixel.
        right = Math.Max(right, left + 1);
        bottom = Math.Max(bottom, top + 1);
        long sum = 0;
        for (var y = top; y < bottom; y++)
        {
            var row = frame.Bgra.AsSpan(y * frame.Stride + left * 4, (right - left) * 4);
            for (var i = 0; i < row.Length; i += 4) sum += row[i] + row[i + 1] + row[i + 2];
        }
        return (byte)(sum / (3L * (right - left) * (bottom - top)));
    }
}

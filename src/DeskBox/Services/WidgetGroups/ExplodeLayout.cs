using Windows.Graphics;

namespace DeskBox.Services;

/// <summary>
/// Flows the exploded widgets row by row across the work area, shrinking them
/// all by the same factor until every one fits on screen without overlapping.
/// </summary>
internal static class ExplodeLayout
{
    private const double MinimumScale = 0.3;
    private const double ScaleStep = 0.05;

    internal static IReadOnlyList<RectInt32> Arrange(
        IReadOnlyList<SizeInt32> sizes,
        RectInt32 workArea,
        int gap)
    {
        for (double scale = 1.0; scale > MinimumScale; scale -= ScaleStep)
        {
            if (TryArrange(sizes, workArea, gap, scale, out List<RectInt32> fitted))
            {
                return fitted;
            }
        }

        // Too many widgets to fit even when small: the last rows overlap
        // rather than leave the screen.
        _ = TryArrange(sizes, workArea, gap, MinimumScale, out List<RectInt32> crowded);
        return crowded;
    }

    private static bool TryArrange(
        IReadOnlyList<SizeInt32> sizes,
        RectInt32 workArea,
        int gap,
        double scale,
        out List<RectInt32> result)
    {
        result = new List<RectInt32>(sizes.Count);
        int left = workArea.X + gap;
        int right = workArea.X + workArea.Width - gap;
        int bottom = workArea.Y + workArea.Height - gap;
        int x = left;
        int y = workArea.Y + gap;
        int rowHeight = 0;
        bool fits = true;

        foreach (SizeInt32 size in sizes)
        {
            int width = Math.Clamp((int)Math.Round(size.Width * scale), 1, Math.Max(1, right - left));
            int height = Math.Clamp((int)Math.Round(size.Height * scale), 1, Math.Max(1, bottom - workArea.Y - gap));
            if (x > left && x + width > right)
            {
                x = left;
                y += rowHeight + gap;
                rowHeight = 0;
            }

            fits &= y + height <= bottom;
            result.Add(new RectInt32(x, Math.Min(y, Math.Max(workArea.Y, bottom - height)), width, height));
            x += width + gap;
            rowHeight = Math.Max(rowHeight, height);
        }

        return fits;
    }
}

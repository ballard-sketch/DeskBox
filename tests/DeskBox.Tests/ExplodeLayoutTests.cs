using DeskBox.Services;
using Windows.Graphics;

namespace DeskBox.Tests;

public sealed class ExplodeLayoutTests
{
    [Fact]
    public void ShrinksLargeWidgetsUntilNoneOverlapOrLeaveTheScreen()
    {
        var area = new RectInt32(0, 0, 1920, 1040);
        var sizes = Enumerable.Repeat(new SizeInt32(580, 800), 9).ToList();

        IReadOnlyList<RectInt32> result = ExplodeLayout.Arrange(sizes, area, 16);

        Assert.Equal(9, result.Count);
        for (int i = 0; i < result.Count; i++)
        {
            Assert.True(result[i].X >= 0 && result[i].X + result[i].Width <= area.Width);
            Assert.True(result[i].Y >= 0 && result[i].Y + result[i].Height <= area.Height);
            for (int j = i + 1; j < result.Count; j++)
            {
                Assert.False(Overlaps(result[i], result[j]));
            }
        }
    }

    private static bool Overlaps(RectInt32 a, RectInt32 b) =>
        a.X < b.X + b.Width && b.X < a.X + a.Width &&
        a.Y < b.Y + b.Height && b.Y < a.Y + a.Height;
}

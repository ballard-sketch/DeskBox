using DeskBox.Services;

namespace DeskBox.Tests;

public sealed class ExplodePeekTrackerTests
{
    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(100);

    [Fact]
    public void GathersShortlyAfterThePointerLeaves()
    {
        var tracker = new ExplodePeekTracker();
        Assert.False(tracker.Update(true, true, false, Tick));
        for (int i = 0; i < 5; i++)
        {
            Assert.False(tracker.Update(false, false, false, Tick));
        }

        Assert.True(tracker.Update(false, false, false, Tick));
    }

    [Fact]
    public void WaitsForThePointerToArrive()
    {
        var tracker = new ExplodePeekTracker();
        Assert.False(tracker.Update(false, true, false, TimeSpan.FromSeconds(7)));
        Assert.True(tracker.Update(false, false, false, TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public void StaysOpenWhileDraggingOrUsingItsOwnMenus()
    {
        var tracker = new ExplodePeekTracker();
        tracker.Update(true, true, false, Tick);
        Assert.False(tracker.Update(false, false, true, TimeSpan.FromSeconds(30)));
        Assert.False(tracker.Update(false, true, false, TimeSpan.FromSeconds(30)));
    }
}

using DeskBox.Services;

namespace DeskBox.Tests;

public sealed class OverviewHotkeyTests
{
    [Theory]
    [InlineData(0u, 0x41, false)]
    [InlineData(4u, 0x41, false)]
    [InlineData(2u, 0x41, true)]
    [InlineData(0u, 0x77, true)]
    public void IsAcceptable_RefusesKeysThatWouldSwallowTyping(uint modifiers, int key, bool expected) =>
        Assert.Equal(expected, OverviewHotkeyService.IsAcceptable(modifiers, key));

    [Fact]
    public void Format_ListsModifiersThenTheKey() =>
        Assert.Equal("Ctrl + Alt + Space", OverviewHotkeyService.Format(3, 0x20));
}

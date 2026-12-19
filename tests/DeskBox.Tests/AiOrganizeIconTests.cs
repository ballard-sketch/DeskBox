using DeskBox.Services.DesktopOrganization;

namespace DeskBox.Tests;

public sealed class AiOrganizeIconTests
{
    [Theory]
    [InlineData("游戏平台", "🕹️")]
    [InlineData("游戏", "🎮")]
    [InlineData("AI工具", "🤖")]
    [InlineData("网络工具", "🌐")]
    [InlineData("系统工具", "⚙️")]
    [InlineData("Mail", "📦")]
    public void GuessCategoryEmoji_PrefersTheMoreSpecificWord(string name, string expected) =>
        Assert.Equal(expected, AiDesktopOrganizeService.GuessCategoryEmoji(name));
}

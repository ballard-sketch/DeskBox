using DeskBox.Models;

namespace DeskBox.Tests;

public sealed class WidgetGroupVerticalLabelTests
{
    [Theory]
    [InlineData("开发工具箱", "开发工具箱")]
    [InlineData("开发工具箱子", "开发工具…")]
    [InlineData("Screenshot", "Screenshot")]
    [InlineData("Screenshots", "Screensh…")]
    [InlineData("AI工具平台集", "AI工具平…")]
    public void TruncateTabName_CountsTwoLatinLettersAsOneCharacter(string name, string expected) =>
        Assert.Equal(expected, WidgetGroupNavigationStyles.TruncateTabName(name));

    [Theory]
    [InlineData("AI工具", "AI|工|具")]
    [InlineData("游戏平台", "游|戏|平|台")]
    [InlineData("3D 设计", "3D|设|计")]
    [InlineData("Wi-Fi", "Wi-Fi")]
    [InlineData("My Games", "My|Games")]
    public void SplitVerticalLabel_KeepsLatinRunsTogether(string name, string expected) =>
        Assert.Equal(expected, string.Join("|", WidgetGroupNavigationStyles.SplitVerticalLabel(name)));
}

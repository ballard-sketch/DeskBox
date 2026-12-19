using DeskBox.Services;
using DeskBox.Services.ShellIntegration;

namespace DeskBox.Tests;

public sealed class DesktopClassicMenuTests
{
    [Theory]
    [InlineData(DesktopClassicMenuRegistrar.NewWidgetUri, DeskBoxProtocolAction.NewWidget)]
    [InlineData(DesktopClassicMenuRegistrar.ToggleWidgetsUri, DeskBoxProtocolAction.ToggleWidgets)]
    [InlineData(DesktopClassicMenuRegistrar.SettingsUri, DeskBoxProtocolAction.OpenSettings)]
    [InlineData(DesktopClassicMenuRegistrar.AiOrganizeUri, DeskBoxProtocolAction.AiOrganize)]
    [InlineData(DesktopClassicMenuRegistrar.ExplodeUri, DeskBoxProtocolAction.ToggleExplode)]
    public void MenuCommandsAreUnderstoodByTheApp(string uri, DeskBoxProtocolAction expected)
    {
        Assert.True(DeskBoxProtocolActivationService.TryParseProtocolUri(
            uri, out DeskBoxProtocolIntent? intent, out _));
        Assert.Equal(expected, intent!.Action);
        Assert.Equal(uri, DeskBoxProtocolActivationService.TryExtractProtocolUri(["DeskBox.exe", uri]));
    }

    [Fact]
    public void CommandQuotesTheExecutablePath() =>
        Assert.Equal(
            "\"C:\\Program Files\\DeskBox\\DeskBox.exe\" \"deskbox://explode\"",
            DesktopClassicMenuRegistrar.BuildCommand(
                @"C:\Program Files\DeskBox\DeskBox.exe", DesktopClassicMenuRegistrar.ExplodeUri));
}

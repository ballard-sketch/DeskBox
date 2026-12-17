using DeskBox.Platform;
using DeskBox.Services;
using DeskBox.Services.DesktopOrganization;
using DeskBox.Views;

namespace DeskBox;

public partial class App
{
    private AiDesktopOrganizeWindow? _aiDesktopOrganizeWindow;
    private bool _desktopIconsHiddenByDeskBox;

    internal void ShowAiDesktopOrganizeWindow()
    {
        if (WidgetManager is null)
        {
            return;
        }

        CancelBackgroundMemoryCleanup();
        if (_aiDesktopOrganizeWindow is null)
        {
            EnsureXamlLoopLifelineIfNoOtherWindows();
            var window = new AiDesktopOrganizeWindow(this);
            _aiDesktopOrganizeWindow = window;
            ThemeService.TrackWindow(window);
            window.Closed += (_, _) =>
            {
                if (ReferenceEquals(_aiDesktopOrganizeWindow, window))
                {
                    _aiDesktopOrganizeWindow = null;
                }

                _inProcessFallbackSettingsWindow?.RefreshDesktopOrganizationState();
                _ = PushSettingsIpcEventAsync(SettingsIpcMethods.HostDesktopOrgRefresh, null);
                ScheduleBackgroundMemoryCleanup("ai-desktop-organize-closed");
            };
        }

        _aiDesktopOrganizeWindow.ShowWindow();
    }

    internal void NotifyAiDesktopOrganizeStateChanged()
    {
        _inProcessFallbackSettingsWindow?.RefreshDesktopOrganizationState();
        _ = PushSettingsIpcEventAsync(SettingsIpcMethods.HostDesktopOrgRefresh, null);
    }

    internal AiDesktopOrganizeService CreateAiDesktopOrganizeService()
    {
        if (WidgetManager is not { } widgetManager)
        {
            throw new InvalidOperationException("Widget manager is not available.");
        }

        var coordinator = new DesktopOrganizationCoordinator(
            SettingsService,
            FileService,
            widgetManager,
            OrganizerService,
            LocalizationService);
        return new AiDesktopOrganizeService(
            SettingsService,
            widgetManager,
            coordinator,
            LocalizationService);
    }

    /// <summary>Explodes all tab groups across the screen, or gathers them back when already exploded.</summary>
    internal async Task<bool> ToggleExplodeWidgetGroupsAsync()
    {
        if (WidgetManager is not { } widgetManager)
        {
            return false;
        }

        try
        {
            if (widgetManager.AreWidgetGroupsExploded)
            {
                await widgetManager.GatherExplodedWidgetGroupsAsync();
                return false;
            }

            return await widgetManager.ExplodeWidgetGroupsAsync() > 0;
        }
        catch (Exception ex)
        {
            Log($"[Explode] Toggle failed: {ex}");
            return widgetManager.AreWidgetGroupsExploded;
        }
    }

    /// <summary>Hides or shows the Explorer desktop icons (blank-desktop double click).</summary>
    internal void ToggleDesktopIconsFromDoubleClick()
    {
        try
        {
            if (DesktopIconVisibility.TryToggle(out bool visibleAfter))
            {
                _desktopIconsHiddenByDeskBox = !visibleAfter;
                Log($"[DesktopDoubleClick] Desktop icons visible={visibleAfter}");
            }
        }
        catch (Exception ex)
        {
            Log($"[DesktopDoubleClick] Toggling desktop icons failed: {ex.Message}");
        }
    }

    /// <summary>Never leave the user with an empty desktop after DeskBox exits.</summary>
    private void RestoreDesktopIconsIfHiddenByDeskBox()
    {
        if (!_desktopIconsHiddenByDeskBox)
        {
            return;
        }

        _desktopIconsHiddenByDeskBox = false;
        try
        {
            DesktopIconVisibility.EnsureVisible();
        }
        catch (Exception ex)
        {
            Log($"[DesktopDoubleClick] Restoring desktop icons failed: {ex.Message}");
        }
    }
}

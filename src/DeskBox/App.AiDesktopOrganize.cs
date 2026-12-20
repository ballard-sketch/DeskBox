using DeskBox.Models;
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

    private AllIconsWindow? _allIconsWindow;
    private OverviewHotkeyService? _overviewHotkey;

    private void InitializeOverviewHotkey()
    {
        if (_overviewHotkey is not null || TrayHostWindowHandle == IntPtr.Zero)
        {
            return;
        }

        _overviewHotkey = new OverviewHotkeyService(
            TrayHostWindowHandle,
            () => _ = ToggleAllIconsWindowAsync());
        AiOrganizeSettingsStore store = AiOrganizeSettingsStore.Current;
        _ = _overviewHotkey.Apply(store.OverviewHotkeyModifiers, store.OverviewHotkeyKey);
    }

    private GlobalHotkeyGesture ReadOverviewHotkey()
    {
        AiOrganizeSettingsStore store = AiOrganizeSettingsStore.Current;
        return new GlobalHotkeyGesture(
            (HotkeyModifierKeys)store.OverviewHotkeyModifiers, store.OverviewHotkeyKey);
    }

    private bool ApplyOverviewHotkey(GlobalHotkeyGesture gesture) =>
        TrySetOverviewHotkey((uint)gesture.Modifiers, gesture.VirtualKey);

    /// <summary>Registers and remembers a new shortcut; keeps the old one if refused.</summary>
    private bool TrySetOverviewHotkey(uint modifiers, int virtualKey)
    {
        InitializeOverviewHotkey();
        AiOrganizeSettingsStore store = AiOrganizeSettingsStore.Current;
        if (_overviewHotkey is null)
        {
            return false;
        }

        if (!_overviewHotkey.Apply(modifiers, virtualKey))
        {
            _ = _overviewHotkey.Apply(store.OverviewHotkeyModifiers, store.OverviewHotkeyKey);
            return false;
        }

        store.SetOverviewHotkey(modifiers, virtualKey);
        return true;
    }

    /// <summary>"Explode": shows the popup with every icon, or closes it.</summary>
    internal async Task ToggleAllIconsWindowAsync()
    {
        if (_allIconsWindow is { } open)
        {
            open.Close();
            return;
        }

        if (WidgetManager is null)
        {
            return;
        }

        try
        {
            CancelBackgroundMemoryCleanup();
            EnsureXamlLoopLifelineIfNoOtherWindows();
            var window = new AllIconsWindow(this);
            _allIconsWindow = window;
            ThemeService.TrackWindow(window);
            window.Closed += (_, _) =>
            {
                if (ReferenceEquals(_allIconsWindow, window))
                {
                    _allIconsWindow = null;
                }

                ScheduleBackgroundMemoryCleanup("all-icons-closed");
            };
            await window.ShowAsync(this);
        }
        catch (Exception ex)
        {
            Log($"[AllIcons] Could not show the popup: {ex}");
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

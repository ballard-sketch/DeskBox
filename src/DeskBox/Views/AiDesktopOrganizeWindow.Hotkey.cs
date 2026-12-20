using DeskBox.Services;
using DeskBox.Services.DesktopOrganization;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.System;
using Windows.UI.Core;

namespace DeskBox.Views;

public sealed partial class AiDesktopOrganizeWindow
{
    /// <summary>Press-to-record box for the all-icons shortcut.</summary>
    private StackPanel CreateHotkeyRow()
    {
        AiOrganizeSettingsStore store = AiOrganizeSettingsStore.Current;
        var box = new TextBox
        {
            IsReadOnly = true,
            Width = 220,
            Text = OverviewHotkeyService.Format(store.OverviewHotkeyModifiers, store.OverviewHotkeyKey),
            PlaceholderText = _loc.T("AiOrganize.Hotkey.Placeholder")
        };
        box.PreviewKeyDown += (_, e) =>
        {
            VirtualKey key = e.Key;
            if (key is VirtualKey.Tab or VirtualKey.Escape or VirtualKey.Control or VirtualKey.Shift or
                VirtualKey.Menu or VirtualKey.LeftControl or VirtualKey.RightControl or
                VirtualKey.LeftShift or VirtualKey.RightShift or VirtualKey.LeftMenu or
                VirtualKey.RightMenu or VirtualKey.LeftWindows or VirtualKey.RightWindows)
            {
                return;
            }

            e.Handled = true;
            uint modifiers =
                (IsDown(VirtualKey.Control) ? OverviewHotkeyService.ModControl : 0) |
                (IsDown(VirtualKey.Menu) ? OverviewHotkeyService.ModAlt : 0) |
                (IsDown(VirtualKey.Shift) ? OverviewHotkeyService.ModShift : 0) |
                (IsDown(VirtualKey.LeftWindows) || IsDown(VirtualKey.RightWindows)
                    ? OverviewHotkeyService.ModWin : 0);
            if (OverviewHotkeyService.IsAcceptable(modifiers, (int)key))
            {
                ApplyHotkey(box, modifiers, (int)key);
            }
        };

        var clear = new Button { Content = _loc.T("AiOrganize.Hotkey.Clear") };
        clear.Click += (_, _) => ApplyHotkey(box, 0, 0);

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(new TextBlock
        {
            Text = _loc.T("AiOrganize.Hotkey.Label"),
            VerticalAlignment = VerticalAlignment.Center
        });
        row.Children.Add(box);
        row.Children.Add(clear);
        return row;
    }

    private void ApplyHotkey(TextBox box, uint modifiers, int virtualKey)
    {
        if (_app.TrySetOverviewHotkey(modifiers, virtualKey))
        {
            box.Text = OverviewHotkeyService.Format(modifiers, virtualKey);
            _statusText.Text = string.Empty;
        }
        else
        {
            _statusText.Text = _loc.T("AiOrganize.Hotkey.Failed");
        }
    }

    private static bool IsDown(VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);
}

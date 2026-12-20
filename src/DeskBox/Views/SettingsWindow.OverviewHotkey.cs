using DeskBox.Models;
using DeskBox.Services;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Windows.UI.Core;

namespace DeskBox.Views;

/// <summary>Press-to-record box for the desktop overview shortcut.</summary>
public sealed partial class SettingsWindow
{
    private void OverviewHotkeyBox_Loaded(object sender, RoutedEventArgs e)
    {
        var box = (TextBox)sender;
        GlobalHotkeyGesture saved = _hotkeyActions.GetOverviewHotkey();
        // Registering again tells whether another program holds the saved shortcut.
        ApplyOverviewHotkey(box, (uint)saved.Modifiers, saved.VirtualKey);
        box.Text = OverviewHotkeyService.Format((uint)saved.Modifiers, saved.VirtualKey);
    }

    private void OverviewHotkeyBox_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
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
            (IsKeyHeld(VirtualKey.Control) ? OverviewHotkeyService.ModControl : 0) |
            (IsKeyHeld(VirtualKey.Menu) ? OverviewHotkeyService.ModAlt : 0) |
            (IsKeyHeld(VirtualKey.Shift) ? OverviewHotkeyService.ModShift : 0) |
            (IsKeyHeld(VirtualKey.LeftWindows) || IsKeyHeld(VirtualKey.RightWindows)
                ? OverviewHotkeyService.ModWin : 0);
        if (OverviewHotkeyService.IsAcceptable(modifiers, (int)key))
        {
            ApplyOverviewHotkey((TextBox)sender, modifiers, (int)key);
        }
    }

    private void OverviewHotkeyClearButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Parent: Panel row } && row.Children[0] is TextBox box)
        {
            ApplyOverviewHotkey(box, 0, 0);
        }
    }

    private void ApplyOverviewHotkey(TextBox box, uint modifiers, int virtualKey)
    {
        bool applied = _hotkeyActions.TryApplyOverviewHotkey(
            new GlobalHotkeyGesture((HotkeyModifierKeys)modifiers, virtualKey));
        if (applied)
        {
            box.Text = OverviewHotkeyService.Format(modifiers, virtualKey);
        }

        // The box sits in a row with the failure note right below it.
        if (box.Parent is FrameworkElement { Parent: Panel column } && column.Children[1] is TextBlock note)
        {
            note.Visibility = applied ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    private static bool IsKeyHeld(VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);
}

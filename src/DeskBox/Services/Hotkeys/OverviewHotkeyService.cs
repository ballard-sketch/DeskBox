using System.Runtime.InteropServices;
using DeskBox.Platform;

namespace DeskBox.Services;

/// <summary>
/// The global shortcut of the all-icons popup: one RegisterHotKey chord on the
/// tray host window, separate from the show/hide-widgets hotkey.
/// </summary>
internal sealed class OverviewHotkeyService : IDisposable
{
    internal const uint ModAlt = 0x0001;
    internal const uint ModControl = 0x0002;
    internal const uint ModShift = 0x0004;
    internal const uint ModWin = 0x0008;
    private const uint ModNoRepeat = 0x4000;
    private const uint WmHotkey = 0x0312;
    private const int HotkeyId = 0x4449;
    private static readonly UIntPtr SubclassId = new(0x4449);

    private readonly IntPtr _windowHandle;
    private readonly Win32Helper.SubclassProc _subclassProc;
    private readonly bool _subclassed;
    private bool _registered;

    internal OverviewHotkeyService(IntPtr windowHandle, Action pressed)
    {
        _windowHandle = windowHandle;
        var queue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        _subclassProc = (hWnd, message, wParam, lParam, _, _) =>
        {
            if (message == WmHotkey && wParam == (UIntPtr)HotkeyId)
            {
                // Leave the window procedure before creating a window.
                queue.TryEnqueue(() => pressed());
                return IntPtr.Zero;
            }

            return Win32Helper.DefSubclassProc(hWnd, message, wParam, lParam);
        };
        _subclassed = Win32Helper.SetWindowSubclass(windowHandle, _subclassProc, SubclassId, UIntPtr.Zero);
    }

    /// <summary>A key of 0 turns the shortcut off. False when Windows refuses it.</summary>
    internal bool Apply(uint modifiers, int virtualKey)
    {
        Unregister();
        if (virtualKey == 0)
        {
            return true;
        }

        _registered = _subclassed && Win32Helper.RegisterHotKey(
            _windowHandle, HotkeyId, modifiers | ModNoRepeat, (uint)virtualKey);
        if (!_registered)
        {
            App.Log($"[OverviewHotkey] Registration failed error={Marshal.GetLastWin32Error()}");
        }

        return _registered;
    }

    /// <summary>Plain letters would swallow ordinary typing system-wide.</summary>
    internal static bool IsAcceptable(uint modifiers, int virtualKey)
    {
        bool isFunctionKey = virtualKey is >= 0x70 and <= 0x87;
        return virtualKey != 0 && (isFunctionKey || (modifiers & (ModAlt | ModControl | ModWin)) != 0);
    }

    internal static string Format(uint modifiers, int virtualKey)
    {
        if (virtualKey == 0)
        {
            return string.Empty;
        }

        var parts = new List<string>(5);
        if ((modifiers & ModControl) != 0) parts.Add("Ctrl");
        if ((modifiers & ModWin) != 0) parts.Add("Win");
        if ((modifiers & ModAlt) != 0) parts.Add("Alt");
        if ((modifiers & ModShift) != 0) parts.Add("Shift");
        var key = (Windows.System.VirtualKey)virtualKey;
        parts.Add(virtualKey is >= 0x30 and <= 0x39 ? ((char)virtualKey).ToString() : key.ToString());
        return string.Join(" + ", parts);
    }

    private void Unregister()
    {
        if (_registered)
        {
            Win32Helper.UnregisterHotKey(_windowHandle, HotkeyId);
            _registered = false;
        }
    }

    public void Dispose()
    {
        Unregister();
        if (_subclassed)
        {
            Win32Helper.RemoveWindowSubclass(_windowHandle, _subclassProc, SubclassId);
        }
    }
}

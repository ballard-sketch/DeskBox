namespace DeskBox.Platform;

/// <summary>
/// Shows or hides the Explorer desktop icons using the same shell command as
/// the "View > Show desktop icons" menu entry (WM_COMMAND 0x7402 sent to the
/// desktop's SHELLDLL_DefView). Nothing is deleted or moved; hidden icons come
/// back unchanged.
/// </summary>
internal static class DesktopIconVisibility
{
    private const uint WmCommand = 0x0111;
    private const uint ToggleDesktopIconsCommand = 0x7402;

    /// <summary>Flips the visibility. Returns false when the desktop view could not be found.</summary>
    public static bool TryToggle(out bool iconsVisibleAfter)
    {
        iconsVisibleAfter = true;
        IntPtr defView = FindDesktopDefView();
        if (defView == IntPtr.Zero)
        {
            return false;
        }

        _ = Win32Helper.SendMessage(
            defView,
            WmCommand,
            new UIntPtr(ToggleDesktopIconsCommand),
            IntPtr.Zero);
        iconsVisibleAfter = AreIconsVisible();
        return true;
    }

    public static bool AreIconsVisible()
    {
        IntPtr defView = FindDesktopDefView();
        if (defView == IntPtr.Zero)
        {
            return true;
        }

        IntPtr listView = Win32Helper.FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
        return listView == IntPtr.Zero || Win32Helper.IsWindowVisible(listView);
    }

    /// <summary>Makes sure the icons are shown (used to avoid leaving the desktop empty on exit).</summary>
    public static void EnsureVisible()
    {
        if (!AreIconsVisible())
        {
            _ = TryToggle(out _);
        }
    }

    private static IntPtr FindDesktopDefView()
    {
        // The desktop view lives under Progman, or under a WorkerW sibling
        // while an animated/slideshow wallpaper is active.
        IntPtr progman = Win32Helper.FindWindow("Progman", null);
        if (progman != IntPtr.Zero)
        {
            IntPtr defView = Win32Helper.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (defView != IntPtr.Zero)
            {
                return defView;
            }
        }

        IntPtr worker = IntPtr.Zero;
        while ((worker = Win32Helper.FindWindowEx(IntPtr.Zero, worker, "WorkerW", null)) != IntPtr.Zero)
        {
            IntPtr defView = Win32Helper.FindWindowEx(worker, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (defView != IntPtr.Zero)
            {
                return defView;
            }
        }

        return IntPtr.Zero;
    }
}

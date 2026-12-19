using DeskBox.Models;
using DeskBox.Platform;
using DeskBox.Views;
using Microsoft.UI.Windowing;
using Windows.Graphics;
using WinRT.Interop;

namespace DeskBox.Services;

/// <summary>
/// "Explode" command: dissolves every tabbed widget group and lays all of its
/// members out side by side on the primary work area so every category is
/// visible at once; "gather" restores the remembered tab groups. The exploded
/// view is temporary: it gathers by itself when the pointer moves away.
/// </summary>
public sealed partial class WidgetManager
{
    private const int ExplodeLayoutGap = 16;

    private sealed record ExplodedGroupSnapshot(
        string Name,
        IReadOnlyList<string> MemberIds,
        string ActiveMemberId);

    /// <summary>Placement fields of one widget captured before the explode layout rewrites them.</summary>
    private sealed record WidgetPlacementSnapshot(
        double X,
        double Y,
        double Width,
        double Height,
        int BoundsCoordinateVersion,
        string? PositionAnchor,
        double PositionMarginX,
        double PositionMarginY,
        string? PositionMonitorKey,
        string? PositionMonitorDeviceName,
        string? PositionMonitorStableId,
        bool? PositionMonitorWasPrimary,
        DateTimeOffset? LastUserPlacementUtc,
        string? LastUserPlacementTopologyKey);

    private List<ExplodedGroupSnapshot>? _explodedGroups;
    private Dictionary<string, WidgetPlacementSnapshot>? _explodedPlacements;

    private static WidgetPlacementSnapshot CapturePlacement(WidgetConfig c) => new(
        c.X, c.Y, c.Width, c.Height, c.BoundsCoordinateVersion, c.PositionAnchor,
        c.PositionMarginX, c.PositionMarginY, c.PositionMonitorKey,
        c.PositionMonitorDeviceName, c.PositionMonitorStableId, c.PositionMonitorWasPrimary,
        c.LastUserPlacementUtc, c.LastUserPlacementTopologyKey);

    private static void ApplyPlacement(WidgetConfig c, WidgetPlacementSnapshot s)
    {
        c.X = s.X;
        c.Y = s.Y;
        c.Width = s.Width;
        c.Height = s.Height;
        c.BoundsCoordinateVersion = s.BoundsCoordinateVersion;
        c.PositionAnchor = s.PositionAnchor;
        c.PositionMarginX = s.PositionMarginX;
        c.PositionMarginY = s.PositionMarginY;
        c.PositionMonitorKey = s.PositionMonitorKey;
        c.PositionMonitorDeviceName = s.PositionMonitorDeviceName;
        c.PositionMonitorStableId = s.PositionMonitorStableId;
        c.PositionMonitorWasPrimary = s.PositionMonitorWasPrimary;
        c.LastUserPlacementUtc = s.LastUserPlacementUtc;
        c.LastUserPlacementTopologyKey = s.LastUserPlacementTopologyKey;
    }

    public bool AreWidgetGroupsExploded => _explodedGroups is { Count: > 0 };

    public bool HasWidgetGroups => _settingsService.Settings.WidgetLayout.WidgetGroups.Any(group => group.MemberIds.Count > 1);

    /// <summary>Returns the number of widgets that were laid out (0 when nothing happened).</summary>
    public async Task<int> ExplodeWidgetGroupsAsync()
    {
        if (!HasUiThreadAccess())
        {
            return await RunOnUiThreadAsync(ExplodeWidgetGroupsAsync);
        }

        if (AreWidgetGroupsExploded)
        {
            return 0;
        }

        WidgetGroupSettings.Normalize(_settingsService.Settings);
        List<ExplodedGroupSnapshot> snapshots = _settingsService.Settings.WidgetLayout.WidgetGroups
            .Where(group => group.MemberIds.Count > 1)
            .Select(group => new ExplodedGroupSnapshot(
                group.Name,
                group.MemberIds.ToList(),
                group.ActiveMemberId))
            .ToList();
        if (snapshots.Count == 0)
        {
            return 0;
        }

        // Remember where every member sat so gathering restores the original
        // group position and size instead of the exploded grid slot.
        var placements = new Dictionary<string, WidgetPlacementSnapshot>(StringComparer.Ordinal);
        foreach (string id in snapshots.SelectMany(snapshot => snapshot.MemberIds))
        {
            if (FindConfig(id) is { } memberConfig)
            {
                placements[id] = CapturePlacement(memberConfig);
            }
        }

        if (!await DissolveAllWidgetGroupsAsync())
        {
            App.Log("[Explode] Could not dissolve every widget group.");
            return 0;
        }

        _explodedGroups = snapshots;
        _explodedPlacements = placements;
        List<string> memberIds = snapshots.SelectMany(snapshot => snapshot.MemberIds).ToList();
        ArrangeExplodedWidgets(memberIds);
        StartExplodePeekWatch(memberIds);
        App.Log($"[Explode] Exploded groups={snapshots.Count} widgets={memberIds.Count}");
        return memberIds.Count;
    }

    /// <summary>Returns the number of groups that were rebuilt.</summary>
    public async Task<int> GatherExplodedWidgetGroupsAsync()
    {
        if (!HasUiThreadAccess())
        {
            return await RunOnUiThreadAsync(GatherExplodedWidgetGroupsAsync);
        }

        List<ExplodedGroupSnapshot>? snapshots = _explodedGroups;
        if (snapshots is null || snapshots.Count == 0)
        {
            return 0;
        }

        _explodedGroups = null;
        StopExplodePeekWatch();
        Dictionary<string, WidgetPlacementSnapshot>? placements = _explodedPlacements;
        _explodedPlacements = null;
        if (placements is not null)
        {
            foreach ((string id, WidgetPlacementSnapshot placement) in placements)
            {
                if (FindConfig(id) is { } config && !IsDeleted(id))
                {
                    ApplyPlacement(config, placement);
                }
            }

            _settingsService.SaveDebounced();
            foreach (string id in placements.Keys)
            {
                if (_contentWidgets.TryGetValue(id, out ContentWidgetWindow? window))
                {
                    _ = window.TryRestoreBoundsForDisplayTopology();
                }
            }
        }

        int rebuilt = 0;
        foreach (ExplodedGroupSnapshot snapshot in snapshots)
        {
            List<string> liveIds = snapshot.MemberIds
                .Where(id => FindConfig(id) is not null && !IsDeleted(id))
                .ToList();
            if (liveIds.Count < 2)
            {
                continue;
            }

            try
            {
                // Merge into the originally active member: it carries the
                // group's original geometry.
                string anchorId = liveIds.Contains(snapshot.ActiveMemberId, StringComparer.Ordinal)
                    ? snapshot.ActiveMemberId
                    : liveIds[0];
                bool merged = false;
                foreach (string memberId in liveIds)
                {
                    if (!string.Equals(memberId, anchorId, StringComparison.Ordinal))
                    {
                        merged |= await MergeWidgetsAsync(memberId, anchorId);
                    }
                }

                if (merged)
                {
                    rebuilt++;
                    string active = liveIds.Contains(snapshot.ActiveMemberId, StringComparer.Ordinal)
                        ? snapshot.ActiveMemberId
                        : anchorId;
                    await SwitchWidgetGroupMemberAsync(active);
                }
            }
            catch (Exception ex)
            {
                App.Log($"[Explode] Gather failed for group '{snapshot.Name}': {ex}");
            }
        }

        return rebuilt;
    }

    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _explodePeekTimer;

    private void StartExplodePeekWatch(IReadOnlyList<string> widgetIds)
    {
        StopExplodePeekWatch();
        var tracker = new ExplodePeekTracker();
        // Explode runs on the UI thread (see ExplodeWidgetGroupsAsync).
        Microsoft.UI.Dispatching.DispatcherQueueTimer timer =
            Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread().CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(100);
        timer.Tick += async (sender, _) =>
        {
            try
            {
                if (!ShouldGatherExploded(tracker, widgetIds, sender.Interval))
                {
                    return;
                }

                sender.Stop();
                await GatherExplodedWidgetGroupsAsync();
            }
            catch (Exception ex)
            {
                sender.Stop();
                App.Log($"[Explode] Automatic gather failed: {ex}");
            }
        };
        _explodePeekTimer = timer;
        timer.Start();
    }

    private void StopExplodePeekWatch()
    {
        _explodePeekTimer?.Stop();
        _explodePeekTimer = null;
    }

    private bool ShouldGatherExploded(
        ExplodePeekTracker tracker,
        IReadOnlyList<string> widgetIds,
        TimeSpan elapsed)
    {
        const int VirtualKeyLeftButton = 0x01;
        const int VirtualKeyRightButton = 0x02;
        const int VirtualKeyEscape = 0x1B;

        if ((Win32Helper.GetAsyncKeyState(VirtualKeyEscape) & 0x8000) != 0)
        {
            return true;
        }

        if (!Win32Helper.GetCursorPos(out Win32Helper.POINT cursor))
        {
            return false;
        }

        // The margin bridges the gaps between neighbours in the layout.
        const int Margin = ExplodeLayoutGap * 2;
        bool overWidget = false;
        foreach (string id in widgetIds)
        {
            if (_contentWidgets.TryGetValue(id, out ContentWidgetWindow? window) &&
                Win32Helper.GetWindowRect(WindowNative.GetWindowHandle(window), out Win32Helper.RECT rect) &&
                cursor.X >= rect.Left - Margin && cursor.X < rect.Right + Margin &&
                cursor.Y >= rect.Top - Margin && cursor.Y < rect.Bottom + Margin)
            {
                overWidget = true;
                break;
            }
        }

        _ = Win32Helper.GetWindowThreadProcessId(Win32Helper.WindowFromPoint(cursor), out uint processId);
        bool buttonDown =
            (Win32Helper.GetAsyncKeyState(VirtualKeyLeftButton) & 0x8000) != 0 ||
            (Win32Helper.GetAsyncKeyState(VirtualKeyRightButton) & 0x8000) != 0;
        return tracker.Update(overWidget, processId == (uint)Environment.ProcessId, buttonDown, elapsed);
    }

    private void ArrangeExplodedWidgets(IReadOnlyList<string> widgetIds)
    {
        List<WidgetConfig> configs = widgetIds
            .Select(FindConfig)
            .Where(config => config is not null && config.IsVisible && !IsDeleted(config.Id))
            .Cast<WidgetConfig>()
            .ToList();
        if (configs.Count == 0)
        {
            return;
        }

        RectInt32 workArea = DisplayArea.Primary.WorkArea;
        double scale = WidgetPositioningService.GetDpiScale(workArea);
        int left = workArea.X + ExplodeLayoutGap;
        int right = workArea.X + workArea.Width - ExplodeLayoutGap;
        int bottom = workArea.Y + workArea.Height - ExplodeLayoutGap;
        int x = left;
        int y = workArea.Y + ExplodeLayoutGap;
        int rowHeight = 0;

        foreach (WidgetConfig config in configs)
        {
            int width = Math.Clamp((int)Math.Round(config.Width * scale), 1, Math.Max(1, right - left));
            int height = Math.Clamp((int)Math.Round(config.Height * scale), 1, Math.Max(1, bottom - y));
            if (x > left && x + width > right)
            {
                x = left;
                y += rowHeight + ExplodeLayoutGap;
                rowHeight = 0;
            }

            // Past the bottom edge the remaining widgets overlap on the last
            // row instead of leaving the screen.
            int top = Math.Min(y, Math.Max(workArea.Y, bottom - height));
            var bounds = new RectInt32(x, top, width, height);
            WidgetPositioningService.UpdateConfigFromPhysicalBounds(config, bounds, workArea);
            WidgetPositioningService.CaptureAnchor(config, bounds, workArea);
            config.LastUserPlacementUtc = DateTimeOffset.UtcNow;
            x += width + ExplodeLayoutGap;
            rowHeight = Math.Max(rowHeight, height);
        }

        _settingsService.SaveDebounced();
        foreach (WidgetConfig config in configs)
        {
            if (_contentWidgets.TryGetValue(config.Id, out ContentWidgetWindow? window))
            {
                _ = window.TryRestoreBoundsForDisplayTopology();
            }
        }
    }
}

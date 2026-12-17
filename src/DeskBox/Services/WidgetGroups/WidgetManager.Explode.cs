using DeskBox.Models;
using DeskBox.Views;
using Microsoft.UI.Windowing;
using Windows.Graphics;

namespace DeskBox.Services;

/// <summary>
/// "Explode" command: dissolves every tabbed widget group and lays all of its
/// members out side by side on the primary work area so every category is
/// visible at once; "gather" restores the remembered tab groups.
/// </summary>
public sealed partial class WidgetManager
{
    private const int ExplodeLayoutGap = 16;

    private sealed record ExplodedGroupSnapshot(
        string Name,
        IReadOnlyList<string> MemberIds,
        string ActiveMemberId);

    private List<ExplodedGroupSnapshot>? _explodedGroups;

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

        if (!await DissolveAllWidgetGroupsAsync())
        {
            App.Log("[Explode] Could not dissolve every widget group.");
            return 0;
        }

        _explodedGroups = snapshots;
        List<string> memberIds = snapshots.SelectMany(snapshot => snapshot.MemberIds).ToList();
        ArrangeExplodedWidgets(memberIds);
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
                string anchorId = liveIds[0];
                bool merged = false;
                for (int index = 1; index < liveIds.Count; index++)
                {
                    merged |= await MergeWidgetsAsync(liveIds[index], anchorId);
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

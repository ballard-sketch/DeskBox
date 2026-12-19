using System.Text.Json;
using System.Text.Json.Serialization;

namespace DeskBox.Services;

internal sealed record ExplodedGroupSnapshot(
    string Name,
    List<string> MemberIds,
    string ActiveMemberId);

/// <summary>Placement fields of one widget captured before the explode layout rewrites them.</summary>
internal sealed record WidgetPlacementSnapshot(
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

internal sealed record ExplodeState(
    List<ExplodedGroupSnapshot> Groups,
    Dictionary<string, WidgetPlacementSnapshot> Placements);

[JsonSerializable(typeof(ExplodeState))]
internal sealed partial class ExplodeStateJsonContext : JsonSerializerContext
{
}

/// <summary>
/// Keeps the tab groups of an exploded view on disk, so closing DeskBox (or a
/// crash) while exploded cannot lose them.
/// </summary>
internal static class ExplodeStateStore
{
    private static string FilePath =>
        Path.Combine(DeskBoxDataPathService.Current.RootPath, "exploded-groups.json");

    internal static bool TrySave(ExplodeState state)
    {
        try
        {
            string temporary = FilePath + ".tmp";
            File.WriteAllBytes(
                temporary,
                JsonSerializer.SerializeToUtf8Bytes(state, ExplodeStateJsonContext.Default.ExplodeState));
            File.Move(temporary, FilePath, overwrite: true);
            return true;
        }
        catch (Exception ex)
        {
            App.Log($"[Explode] Could not save the exploded state: {ex.Message}");
            return false;
        }
    }

    internal static ExplodeState? Load()
    {
        try
        {
            return File.Exists(FilePath)
                ? JsonSerializer.Deserialize(
                    File.ReadAllBytes(FilePath),
                    ExplodeStateJsonContext.Default.ExplodeState)
                : null;
        }
        catch (Exception ex)
        {
            App.Log($"[Explode] Could not read the exploded state: {ex.Message}");
            return null;
        }
    }

    internal static void Delete()
    {
        try
        {
            File.Delete(FilePath);
        }
        catch (Exception ex)
        {
            App.Log($"[Explode] Could not remove the exploded state: {ex.Message}");
        }
    }
}

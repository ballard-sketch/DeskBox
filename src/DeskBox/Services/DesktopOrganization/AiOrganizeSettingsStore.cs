using System.Text.Json;

namespace DeskBox.Services.DesktopOrganization;

/// <summary>
/// Small self-contained preference file for the AI desktop organizer: the
/// user's own category names and whether a blank-desktop double click hides
/// the desktop icons. Kept outside settings.json so the settings contract and
/// backup/restore baselines are untouched. Reflection-free JSON for Native AOT.
/// </summary>
public sealed class AiOrganizeSettingsStore
{
    public const string FileName = "ai-organize.json";

    private static readonly object Gate = new();
    private static AiOrganizeSettingsStore? s_current;

    private readonly string _path;

    public AiOrganizeSettingsStore(string path)
    {
        _path = path;
        Load();
    }

    public static AiOrganizeSettingsStore Current
    {
        get
        {
            lock (Gate)
            {
                return s_current ??= new AiOrganizeSettingsStore(
                    Path.Combine(DeskBoxDataPathService.Current.DataDirectory, FileName));
            }
        }
    }

    /// <summary>The user's own category names; empty means "let the AI decide".</summary>
    public List<string> Categories { get; private set; } = [];

    /// <summary>Merge the created widgets into one tabbed group after organizing.</summary>
    public bool GroupIntoTabs { get; private set; } = true;

    /// <summary>Folders, pictures, archives and documents get their own tab group.</summary>
    public bool SortFilesByType { get; private set; } = true;

    /// <summary>Double-clicking a blank desktop spot hides/shows the desktop icons.</summary>
    public bool DoubleClickHidesDesktop { get; private set; }

    public void Update(
        IEnumerable<string> categories,
        bool groupIntoTabs,
        bool doubleClickHidesDesktop,
        bool sortFilesByType = true)
    {
        lock (Gate)
        {
            Categories = AiDesktopOrganizeService.NormalizeCategoryNames(categories.ToList());
            GroupIntoTabs = groupIntoTabs;
            SortFilesByType = sortFilesByType;
            DoubleClickHidesDesktop = doubleClickHidesDesktop;
            Save();
        }
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return;
            }

            using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(_path));
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return;
            }

            if (root.TryGetProperty("categories", out JsonElement categories) &&
                categories.ValueKind == JsonValueKind.Array)
            {
                Categories = categories.EnumerateArray()
                    .Where(element => element.ValueKind == JsonValueKind.String)
                    .Select(element => element.GetString() ?? string.Empty)
                    .ToList();
            }

            if (root.TryGetProperty("groupIntoTabs", out JsonElement group) &&
                group.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                GroupIntoTabs = group.GetBoolean();
            }

            if (root.TryGetProperty("sortFilesByType", out JsonElement byType) &&
                byType.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                SortFilesByType = byType.GetBoolean();
            }

            if (root.TryGetProperty("doubleClickHidesDesktop", out JsonElement hide) &&
                hide.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                DoubleClickHidesDesktop = hide.GetBoolean();
            }
        }
        catch (Exception ex)
        {
            App.Log($"[AiOrganize] Could not read preferences: {ex.Message}");
        }
    }

    private void Save()
    {
        try
        {
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
            {
                writer.WriteStartObject();
                writer.WriteStartArray("categories");
                foreach (string category in Categories)
                {
                    writer.WriteStringValue(category);
                }

                writer.WriteEndArray();
                writer.WriteBoolean("groupIntoTabs", GroupIntoTabs);
                writer.WriteBoolean("sortFilesByType", SortFilesByType);
                writer.WriteBoolean("doubleClickHidesDesktop", DoubleClickHidesDesktop);
                writer.WriteEndObject();
            }

            string json = System.Text.Encoding.UTF8.GetString(stream.ToArray());
            _ = SaveAsync(json);
        }
        catch (Exception ex)
        {
            App.Log($"[AiOrganize] Could not save preferences: {ex.Message}");
        }
    }

    private async Task SaveAsync(string json)
    {
        try
        {
            await ResilientJsonStore.SaveAsync(_path, json).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            App.Log($"[AiOrganize] Could not save preferences: {ex.Message}");
        }
    }
}

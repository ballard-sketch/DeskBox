using Microsoft.Win32;

namespace DeskBox.Services.ShellIntegration;

public sealed record DesktopClassicMenuItem(string Label, string Uri);

/// <summary>
/// Adds a "DeskBox" submenu to the desktop's classic right-click menu through
/// per-user registry verbs. The packaged shell extension needs a signed
/// package; this works in unsigned builds too. On Windows 11 it shows in the
/// classic menu ("Show more options").
/// </summary>
public static class DesktopClassicMenuRegistrar
{
    public const string NewWidgetUri = "deskbox://new-widget";
    public const string AiOrganizeUri = "deskbox://ai-organize";
    public const string ExplodeUri = "deskbox://explode";
    public const string ToggleWidgetsUri = "deskbox://toggle-widgets";
    public const string SettingsUri = "deskbox://settings";

    private const string RootKey = @"Software\Classes\DesktopBackground\Shell\DeskBox";

    public static void Apply(bool enabled, string exePath, IReadOnlyList<DesktopClassicMenuItem> items)
    {
        // Rewritten from scratch so entries from an earlier version never linger.
        Remove();
        if (!enabled)
        {
            return;
        }

        using RegistryKey root = Registry.CurrentUser.CreateSubKey(RootKey);
        root.SetValue("MUIVerb", "DeskBox");
        root.SetValue("Icon", $"\"{exePath}\",0");
        root.SetValue("Position", "Top");
        // An empty SubCommands value makes Explorer read the "shell" subkeys.
        root.SetValue("SubCommands", string.Empty);

        for (int index = 0; index < items.Count; index++)
        {
            // Explorer orders the submenu by key name.
            using RegistryKey verb = root.CreateSubKey($@"shell\{index:D2}");
            verb.SetValue("MUIVerb", items[index].Label);
            using RegistryKey command = verb.CreateSubKey("command");
            command.SetValue(string.Empty, BuildCommand(exePath, items[index].Uri));
        }
    }

    public static void Remove() =>
        Registry.CurrentUser.DeleteSubKeyTree(RootKey, throwOnMissingSubKey: false);

    internal static string BuildCommand(string exePath, string uri) => $"\"{exePath}\" \"{uri}\"";
}

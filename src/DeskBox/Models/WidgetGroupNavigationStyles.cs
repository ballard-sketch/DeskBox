namespace DeskBox.Models;

public static class WidgetGroupNavigationStyles
{
    public const string FollowDefault = "FollowDefault";
    public const string Tabs = "Tabs";
    public const string EqualTabs = "EqualTabs";
    public const string Stack = "Stack";
    /// <summary>Tab bar docked to the bottom edge of the widget.</summary>
    public const string TabsBottom = "TabsBottom";
    /// <summary>Vertical tab bar docked to the left edge (upright stacked text).</summary>
    public const string TabsLeft = "TabsLeft";
    /// <summary>Vertical tab bar docked to the right edge (upright stacked text).</summary>
    public const string TabsRight = "TabsRight";
    private const string LegacyAuto = "Auto";

    public static bool UsesTabStrip(string? value) =>
        value is Tabs or EqualTabs;

    /// <summary>True when the tabs live in a bar docked to a widget edge instead of the title bar.</summary>
    public static bool UsesDockedTabBar(string? value) =>
        value is TabsBottom or TabsLeft or TabsRight;

    /// <summary>The title bar of a docked-tab group shows the compact title capsule.</summary>
    public static string ToTitleBarStyle(string? value) =>
        UsesDockedTabBar(value) ? Stack : (value ?? Stack);

    /// <summary>
    /// Splits a tab name into the lines of an upright vertical label: every
    /// character gets its own line, but a run of Latin letters and digits
    /// ("AI", "3D") stays together. Spaces only separate runs.
    /// </summary>
    public static IReadOnlyList<string> SplitVerticalLabel(string name)
    {
        var lines = new List<string>();
        var run = new System.Text.StringBuilder();
        var elements = System.Globalization.StringInfo.GetTextElementEnumerator(name);
        while (elements.MoveNext())
        {
            string element = elements.GetTextElement();
            if (element.Length == 1 &&
                (char.IsAsciiLetterOrDigit(element[0]) ||
                 (run.Length > 0 && element[0] is '.' or '-' or '+' or '#')))
            {
                run.Append(element);
                continue;
            }

            if (run.Length > 0)
            {
                lines.Add(run.ToString());
                run.Clear();
            }

            if (!string.IsNullOrWhiteSpace(element))
            {
                lines.Add(element);
            }
        }

        if (run.Length > 0)
        {
            lines.Add(run.ToString());
        }

        return lines;
    }

    /// <summary>Every tab has room for this many full-width characters.</summary>
    public const int TabNameSlots = 5;

    /// <summary>
    /// Fits a name into a tab: a CJK character fills one slot and two Latin
    /// letters share one. A longer name ends in an ellipsis.
    /// </summary>
    public static string TruncateTabName(string name, int slots = TabNameSlots)
    {
        var kept = new System.Text.StringBuilder();
        var elements = System.Globalization.StringInfo.GetTextElementEnumerator(name);
        int halfSlots = 0;
        int fittingLength = 0;
        while (elements.MoveNext())
        {
            string element = elements.GetTextElement();
            halfSlots += element.Length == 1 && char.IsAscii(element[0]) ? 1 : 2;
            if (halfSlots > slots * 2)
            {
                return name[..fittingLength].TrimEnd() + "…";
            }

            kept.Append(element);
            // One slot stays free for the ellipsis.
            if (halfSlots <= (slots - 1) * 2)
            {
                fittingLength = kept.Length;
            }
        }

        return name;
    }

    public static bool UsesEqualWidthTabs(string? value) =>
        value == EqualTabs;

    public static string Normalize(string? value, bool allowFollowDefault)
    {
        return value switch
        {
            FollowDefault when allowFollowDefault => FollowDefault,
            Tabs => Tabs,
            EqualTabs => EqualTabs,
            Stack => Stack,
            TabsBottom => TabsBottom,
            TabsLeft => TabsLeft,
            TabsRight => TabsRight,
            // "Auto" was the pre-Tabs name for the stacked look — keep its
            // meaning, it is not an invalid value.
            LegacyAuto => Stack,
            // Invalid/corrupt values fall back to the current default style,
            // matching what a fresh install would get.
            _ => Tabs
        };
    }

    public static string Resolve(string? groupValue, string? defaultValue)
    {
        string normalized = Normalize(groupValue, allowFollowDefault: true);
        return normalized == FollowDefault
            ? Normalize(defaultValue, allowFollowDefault: false)
            : normalized;
    }
}

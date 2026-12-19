using DeskBox.Views;

namespace DeskBox.Services;

public sealed partial class WidgetManager
{
    /// <summary>Sets emoji title icons and refreshes the titles and group tabs.</summary>
    internal async Task SetWidgetTitleEmojisAsync(IReadOnlyDictionary<string, string> emojiByWidgetId)
    {
        foreach ((string id, string emoji) in emojiByWidgetId)
        {
            if (FindConfig(id) is { } config)
            {
                WidgetTitleIconCustomization.SetEmojiOverride(config, emoji);
            }
        }

        await _settingsService.SaveAsync();
        foreach (ContentWidgetWindow window in _contentWidgets.Values.Distinct().ToList())
        {
            window.RefreshTitleIcon();
        }

        RaiseWidgetGroupsChanged();
    }
}

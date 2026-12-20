using DeskBox.Models;
using DeskBox.Services;
using DeskBox.Services.DesktopOrganization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace DeskBox.Views.SettingsSections;

public sealed partial class DesktopOrganizationSettingsSection
{
    private const int RuleSampleCount = 8;

    private async void AiSuggestRulesButton_Click(object sender, RoutedEventArgs e)
    {
        if (TryGetSettingsService() is not { } service || sender is not Button button)
        {
            return;
        }

        button.IsEnabled = false;
        try
        {
            List<WidgetConfig> widgets = GetActiveFileWidgets(service.Settings);
            List<RuleTargetCandidate> candidates = await Task.Run(() => widgets
                .Select(widget => new RuleTargetCandidate(
                    widget.Id, widget.Name, ReadSampleNames(widget.MappedFolderPath)))
                .ToList());
            var categories = DesktopOrganizationCategoryIds.DefaultOrder
                .Select(id => (id, T($"DesktopOrganization.Category.{id}")))
                .ToList();
            Dictionary<string, string> suggestions = await DesktopRuleSuggester.SuggestAsync(
                categories, candidates, DeskBoxAiService.Shared);

            await ConfirmRuleSuggestionsAsync(service, widgets, categories, suggestions);
        }
        catch (Exception ex)
        {
            App.Log($"[DesktopOrganization] AI rule suggestion failed: {ex}");
        }
        finally
        {
            button.IsEnabled = true;
        }
    }

    private async Task ConfirmRuleSuggestionsAsync(
        SettingsService service,
        IReadOnlyList<WidgetConfig> widgets,
        IReadOnlyList<(string CategoryId, string Label)> categories,
        IReadOnlyDictionary<string, string> suggestions)
    {
        List<DesktopOrganizationRule> rules = service.Settings.DesktopOrganization.DesktopOrganizationRules;
        var choices = new List<(string CategoryId, string WidgetId, CheckBox Box)>();
        var panel = new StackPanel { Spacing = 4 };
        foreach ((string categoryId, string label) in categories)
        {
            if (!suggestions.TryGetValue(categoryId, out string? widgetId) ||
                widgets.FirstOrDefault(widget => widget.Id == widgetId) is not { } widget ||
                rules.Any(rule => rule.IsEnabled && rule.TargetWidgetId == widgetId &&
                    rule.CategoryIds.Contains(categoryId, StringComparer.Ordinal)))
            {
                continue;
            }

            var box = new CheckBox { Content = $"{label}  →  {widget.Name}", IsChecked = true };
            choices.Add((categoryId, widgetId, box));
            panel.Children.Add(box);
        }

        if (choices.Count == 0)
        {
            panel.Children.Add(new TextBlock
            {
                Text = T("DesktopOrganization.Rules.AiNothing"),
                TextWrapping = TextWrapping.Wrap
            });
        }

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = ActualTheme,
            Title = T("DesktopOrganization.Rules.AiSuggest"),
            Content = new ScrollViewer { Content = panel },
            PrimaryButtonText = choices.Count > 0 ? T("DesktopOrganization.Rules.AiApply") : string.Empty,
            CloseButtonText = T("AiOrganize.Button.Cancel")
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        foreach ((string categoryId, string widgetId, CheckBox box) in choices)
        {
            if (box.IsChecked == true)
            {
                await AssignCategoryToWidgetAsync(categoryId, widgetId);
            }
        }
    }

    // A few file names tell the AI what a box is used for.
    private static List<string> ReadSampleNames(string? folder)
    {
        try
        {
            return string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)
                ? []
                : Directory.EnumerateFileSystemEntries(folder)
                    .Take(RuleSampleCount)
                    .Select(path => Path.GetFileName(path))
                    .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}

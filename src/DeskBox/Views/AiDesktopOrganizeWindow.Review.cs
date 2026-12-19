using DeskBox.Services.DesktopOrganization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace DeskBox.Views;

/// <summary>
/// The two review steps between "propose" and "move": editing the categories,
/// then checking where every icon goes. Only the final confirm touches files.
/// </summary>
public sealed partial class AiDesktopOrganizeWindow
{
    private void ShowCategoryStep(AiDesktopOrganizeService service, AiOrganizeDraft draft)
    {
        StackPanel panel = CreateStepPanel(
            "AiOrganize.Step.Categories.Title",
            "AiOrganize.Step.Categories.Hint");

        var rows = new StackPanel { Spacing = 8 };
        var addButton = new Button { Content = _loc.T("AiOrganize.Button.AddCategory") };

        void RebuildRows()
        {
            rows.Children.Clear();
            foreach (AiOrganizeCategory category in draft.Categories)
            {
                var row = new Grid { ColumnSpacing = 8 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var nameBox = new TextBox
                {
                    Text = category.Name,
                    IsReadOnly = category.ExistingWidgetId is not null || category.IsFileType
                };
                nameBox.TextChanged += (_, _) => category.Name = nameBox.Text;
                row.Children.Add(nameBox);

                if (category.ExistingWidgetId is not null || category.IsFileType)
                {
                    var existingLabel = new TextBlock
                    {
                        Text = _loc.T(category.IsFileType
                            ? "AiOrganize.Category.ByType"
                            : "AiOrganize.Category.Existing"),
                        VerticalAlignment = VerticalAlignment.Center,
                        Opacity = 0.65
                    };
                    Grid.SetColumn(existingLabel, 1);
                    row.Children.Add(existingLabel);
                }

                var removeButton = new Button { Content = _loc.T("AiOrganize.Button.RemoveCategory") };
                removeButton.Click += (_, _) =>
                {
                    draft.RemoveCategory(category);
                    RebuildRows();
                };
                Grid.SetColumn(removeButton, 2);
                row.Children.Add(removeButton);
                rows.Children.Add(row);
            }
        }

        addButton.Click += (_, _) =>
        {
            draft.AddCategory(_loc.T("AiOrganize.Category.New"));
            // A second "new category" must not collapse into the first one.
            AiOrganizeCategory added = draft.Categories[^1];
            for (int number = 2; draft.FindCategory(added.Name) != added; number++)
            {
                added.Name = $"{_loc.T("AiOrganize.Category.New")} {number}";
            }

            RebuildRows();
        };

        RebuildRows();
        panel.Children.Add(rows);
        panel.Children.Add(addButton);
        panel.Children.Add(CreateStepButtons(
            "AiOrganize.Button.Assign",
            async () => await AssignAndPreviewAsync(service, draft),
            "AiOrganize.Button.Cancel",
            CancelReview));
        _stepHost.Content = panel;
    }

    private async Task AssignAndPreviewAsync(AiDesktopOrganizeService service, AiOrganizeDraft draft)
    {
        if (_isBusy)
        {
            return;
        }

        SetBusy(true, _loc.T("AiOrganize.Status.Assigning"));
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        try
        {
            await service.AssignAsync(draft, _cts.Token);
            if (_isClosed)
            {
                return;
            }

            SetBusy(false, DescribeAiProblem(draft));
            ShowPreviewStep(service, draft);
        }
        catch (Exception ex)
        {
            ReportReviewFailure("Assign", ex);
        }
    }

    private void ShowPreviewStep(AiDesktopOrganizeService service, AiOrganizeDraft draft)
    {
        StackPanel panel = CreateStepPanel(
            "AiOrganize.Step.Preview.Title",
            "AiOrganize.Step.Preview.Hint");

        // Index 0 is "keep on the desktop"; categories follow in order.
        string[] destinations = draft.Categories
            .Select(category => category.Name)
            .Prepend(_loc.T("AiOrganize.Category.KeepOnDesktop"))
            .ToArray();
        var headers = new List<(TextBlock Header, AiOrganizeCategory? Category, string Name)>();
        Button? confirmButton = null;

        void UpdateCounts()
        {
            foreach ((TextBlock header, AiOrganizeCategory? category, string name) in headers)
            {
                int count = draft.Items.Count(item => ReferenceEquals(item.Category, category));
                header.Text = $"{name} ({count})";
            }

            if (confirmButton is not null)
            {
                confirmButton.IsEnabled = draft.Items.Any(item =>
                    item.IsOrganized ? item.NeedsMove : item.Category is not null);
            }
        }

        var selected = new HashSet<AiOrganizeDraftItem>();
        var moveSelected = new ComboBox
        {
            PlaceholderText = _loc.T("AiOrganize.Preview.MoveSelected"),
            MinWidth = 200
        };
        foreach (string option in destinations)
        {
            moveSelected.Items.Add(option);
        }

        moveSelected.SelectionChanged += (_, _) =>
        {
            int index = moveSelected.SelectedIndex;
            if (index < 0 || selected.Count == 0)
            {
                return;
            }

            foreach (AiOrganizeDraftItem item in selected)
            {
                item.Category = index > 0 ? draft.Categories[index - 1] : null;
            }

            ShowPreviewStep(service, draft);
        };
        panel.Children.Add(moveSelected);

        // Rows stay where they are when reassigned, so the list does not jump
        // under the pointer; the header counts follow the selections.
        IEnumerable<AiOrganizeCategory?> groups = draft.Categories
            .Cast<AiOrganizeCategory?>()
            .Append(null);
        foreach (AiOrganizeCategory? group in groups)
        {
            var header = new TextBlock
            {
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Margin = new Thickness(0, 8, 0, 0)
            };
            headers.Add((header, group, group?.Name ?? destinations[0]));
            panel.Children.Add(header);

            foreach (AiOrganizeDraftItem item in draft.Items
                         .Where(item => ReferenceEquals(item.Category, group))
                         .OrderBy(item => item.Snapshot.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                var row = new Grid { ColumnSpacing = 8 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
                var select = new CheckBox { MinWidth = 0 };
                select.Checked += (_, _) => selected.Add(item);
                select.Unchecked += (_, _) => selected.Remove(item);
                row.Children.Add(select);
                var name = new TextBlock
                {
                    Text = item.IsLarge
                        ? $"{item.Snapshot.Name}  ({_loc.T("AiOrganize.Preview.Large")})"
                        : item.SourceCategory is { } source
                            ? $"{item.Snapshot.Name}  ({_loc.Format("AiOrganize.Preview.NowIn", source.Name)})"
                            : item.Snapshot.Name,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };
                ToolTipService.SetToolTip(name, item.Snapshot.SourcePath);
                Grid.SetColumn(name, 1);
                row.Children.Add(name);

                var destination = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
                foreach (string option in destinations)
                {
                    destination.Items.Add(option);
                }

                destination.SelectedIndex = item.Category is null
                    ? 0
                    : draft.Categories.IndexOf(item.Category) + 1;
                destination.SelectionChanged += (_, _) =>
                {
                    int index = destination.SelectedIndex;
                    item.Category = index > 0 ? draft.Categories[index - 1] : null;
                    UpdateCounts();
                };
                Grid.SetColumn(destination, 2);
                row.Children.Add(destination);
                panel.Children.Add(row);
            }
        }

        StackPanel buttons = CreateStepButtons(
            "AiOrganize.Button.Confirm",
            async () => await ConfirmAsync(service, draft),
            "AiOrganize.Button.Back",
            () => ShowCategoryStep(service, draft));
        confirmButton = (Button)buttons.Children[0];
        var cancelButton = new Button { Content = _loc.T("AiOrganize.Button.Cancel") };
        cancelButton.Click += (_, _) => CancelReview();
        buttons.Children.Add(cancelButton);
        panel.Children.Add(buttons);

        UpdateCounts();
        _stepHost.Content = panel;
    }

    private async Task ConfirmAsync(AiDesktopOrganizeService service, AiOrganizeDraft draft)
    {
        if (_isBusy)
        {
            return;
        }

        SetBusy(true, _loc.T("AiOrganize.Status.Moving"));
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        try
        {
            AiDesktopOrganizeResult result = await service.ExecuteAsync(
                draft,
                AiOrganizeSettingsStore.Current.GroupIntoTabs,
                _hWnd,
                _cts.Token);
            _app.NotifyAiDesktopOrganizeStateChanged();
            if (_isClosed)
            {
                return;
            }

            if (result.Outcome == AiDesktopOrganizeOutcome.Completed)
            {
                _lastService = service;
                _lastHistoryId = result.HistoryId;
                _lastMoves = result.Moves;
                _stepHost.Content = _setupPanel;
            }

            SetBusy(false, result.Outcome switch
            {
                AiDesktopOrganizeOutcome.Completed => result.Message ?? string.Empty,
                AiDesktopOrganizeOutcome.NothingToOrganize => result.Message ?? _loc.T("AiOrganize.Result.Nothing"),
                AiDesktopOrganizeOutcome.Canceled => _loc.T("AiOrganize.Result.Canceled"),
                _ => _loc.Format("AiOrganize.Result.Failed", result.Message ?? string.Empty)
            });
        }
        catch (Exception ex)
        {
            ReportReviewFailure("Execute", ex);
        }
    }

    private void CancelReview()
    {
        _stepHost.Content = _setupPanel;
        _statusText.Text = _loc.T("AiOrganize.Result.Canceled");
    }

    private StackPanel CreateStepPanel(string titleKey, string hintKey)
    {
        var panel = new StackPanel { Spacing = 8, Padding = new Thickness(28, 24, 28, 24) };
        panel.Children.Add(new TextBlock
        {
            Text = _loc.T(titleKey),
            FontSize = 20,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap
        });
        panel.Children.Add(new TextBlock
        {
            Text = _loc.T(hintKey),
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.75
        });
        return panel;
    }

    private StackPanel CreateStepButtons(
        string primaryKey,
        Action primary,
        string secondaryKey,
        Action secondary)
    {
        var primaryButton = new Button { Content = _loc.T(primaryKey) };
        if (Application.Current.Resources.TryGetValue("AccentButtonStyle", out object? accentStyle) &&
            accentStyle is Style style)
        {
            primaryButton.Style = style;
        }

        primaryButton.Click += (_, _) => primary();
        var secondaryButton = new Button { Content = _loc.T(secondaryKey) };
        secondaryButton.Click += (_, _) => secondary();

        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 12, 0, 0)
        };
        row.Children.Add(primaryButton);
        row.Children.Add(secondaryButton);
        return row;
    }

    private string DescribeAiProblem(AiOrganizeDraft draft) =>
        string.IsNullOrEmpty(draft.AiError)
            ? string.Empty
            : _loc.Format("AiOrganize.Notice.AiUnavailable", draft.AiError);

    private void ReportReviewFailure(string step, Exception ex)
    {
        App.Log($"[AiDesktopOrganize] {step} failed: {ex}");
        if (_isClosed)
        {
            return;
        }

        SetBusy(false, ex is OperationCanceledException
            ? _loc.T("AiOrganize.Result.Canceled")
            : _loc.Format("AiOrganize.Result.Failed", ex.Message));
    }
}

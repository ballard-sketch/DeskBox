using DeskBox.Helpers;
using DeskBox.Platform;
using DeskBox.Services;
using DeskBox.Services.DesktopOrganization;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics;
using WinRT.Interop;

namespace DeskBox.Views;

/// <summary>
/// Control panel of the AI desktop organizer: the user's own categories, the
/// one-button AI organize action, undo, the explode/gather command for tabbed
/// groups and the blank-desktop double-click behavior. Built in code so the
/// window owns no XAML resources while it is closed.
/// </summary>
public sealed partial class AiDesktopOrganizeWindow : Window
{
    private const int DesiredWidth = 640;
    private const int DesiredHeight = 700;

    private readonly App _app;
    private readonly IntPtr _hWnd;
    private readonly AppWindow _appWindow;
    private readonly LocalizationService _loc;
    private readonly TextBox _categoriesBox;
    private readonly CheckBox _groupTabsBox;
    private readonly CheckBox _hideDesktopBox;
    private readonly CheckBox _fileTypesBox;
    private readonly CheckBox _includeOrganizedBox;
    private IReadOnlyList<AiOrganizeMove> _lastMoves = [];
    private readonly Button _organizeButton;
    private readonly Button _undoButton;
    private readonly Button _explodeButton;
    private readonly ProgressRing _progressRing;
    private readonly TextBlock _statusText;
    private CancellationTokenSource? _cts;
    private AiDesktopOrganizeService? _lastService;
    private string? _lastHistoryId;
    private readonly ContentControl _stepHost;
    private readonly FrameworkElement _setupPanel;
    private bool _isBusy;
    private bool _isClosed;

    public AiDesktopOrganizeWindow(App app)
    {
        _app = app;
        _loc = app.LocalizationService;
        Title = _loc.T("AiOrganize.Window.Title");
        _ = WindowsCompatibilityService.ApplySafeBackdrop(this);

        _hWnd = WindowNative.GetWindowHandle(this);
        WindowId windowId = Win32Interop.GetWindowIdFromWindow(_hWnd);
        _appWindow = AppWindow.GetFromWindowId(windowId);
        AppBranding.ApplyWindowIcon(_appWindow);

        AiOrganizeSettingsStore store = AiOrganizeSettingsStore.Current;

        var title = new TextBlock
        {
            Text = _loc.T("AiOrganize.Window.Heading"),
            FontSize = 22,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
        };
        var description = new TextBlock
        {
            Text = _loc.T("AiOrganize.Window.Description"),
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.75
        };
        var categoriesLabel = new TextBlock
        {
            Text = _loc.T("AiOrganize.Categories.Label"),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
        };
        _categoriesBox = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 120,
            MaxHeight = 180,
            PlaceholderText = _loc.T("AiOrganize.Categories.Placeholder"),
            Text = string.Join("\r\n", store.Categories)
        };
        ScrollViewer.SetVerticalScrollBarVisibility(_categoriesBox, ScrollBarVisibility.Auto);
        var categoriesHint = new TextBlock
        {
            Text = _loc.T("AiOrganize.Categories.Hint"),
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12,
            Opacity = 0.65
        };

        _groupTabsBox = new CheckBox
        {
            Content = _loc.T("AiOrganize.Option.GroupTabs"),
            IsChecked = store.GroupIntoTabs
        };
        _fileTypesBox = new CheckBox
        {
            Content = _loc.T("AiOrganize.Option.SortByType"),
            IsChecked = store.SortFilesByType
        };
        _includeOrganizedBox = new CheckBox
        {
            Content = _loc.T("AiOrganize.Option.IncludeOrganized"),
            IsChecked = true
        };
        _hideDesktopBox = new CheckBox
        {
            Content = _loc.T("AiOrganize.Option.DoubleClickHide"),
            IsChecked = store.DoubleClickHidesDesktop
        };

        _organizeButton = new Button
        {
            Content = _loc.T("AiOrganize.Button.Organize"),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Height = 40
        };
        if (Application.Current.Resources.TryGetValue("AccentButtonStyle", out object? accentStyle) &&
            accentStyle is Style style)
        {
            _organizeButton.Style = style;
        }

        _organizeButton.Click += OrganizeButton_Click;

        _explodeButton = new Button { Content = _loc.T("AiOrganize.Button.Explode") };
        _explodeButton.Click += ExplodeButton_Click;
        _undoButton = new Button
        {
            Content = _loc.T("AiOrganize.Button.Undo"),
            IsEnabled = false
        };
        _undoButton.Click += UndoButton_Click;
        var iconsButton = new Button { Content = _loc.T("AiOrganize.Button.Icons") };
        iconsButton.Click += IconsButton_Click;
        var workbenchButton = new Button { Content = _loc.T("AiOrganize.Button.Workbench") };
        workbenchButton.Click += (_, _) => _app.ShowDesktopOrganizationWindow(_hWnd);

        var secondaryRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8
        };
        secondaryRow.Children.Add(_explodeButton);
        secondaryRow.Children.Add(_undoButton);
        secondaryRow.Children.Add(workbenchButton);
        secondaryRow.Children.Add(iconsButton);

        _progressRing = new ProgressRing
        {
            IsActive = false,
            Width = 20,
            Height = 20,
            Visibility = Visibility.Collapsed
        };
        _statusText = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        var statusRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            MinHeight = 28,
            Margin = new Thickness(28, 8, 28, 12)
        };
        statusRow.Children.Add(_progressRing);
        statusRow.Children.Add(_statusText);

        var hotkeyRow = CreateHotkeyRow();

        var privacyNote = new TextBlock
        {
            Text = _loc.T("AiOrganize.Privacy.Note"),
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12,
            Opacity = 0.65
        };

        var panel = new StackPanel { Spacing = 12, Padding = new Thickness(28, 24, 28, 24) };
        panel.Children.Add(title);
        panel.Children.Add(description);
        panel.Children.Add(categoriesLabel);
        panel.Children.Add(_categoriesBox);
        panel.Children.Add(categoriesHint);
        panel.Children.Add(_groupTabsBox);
        panel.Children.Add(_fileTypesBox);
        panel.Children.Add(_includeOrganizedBox);
        // Double-click-to-hide-desktop was removed (Windows has it built in).
        _hideDesktopBox.IsChecked = false;
        panel.Children.Add(_organizeButton);
        panel.Children.Add(secondaryRow);
        panel.Children.Add(hotkeyRow);
        panel.Children.Add(privacyNote);

        _setupPanel = panel;
        _stepHost = new ContentControl
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            IsTabStop = false,
            Content = panel
        };
        var scroller = new ScrollViewer { Content = _stepHost };
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(statusRow, 1);
        root.Children.Add(scroller);
        root.Children.Add(statusRow);
        Content = root;

        double scale = WidgetPositioningService.GetDpiScale(DisplayArea.Primary.WorkArea);
        _appWindow.Resize(new SizeInt32(
            (int)Math.Round(DesiredWidth * scale),
            (int)Math.Round(DesiredHeight * scale)));

        if (!DeskBoxAiService.Shared.HasAnyConfiguredProvider())
        {
            _statusText.Text = _loc.T("AiOrganize.Error.NotConfigured");
        }

        Closed += (_, _) =>
        {
            _isClosed = true;
            try
            {
                SavePreferences();
                _cts?.Cancel();
                _cts?.Dispose();
                _cts = null;
            }
            catch (Exception ex)
            {
                App.Log($"[AiDesktopOrganize] Window close cleanup failed: {ex.Message}");
            }
        };
    }

    public void ShowWindow()
    {
        _appWindow.Show();
        _app.WidgetManager?.BringAuxiliaryWindowToFront(_hWnd, "ai-desktop-organize-shown");
        Activate();
        _ = Win32Helper.SetForegroundWindow(_hWnd);
    }

    private void SetBusy(bool busy, string? status = null)
    {
        _isBusy = busy;
        _stepHost.IsEnabled = !busy;
        _organizeButton.IsEnabled = !busy;
        _explodeButton.IsEnabled = !busy;
        _undoButton.IsEnabled = !busy && (_lastHistoryId is not null || _lastMoves.Count > 0);
        _progressRing.IsActive = busy;
        _progressRing.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        if (status is not null)
        {
            _statusText.Text = status;
        }
    }

    private IReadOnlyList<string> ParseCategories() =>
        _categoriesBox.Text
            .Split(new[] { '\r', '\n', ',', '，', '、', ';', '；' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

    private void SavePreferences()
    {
        bool hide = false;
        AiOrganizeSettingsStore.Current.Update(
            ParseCategories(),
            _groupTabsBox.IsChecked == true,
            hide,
            _fileTypesBox.IsChecked == true);
        if (hide)
        {
            // The blank-desktop double click needs the global mouse hook.
            _ = _app.DesktopDoubleClickActivationService?.TrySetEnabled(true, out _);
        }
    }

    private async void OrganizeButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        SavePreferences();
        SetBusy(true, _loc.T("AiOrganize.Status.Working"));
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        try
        {
            AiDesktopOrganizeService service = _app.CreateAiDesktopOrganizeService();
            AiOrganizeDraft? draft = await service.ProposeAsync(
                AiOrganizeSettingsStore.Current.Categories,
                _fileTypesBox.IsChecked == true,
                _includeOrganizedBox.IsChecked == true,
                _cts.Token);
            if (_isClosed)
            {
                return;
            }

            if (draft is null)
            {
                SetBusy(false, _loc.T("AiOrganize.Result.Nothing"));
                return;
            }

            SetBusy(false, DescribeAiProblem(draft));
            ShowCategoryStep(service, draft);
        }
        catch (Exception ex)
        {
            ReportReviewFailure("Propose", ex);
        }
    }

    private async void IconsButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        SetBusy(true, _loc.T("AiOrganize.Status.Icons"));
        try
        {
            int changed = await _app.CreateAiDesktopOrganizeService().AssignIconsAsync();
            if (!_isClosed)
            {
                SetBusy(false, _loc.Format("AiOrganize.Result.Icons", changed));
            }
        }
        catch (Exception ex)
        {
            ReportReviewFailure("Icons", ex);
        }
    }

    private async void UndoButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy || _lastService is null || (_lastHistoryId is null && _lastMoves.Count == 0))
        {
            return;
        }

        string? historyId = _lastHistoryId;
        SetBusy(true, _loc.T("AiOrganize.Status.Undoing"));
        try
        {
            // Widget-to-widget moves first: the history undo removes the
            // widgets it created once they are empty.
            await _lastService.UndoMovesAsync(_lastMoves);
            _lastMoves = [];
            if (historyId is not null)
            {
                await _lastService.UndoAsync(historyId, _hWnd);
            }
            _lastHistoryId = null;
            _lastService = null;
            SetBusy(false, _loc.T("AiOrganize.Result.Undone"));
            _app.NotifyAiDesktopOrganizeStateChanged();
        }
        catch (Exception ex)
        {
            App.Log($"[AiDesktopOrganize] Undo failed: {ex}");
            SetBusy(false, _loc.Format("AiOrganize.Result.Failed", ex.Message));
        }
    }

    private async void ExplodeButton_Click(object sender, RoutedEventArgs e) =>
        await _app.ToggleAllIconsWindowAsync();
}

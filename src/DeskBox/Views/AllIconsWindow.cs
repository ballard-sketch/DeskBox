using DeskBox.Helpers;
using DeskBox.Models;
using DeskBox.Platform;
using DeskBox.Services;
using DeskBox.Services.DragDrop;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Graphics;
using WinRT.Interop;

namespace DeskBox.Views;

/// <summary>
/// "Explode": a temporary popup that shows every icon of every file widget at
/// once, so nothing stays hidden behind a tab. The widgets and their groups
/// are not touched; files change only through the Explorer menu. Closes on Esc, on losing focus, or shortly
/// after the pointer moves away.
/// </summary>
public sealed partial class AllIconsWindow : Window
{
    private const int MaxItemsPerWidget = 500;
    private const double TileWidth = 92;
    private const double TileHeight = 92;

    private readonly IntPtr _hWnd;
    private readonly AppWindow _appWindow;
    private readonly TextBox _search;
    private readonly StackPanel _sections = new() { Spacing = 12 };
    private readonly List<Section> _content = [];
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _timer;
    private readonly ExplodePeekTracker _tracker = new();
    private DateTimeOffset _shownAt;
    private bool _isClosed;
    private bool _isMenuOpen;

    private sealed record Tile(string Name, Button Button);

    private sealed record Section(FrameworkElement Header, VariableSizedWrapGrid Grid, List<Tile> Tiles);

    public AllIconsWindow(App app)
    {
        LocalizationService loc = app.LocalizationService;
        Title = loc.T("Tray.ExplodeGroups");
        _ = WindowsCompatibilityService.ApplySafeBackdrop(this);
        _hWnd = WindowNative.GetWindowHandle(this);
        _appWindow = AppWindow.GetFromWindowId(Win32Interop.GetWindowIdFromWindow(_hWnd));
        AppBranding.ApplyWindowIcon(_appWindow);
        if (_appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.IsAlwaysOnTop = true;
        }

        _search = new TextBox { PlaceholderText = loc.T("AiOrganize.Overview.Search") };
        _search.TextChanged += (_, _) => ApplyFilter(_search.Text.Trim());

        var root = new Grid { Padding = new Thickness(20, 16, 20, 16), RowSpacing = 12 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.Children.Add(_search);
        var scroller = new ScrollViewer { Content = _sections };
        Grid.SetRow(scroller, 1);
        root.Children.Add(scroller);

        var escape = new KeyboardAccelerator { Key = Windows.System.VirtualKey.Escape };
        escape.Invoked += (_, e) =>
        {
            e.Handled = true;
            Close();
        };
        root.KeyboardAccelerators.Add(escape);
        root.KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;
        Content = root;

        _timer = DispatcherQueue.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(100);
        _timer.Tick += (_, _) => CloseWhenPointerLeft();

        Activated += (_, e) =>
        {
            // Clicking anywhere else dismisses the popup. The short delay
            // ignores focus changes while it is still being brought forward.
            if (e.WindowActivationState == WindowActivationState.Deactivated &&
                !_isMenuOpen &&
                DateTimeOffset.UtcNow - _shownAt > TimeSpan.FromMilliseconds(600))
            {
                DispatcherQueue.TryEnqueue(CloseIfOpen);
            }
        };
        Closed += (_, _) =>
        {
            _isClosed = true;
            _timer.Stop();
        };
    }

    /// <summary>Shows the popup and fills it from the widgets' folders.</summary>
    public async Task ShowAsync(App app)
    {
        RectInt32 work = DisplayArea.Primary.WorkArea;
        int width = (int)(work.Width * 0.7);
        int height = (int)(work.Height * 0.75);
        _appWindow.MoveAndResize(new RectInt32(
            work.X + (work.Width - width) / 2,
            work.Y + (work.Height - height) / 2,
            width,
            height));
        _shownAt = DateTimeOffset.UtcNow;
        _appWindow.Show();
        app.WidgetManager?.BringAuxiliaryWindowToFront(_hWnd, "all-icons-shown");
        Activate();
        _ = Win32Helper.SetForegroundWindow(_hWnd);
        _timer.Start();
        ShellContextMenuProxy.Prewarm();

        List<(string Name, string Folder)> widgets = ResolveWidgets(app);
        foreach ((string name, string folder) in widgets)
        {
            List<string> paths = await Task.Run(() => ReadEntries(folder));
            if (_isClosed)
            {
                return;
            }

            if (paths.Count > 0)
            {
                AddSection(name, paths);
            }
        }

        ApplyFilter(_search.Text.Trim());
    }

    private void CloseIfOpen()
    {
        if (!_isClosed)
        {
            Close();
        }
    }

    // Grouped widgets first, in tab order, then the standalone ones.
    private static List<(string Name, string Folder)> ResolveWidgets(App app)
    {
        var layout = app.SettingsService.Settings.WidgetLayout;
        Dictionary<string, WidgetConfig> files = layout.Widgets
            .Where(widget => widget.WidgetKind == WidgetKind.File &&
                !widget.IsDisabled &&
                !string.IsNullOrWhiteSpace(widget.MappedFolderPath))
            .ToDictionary(widget => widget.Id, StringComparer.Ordinal);

        var ordered = new List<(string, string)>(files.Count);
        foreach (string id in layout.WidgetGroups.SelectMany(group => group.MemberIds).ToList())
        {
            if (files.Remove(id, out WidgetConfig? widget))
            {
                ordered.Add((widget.Name, widget.MappedFolderPath!));
            }
        }

        ordered.AddRange(files.Values.Select(widget => (widget.Name, widget.MappedFolderPath!)));
        return ordered;
    }

    private static List<string> ReadEntries(string folder)
    {
        try
        {
            return new DirectoryInfo(folder)
                .EnumerateFileSystemInfos()
                .Where(entry => (entry.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0)
                .Select(entry => entry.FullName)
                .Order(StringComparer.CurrentCultureIgnoreCase)
                .Take(MaxItemsPerWidget)
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            App.Log($"[AllIcons] Could not read '{folder}': {ex.Message}");
            return [];
        }
    }

    private void AddSection(string title, IReadOnlyList<string> paths)
    {
        var header = new TextBlock
        {
            Text = title,
            FontSize = 15,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
        };
        var grid = new VariableSizedWrapGrid
        {
            Orientation = Orientation.Horizontal,
            ItemWidth = TileWidth,
            ItemHeight = TileHeight
        };
        var tiles = new List<Tile>(paths.Count);
        foreach (string path in paths)
        {
            Tile tile = CreateTile(path);
            tiles.Add(tile);
            grid.Children.Add(tile.Button);
        }

        _sections.Children.Add(header);
        _sections.Children.Add(grid);
        _content.Add(new Section(header, grid, tiles));
    }

    private Tile CreateTile(string path)
    {
        string extension = Path.GetExtension(path);
        string name = extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".url", StringComparison.OrdinalIgnoreCase)
                ? Path.GetFileNameWithoutExtension(path)
                : Path.GetFileName(path);

        var image = new Image { Width = 32, Height = 32 };
        var label = new TextBlock
        {
            Text = name,
            FontSize = 12,
            MaxLines = 2,
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextAlignment = TextAlignment.Center
        };
        var content = new StackPanel { Spacing = 6 };
        content.Children.Add(image);
        content.Children.Add(label);
        var button = new Button
        {
            Content = content,
            Width = TileWidth - 4,
            Height = TileHeight - 4,
            Padding = new Thickness(4),
            VerticalContentAlignment = VerticalAlignment.Top,
            BorderThickness = new Thickness(0),
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Colors.Transparent)
        };
        ToolTipService.SetToolTip(button, name);
        button.Click += async (_, _) =>
        {
            Close();
            try
            {
                _ = await ShellLaunchService.OpenPathAsync(path);
            }
            catch (Exception ex)
            {
                App.Log($"[AllIcons] Could not open '{path}': {ex.Message}");
            }
        };
        button.ContextRequested += async (_, e) =>
        {
            e.Handled = true;
            await ShowExplorerMenuAsync(path);
        };
        _ = LoadIconAsync(image, path);
        return new Tile(name, button);
    }

    // The same native menu the widgets use. It lives in another process, so
    // the popup must not treat the focus change as a dismissal.
    private async Task ShowExplorerMenuAsync(string path)
    {
        if (!Win32Helper.GetCursorPos(out Win32Helper.POINT point))
        {
            return;
        }

        _isMenuOpen = true;
        ShellContextMenuProxy.MenuResult result = ShellContextMenuProxy.MenuResult.Failed;
        try
        {
            result = await ShellContextMenuProxy.ShowAsync(
                StoreVirtualizedPathPolicy.ResolveOutboundShellSourcePath(path),
                point.X,
                point.Y);
        }
        catch (Exception ex)
        {
            App.Log($"[AllIcons] Menu failed for '{path}': {ex.Message}");
        }
        finally
        {
            _isMenuOpen = false;
        }

        if (_isClosed)
        {
            return;
        }

        // A command may have moved or deleted the file, so the list is stale.
        // A menu dismissed by clicking elsewhere closes the popup too.
        if (result == ShellContextMenuProxy.MenuResult.Invoked || !IsPointerOver())
        {
            Close();
        }
        else
        {
            Activate();
        }
    }

    private bool IsPointerOver()
    {
        if (!Win32Helper.GetCursorPos(out Win32Helper.POINT cursor) ||
            !Win32Helper.GetWindowRect(_hWnd, out Win32Helper.RECT rect))
        {
            return true;
        }

        const int Margin = 32;
        return cursor.X >= rect.Left - Margin && cursor.X < rect.Right + Margin &&
            cursor.Y >= rect.Top - Margin && cursor.Y < rect.Bottom + Margin;
    }

    private static async Task LoadIconAsync(Image image, string path)
    {
        try
        {
            image.Source = await IconHelper.GetIconAsync(path, hideShortcutArrowOverlay: true);
        }
        catch (Exception ex)
        {
            App.Log($"[AllIcons] No icon for '{path}': {ex.Message}");
        }
    }

    private void ApplyFilter(string text)
    {
        foreach (Section section in _content)
        {
            // Collapsed children still take a cell in this panel, so the
            // matching tiles are re-added instead of hiding the others.
            section.Grid.Children.Clear();
            foreach (Tile tile in section.Tiles)
            {
                if (tile.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase))
                {
                    section.Grid.Children.Add(tile.Button);
                }
            }

            Visibility visibility = section.Grid.Children.Count > 0
                ? Visibility.Visible
                : Visibility.Collapsed;
            section.Header.Visibility = visibility;
            section.Grid.Visibility = visibility;
        }
    }

    private void CloseWhenPointerLeft()
    {
        bool over = IsPointerOver();
        // Someone typing a search or using the menu is still using the popup.
        bool busy = _isMenuOpen || _search.Text.Length > 0 ||
            (Win32Helper.GetAsyncKeyState(0x01) & 0x8000) != 0;
        if (_tracker.Update(over, overOwnWindow: false, busy, _timer.Interval))
        {
            CloseIfOpen();
        }
    }
}

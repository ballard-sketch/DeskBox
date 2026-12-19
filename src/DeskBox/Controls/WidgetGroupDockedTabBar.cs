using DeskBox.Helpers;
using DeskBox.Models;
using DeskBox.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace DeskBox.Controls;

/// <summary>
/// Tab bar docked to the bottom, left or right edge of a grouped widget
/// (the title-bar tab strip only supports the top edge). Built in code so it
/// can be attached on demand. Side bars stack the tab text upright.
/// </summary>
public sealed partial class WidgetGroupDockedTabBar : Grid
{
    public const double Thickness = 34;
    // Every tab is the same size so each is an equally easy target: its length
    // holds five characters, side by side or stacked.
    // Tabs shrink together down to the minimum so that all of them stay in
    // view; only beyond that does the bar scroll.
    private const double TextTabLength = 88;
    private const double IconSpace = 20;
    private const double IconSize = 14;
    private const double MinimumTabLength = 40;
    private const double TabSpacing = 2;
    private const double EndPadding = 6;
    private const double TabBreadth = Thickness - 4;
    private const double LineHeight = 16;

    private readonly ScrollViewer _scroller = new()
    {
        ZoomMode = ZoomMode.Disabled,
        VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden
    };

    private readonly StackPanel _panel = new();
    private readonly Border _divider = new() { IsHitTestVisible = false };
    private string _dock = WidgetGroupNavigationStyles.TabsBottom;
    private IReadOnlyList<WidgetGroupMemberPresentation> _members = [];
    private Windows.UI.Color? _primary;
    private Windows.UI.Color? _secondary;

    private double _tabLength = TextTabLength;
    private double _lastComputedLength;
    private string _titleIconMode = string.Empty;
    private Windows.UI.Color _iconAccent;
    private string _titleDisplayMode = string.Empty;
    private bool _hoverSwitch;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _hoverTimer;
    private (string WidgetId, double Position)? _press;

    public WidgetGroupDockedTabBar()
    {
        SizeChanged += (_, _) =>
        {
            if (ComputeTabLength() != _lastComputedLength)
            {
                Rebuild();
            }
        };
        Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _scroller.Content = _panel;
        Children.Add(_divider);
        Children.Add(_scroller);
    }

    public event EventHandler<WidgetGroupMemberEventArgs>? MemberInvoked;

    public event EventHandler<WidgetGroupMemberEventArgs>? RemoveMemberRequested;

    public event EventHandler<WidgetGroupReorderEventArgs>? ReorderRequested;

    public string Dock => _dock;

    private double _tabCornerRadius = 4;

    /// <summary>Follows the widget corner setting: square widgets get square tabs.</summary>
    public void SetOuterCornerRadius(double outerRadius)
    {
        double radius = Math.Clamp(outerRadius * 0.5, 0, 8);
        if (radius != _tabCornerRadius)
        {
            _tabCornerRadius = radius;
            Rebuild();
        }
    }

    public void SetColors(Windows.UI.Color primary, Windows.UI.Color secondary)
    {
        _primary = primary;
        _secondary = secondary;
        Rebuild();
    }

    public void SetIconStyle(string titleIconMode, Windows.UI.Color accent, string titleDisplayMode)
    {
        _titleIconMode = titleIconMode;
        _iconAccent = accent;
        _titleDisplayMode = titleDisplayMode;
    }

    // Icons and text follow the same group settings as the title-bar tabs.
    private bool WantsIcon =>
        _titleDisplayMode != WidgetGroupTitleDisplayModes.TextOnly &&
        WidgetTitleIconModeNames.NormalizeMode(_titleIconMode) != WidgetTitleIconMode.Hidden;

    private bool ShowText => _titleDisplayMode != WidgetGroupTitleDisplayModes.IconOnly || !WantsIcon;

    // Names come first: when the tabs are too short to hold both, the icons go.
    private bool _iconsFit = true;

    private bool ShowIcon => WantsIcon && _iconsFit;

    private double MaximumTabLength =>
        (ShowText ? TextTabLength : 24) + (WantsIcon ? IconSpace : 0);

    public void SetState(
        string dockStyle,
        IReadOnlyList<WidgetGroupMemberPresentation> members,
        bool hoverSwitch)
    {
        CancelHoverSwitch();
        _dock = dockStyle;
        _members = members;
        _hoverSwitch = hoverSwitch;
        Rebuild();
    }

    private void Rebuild()
    {
        bool vertical = _dock != WidgetGroupNavigationStyles.TabsBottom;
        _panel.Children.Clear();
        _panel.Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal;
        _panel.Spacing = TabSpacing;
        // Tabs stand on the edge that faces the content, as the title-bar tabs do.
        _panel.Padding = _dock switch
        {
            WidgetGroupNavigationStyles.TabsLeft => new Thickness(4, EndPadding, 0, EndPadding),
            WidgetGroupNavigationStyles.TabsRight => new Thickness(0, EndPadding, 4, EndPadding),
            _ => new Thickness(EndPadding, 0, EndPadding, 4)
        };
        Windows.UI.Color line = _primary ?? Microsoft.UI.Colors.White;
        _divider.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(0x1A, line.R, line.G, line.B));
        _divider.Width = vertical ? 1 : double.NaN;
        _divider.Height = vertical ? double.NaN : 1;
        _divider.HorizontalAlignment = _dock switch
        {
            WidgetGroupNavigationStyles.TabsLeft => HorizontalAlignment.Right,
            WidgetGroupNavigationStyles.TabsRight => HorizontalAlignment.Left,
            _ => HorizontalAlignment.Stretch
        };
        _divider.VerticalAlignment = vertical ? VerticalAlignment.Stretch : VerticalAlignment.Top;
        _tabLength = _lastComputedLength = ComputeTabLength();
        _iconsFit = !ShowText || _tabLength >= LongestNameLength(vertical) + IconSpace + 8;
        if (!_iconsFit)
        {
            _tabLength = Math.Min(_tabLength, TextTabLength);
        }

        _scroller.HorizontalScrollMode = vertical ? ScrollMode.Disabled : ScrollMode.Enabled;
        _scroller.VerticalScrollMode = vertical ? ScrollMode.Enabled : ScrollMode.Disabled;
        _scroller.HorizontalAlignment = HorizontalAlignment.Stretch;
        _scroller.VerticalAlignment = VerticalAlignment.Stretch;

        if (vertical)
        {
            Width = Thickness;
            Height = double.NaN;
            HorizontalAlignment = _dock == WidgetGroupNavigationStyles.TabsLeft
                ? HorizontalAlignment.Left
                : HorizontalAlignment.Right;
            VerticalAlignment = VerticalAlignment.Stretch;
        }
        else
        {
            Height = Thickness;
            Width = double.NaN;
            HorizontalAlignment = HorizontalAlignment.Stretch;
            VerticalAlignment = VerticalAlignment.Bottom;
        }

        foreach (WidgetGroupMemberPresentation member in _members)
        {
            _panel.Children.Add(CreateTab(member, vertical));
        }
    }

    private double ComputeTabLength()
    {
        double available = _dock == WidgetGroupNavigationStyles.TabsBottom ? ActualWidth : ActualHeight;
        if (available <= 0 || _members.Count == 0)
        {
            return MaximumTabLength;
        }

        double each = (available - EndPadding * 2 - TabSpacing * (_members.Count - 1)) / _members.Count;
        return Math.Clamp(Math.Floor(each), MinimumTabLength, MaximumTabLength);
    }

    private double LongestNameLength(bool vertical) => _members
        .Select(member => WidgetGroupNavigationStyles.TruncateTabName(member.Name))
        .Select(name => vertical
            ? WidgetGroupNavigationStyles.SplitVerticalLabel(name).Count * LineHeight
            : name.Sum(character => char.IsAscii(character) ? 7.0 : 12.0))
        .DefaultIfEmpty(0)
        .Max();

    /// <summary>Characters that fit a tab of the current length.</summary>
    private int NameSlots => Math.Clamp(
        (int)((_tabLength - 8 - (ShowIcon ? IconSpace : 0)) / LineHeight), 2, WidgetGroupNavigationStyles.TabNameSlots);

    /// <summary>Upright text read from top to bottom, one character per line.</summary>
    private StackPanel CreateStackedLabel(string name, Func<string, TextBlock> createText)
    {
        var stack = new StackPanel { IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center };
        double used = 0;
        foreach (string line in WidgetGroupNavigationStyles.SplitVerticalLabel(name))
        {
            TextBlock text = createText(line == "…" ? "︙" : line);
            text.LineHeight = LineHeight;
            text.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            text.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            double width = Math.Ceiling(text.DesiredSize.Width);
            bool fitsAcross = width <= TabBreadth - 2;
            used += fitsAcross ? LineHeight : width;
            // Mixed single letters and characters can need more lines than
            // their width-based allowance; the tab never grows for them.
            if (used > _tabLength - 4 - (ShowIcon ? IconSpace : 0))
            {
                break;
            }

            if (fitsAcross)
            {
                stack.Children.Add(text);
                continue;
            }

            // A long Latin word does not fit across the bar, so this one run
            // lies on its side. Rotation does not change layout size, and a
            // Canvas keeps the text from being squeezed.
            var host = new Canvas { Width = TabBreadth - 2, Height = width };
            Canvas.SetLeft(text, (host.Width - text.DesiredSize.Width) / 2);
            Canvas.SetTop(text, (host.Height - text.DesiredSize.Height) / 2);
            text.RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5);
            text.RenderTransform = new RotateTransform { Angle = 90 };
            host.Children.Add(text);
            stack.Children.Add(host);
        }

        return stack;
    }

    private Button CreateTab(WidgetGroupMemberPresentation member, bool vertical)
    {
        Windows.UI.Color primary = _primary ?? Windows.UI.Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF);
        Windows.UI.Color secondary = _secondary ?? Windows.UI.Color.FromArgb(0xC5, 0xFF, 0xFF, 0xFF);

        Brush foreground = new SolidColorBrush(member.IsActive ? primary : secondary);
        Windows.UI.Text.FontWeight weight = member.IsActive
            ? Microsoft.UI.Text.FontWeights.SemiBold
            : Microsoft.UI.Text.FontWeights.Normal;
        TextBlock CreateText(string text) => new()
        {
            Text = text,
            FontSize = 12,
            TextWrapping = TextWrapping.NoWrap,
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = foreground,
            FontWeight = weight
        };

        var content = new StackPanel
        {
            Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        if (ShowIcon)
        {
            var icon = new WidgetTitleIcon
            {
                Glyph = member.Glyph,
                IconKind = member.IconKind,
                CustomEmoji = member.CustomTitleIconEmoji,
                CustomImageSource = WidgetTitleIconImageSourceFactory.TryCreate(member.CustomTitleIconImagePath),
                Mode = _titleIconMode,
                AccentColor = _iconAccent,
                IconSize = IconSize,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = !ShowText ? new Thickness(0)
                    : vertical ? new Thickness(0, 0, 0, 5) : new Thickness(0, 0, 5, 0)
            };
            content.Children.Add(icon);
        }

        if (ShowText && vertical)
        {
            content.Children.Add(CreateStackedLabel(
                WidgetGroupNavigationStyles.TruncateTabName(member.Name, NameSlots), CreateText));
        }
        else if (ShowText)
        {
            TextBlock label = CreateText(
                WidgetGroupNavigationStyles.TruncateTabName(member.Name, NameSlots));
            label.MaxWidth = _tabLength - 8 - (ShowIcon ? IconSpace : 0);
            label.TextTrimming = TextTrimming.CharacterEllipsis;
            content.Children.Add(label);
        }

        // The selected tab is filled and outlined on three sides, open toward
        // the content; a thin line separates two unselected neighbours.
        int position = _members.ToList().FindIndex(other => other.WidgetId == member.WidgetId);
        bool separated = !member.IsActive && position >= 0 && position < _members.Count - 1 &&
            !_members[position + 1].IsActive;
        double radius = _tabCornerRadius;
        CornerRadius corners = _dock switch
        {
            WidgetGroupNavigationStyles.TabsLeft => new CornerRadius(radius, 0, 0, radius),
            WidgetGroupNavigationStyles.TabsRight => new CornerRadius(0, radius, radius, 0),
            _ => new CornerRadius(0, 0, radius, radius)
        };
        Thickness border = member.IsActive
            ? _dock switch
            {
                WidgetGroupNavigationStyles.TabsLeft => new Thickness(1, 1, 0, 1),
                WidgetGroupNavigationStyles.TabsRight => new Thickness(0, 1, 1, 1),
                _ => new Thickness(1, 0, 1, 1)
            }
            : !separated ? new Thickness(0)
            : vertical ? new Thickness(0, 0, 0, 1) : new Thickness(0, 0, 1, 0);

        var button = new Button
        {
            Content = content,
            Padding = new Thickness(0),
            MinHeight = 0,
            MinWidth = 0,
            BorderThickness = border,
            BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(
                member.IsActive ? (byte)0x33 : (byte)0x1F, primary.R, primary.G, primary.B)),
            CornerRadius = member.IsActive ? corners : new CornerRadius(0),
            Background = member.IsActive
                ? (Brush)new SolidColorBrush(Windows.UI.Color.FromArgb(0x24, primary.R, primary.G, primary.B))
                : new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            Tag = member.WidgetId
        };
        button.Width = vertical ? TabBreadth : _tabLength;
        button.Height = vertical ? _tabLength : TabBreadth;

        ToolTipService.SetToolTip(button, member.Name);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, member.Name);
        AttachDragAndHover(button, member);
        button.ContextFlyout = CreateMenu(member);
        button.Click += (_, _) =>
        {
            if (!member.IsActive)
            {
                Invoke(member.WidgetId);
            }
        };
        return button;
    }

    private void AttachDragAndHover(Button button, WidgetGroupMemberPresentation member)
    {
        // Buttons swallow pointer events, so these listen to handled ones too.
        button.AddHandler(PointerPressedEvent, new PointerEventHandler((_, e) =>
        {
            CancelHoverSwitch();
            _press = e.GetCurrentPoint(button).Properties.IsLeftButtonPressed
                ? (member.WidgetId, Along(e))
                : null;
        }), handledEventsToo: true);
        button.AddHandler(PointerReleasedEvent, new PointerEventHandler((_, e) =>
        {
            if (_press is not { } press || press.WidgetId != member.WidgetId)
            {
                return;
            }

            _press = null;
            double position = Along(e);
            if (Math.Abs(position - press.Position) < 8 || _members.Count < 2)
            {
                return;
            }

            int target = Math.Clamp(
                (int)((position - EndPadding) / (_tabLength + TabSpacing)), 0, _members.Count - 1);
            RequestReorder(member.WidgetId, _members[target].WidgetId);
        }), handledEventsToo: true);
        button.PointerEntered += (_, _) =>
        {
            if (!_hoverSwitch || member.IsActive)
            {
                return;
            }

            CancelHoverSwitch();
            _hoverTimer = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread().CreateTimer();
            _hoverTimer.Interval = TimeSpan.FromMilliseconds(400);
            _hoverTimer.IsRepeating = false;
            _hoverTimer.Tick += (_, _) => Invoke(member.WidgetId);
            _hoverTimer.Start();
        };
        button.PointerExited += (_, _) => CancelHoverSwitch();
    }

    private double Along(PointerRoutedEventArgs e)
    {
        Windows.Foundation.Point point = e.GetCurrentPoint(_panel).Position;
        return _dock == WidgetGroupNavigationStyles.TabsBottom ? point.X : point.Y;
    }

    private void CancelHoverSwitch()
    {
        _hoverTimer?.Stop();
        _hoverTimer = null;
    }

    private void Invoke(string widgetId) => MemberInvoked?.Invoke(
        this,
        new WidgetGroupMemberEventArgs(widgetId, WidgetGroupSwitchOrigin.Picker));

    private void RequestReorder(string sourceId, string targetId)
    {
        if (sourceId != targetId)
        {
            ReorderRequested?.Invoke(this, new WidgetGroupReorderEventArgs(sourceId, targetId));
        }
    }

    private MenuFlyout CreateMenu(WidgetGroupMemberPresentation member)
    {
        var flyout = new MenuFlyout();
        flyout.Items.Add(new MenuFlyoutItem { Text = member.Name, IsEnabled = false });
        int index = _members.ToList().FindIndex(other => other.WidgetId == member.WidgetId);

        void Add(string key, string glyph, Action action)
        {
            var item = new MenuFlyoutItem
            {
                Text = WidgetGroupTitleSwitcher.T(key),
                Icon = new FontIcon { Glyph = glyph }
            };
            item.Click += (_, _) => action();
            flyout.Items.Add(item);
        }

        if (index > 0)
        {
            string previous = _members[index - 1].WidgetId;
            Add("Widget.Stack.MoveUp", "\uE74A", () => RequestReorder(member.WidgetId, previous));
        }

        if (index >= 0 && index < _members.Count - 1)
        {
            string next = _members[index + 1].WidgetId;
            Add("Widget.Stack.MoveDown", "\uE74B", () => RequestReorder(member.WidgetId, next));
        }

        Add("Widget.Group.RemoveCurrent", "\uE7E8", () => RemoveMemberRequested?.Invoke(
            this, new WidgetGroupMemberEventArgs(member.WidgetId)));
        return flyout;
    }
}

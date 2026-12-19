using DeskBox.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace DeskBox.Controls;

/// <summary>
/// Tab bar docked to the bottom, left or right edge of a grouped widget
/// (the title-bar tab strip only supports the top edge). Built in code so it
/// can be attached on demand. Side bars stack the tab text upright.
/// </summary>
public sealed partial class WidgetGroupDockedTabBar : Grid
{
    public const double Thickness = 30;
    // Every tab is the same size so each is an equally easy target: its length
    // holds five characters, side by side or stacked.
    private const double TabLength = 88;
    private const double TabBreadth = Thickness - 4;
    private const double LineHeight = 16;

    private readonly ScrollViewer _scroller = new()
    {
        ZoomMode = ZoomMode.Disabled,
        VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden
    };

    private readonly StackPanel _panel = new();
    private string _dock = WidgetGroupNavigationStyles.TabsBottom;
    private IReadOnlyList<WidgetGroupMemberPresentation> _members = [];
    private Windows.UI.Color? _primary;
    private Windows.UI.Color? _secondary;

    public WidgetGroupDockedTabBar()
    {
        Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _scroller.Content = _panel;
        Children.Add(_scroller);
    }

    public event EventHandler<WidgetGroupMemberEventArgs>? MemberInvoked;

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

    public void SetState(string dockStyle, IReadOnlyList<WidgetGroupMemberPresentation> members)
    {
        _dock = dockStyle;
        _members = members;
        Rebuild();
    }

    private void Rebuild()
    {
        bool vertical = _dock != WidgetGroupNavigationStyles.TabsBottom;
        _panel.Children.Clear();
        _panel.Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal;
        _panel.Spacing = 2;
        _panel.Padding = new Thickness(vertical ? 2 : 6, vertical ? 6 : 2, vertical ? 2 : 6, vertical ? 6 : 2);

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

    /// <summary>Upright text read from top to bottom, one character per line.</summary>
    private static StackPanel CreateStackedLabel(string name, Func<string, TextBlock> createText)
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
            if (used > TabLength - 4)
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

        UIElement content;
        if (vertical)
        {
            content = CreateStackedLabel(
                WidgetGroupNavigationStyles.TruncateTabName(member.Name), CreateText);
        }
        else
        {
            TextBlock label = CreateText(WidgetGroupNavigationStyles.TruncateTabName(member.Name));
            label.MaxWidth = TabLength - 8;
            label.TextTrimming = TextTrimming.CharacterEllipsis;
            content = label;
        }

        var button = new Button
        {
            Content = content,
            Padding = new Thickness(0),
            MinHeight = 0,
            MinWidth = 0,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(_tabCornerRadius),
            Background = member.IsActive
                ? (Brush)new SolidColorBrush(Windows.UI.Color.FromArgb(0x33, primary.R, primary.G, primary.B))
                : new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            Tag = member.WidgetId
        };
        button.Width = vertical ? TabBreadth : TabLength;
        button.Height = vertical ? TabLength : TabBreadth;

        ToolTipService.SetToolTip(button, member.Name);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, member.Name);
        button.Click += (_, _) =>
        {
            if (!member.IsActive)
            {
                MemberInvoked?.Invoke(
                    this,
                    new WidgetGroupMemberEventArgs(member.WidgetId, WidgetGroupSwitchOrigin.Picker));
            }
        };
        return button;
    }
}

using DeskBox.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace DeskBox.Controls;

/// <summary>
/// Tab bar docked to the bottom, left or right edge of a grouped widget
/// (the title-bar tab strip only supports the top edge). Built in code so it
/// can be attached on demand. Side bars rotate the tab text 90 degrees.
/// </summary>
public sealed partial class WidgetGroupDockedTabBar : Grid
{
    public const double Thickness = 30;
    private const double MaxLabelLength = 140;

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

    private Button CreateTab(WidgetGroupMemberPresentation member, bool vertical)
    {
        Windows.UI.Color primary = _primary ?? Windows.UI.Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF);
        Windows.UI.Color secondary = _secondary ?? Windows.UI.Color.FromArgb(0xC5, 0xFF, 0xFF, 0xFF);

        var label = new TextBlock
        {
            Text = member.Name,
            FontSize = 12,
            MaxWidth = MaxLabelLength,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = new SolidColorBrush(member.IsActive ? primary : secondary),
            FontWeight = member.IsActive
                ? Microsoft.UI.Text.FontWeights.SemiBold
                : Microsoft.UI.Text.FontWeights.Normal
        };

        UIElement content = label;
        if (vertical)
        {
            // Rotated text does not change layout size, so reserve the
            // swapped extent explicitly: width = bar thickness, height = text length.
            // A Canvas lays the label out at its full width; a Grid would
            // squeeze it to the bar thickness and ellipsize it away.
            label.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            double length = Math.Ceiling(label.DesiredSize.Width) + 18;
            label.RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5);
            label.RenderTransform = new RotateTransform
            {
                Angle = _dock == WidgetGroupNavigationStyles.TabsLeft ? -90 : 90
            };
            var host = new Canvas { Width = Thickness - 6, Height = length };
            Canvas.SetLeft(label, (host.Width - label.DesiredSize.Width) / 2);
            Canvas.SetTop(label, (length - label.DesiredSize.Height) / 2);
            host.Children.Add(label);
            content = host;
        }
        else
        {
            label.Margin = new Thickness(10, 0, 10, 0);
        }

        var button = new Button
        {
            Content = content,
            Padding = new Thickness(0),
            MinHeight = 0,
            MinWidth = 0,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(6),
            Background = member.IsActive
                ? (Brush)new SolidColorBrush(Windows.UI.Color.FromArgb(0x33, primary.R, primary.G, primary.B))
                : new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            Tag = member.WidgetId
        };
        if (!vertical)
        {
            button.Height = Thickness - 6;
        }
        else
        {
            button.Width = Thickness - 4;
        }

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

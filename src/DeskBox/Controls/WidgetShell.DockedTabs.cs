using DeskBox.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace DeskBox.Controls;

public sealed partial class WidgetShell
{
    private WidgetGroupDockedTabBar? _dockedTabBar;

    /// <summary>
    /// Shows the bottom/left/right docked tab bar for groups whose navigation
    /// style asks for one, reserving its edge of the content area; removes it
    /// otherwise.
    /// </summary>
    private void UpdateDockedTabBar()
    {
        string? style = _groupPresentation?.NavigationStyle;
        bool wanted = _groupPresentation is { Members.Count: > 1 } &&
                      WidgetGroupNavigationStyles.UsesDockedTabBar(style) &&
                      !_isCollapsed;
        if (!wanted)
        {
            if (_dockedTabBar is not null)
            {
                _dockedTabBar.Visibility = Visibility.Collapsed;
                ContentCornerClipHost.Margin = new Thickness(0);
            }

            return;
        }

        if (_dockedTabBar is null)
        {
            _dockedTabBar = new WidgetGroupDockedTabBar();
            _dockedTabBar.MemberInvoked += (_, e) => GroupMemberInvoked?.Invoke(this, e);
            Grid.SetRow(_dockedTabBar, 1);
            ShellRoot.Children.Add(_dockedTabBar);
            if (_hasPendingGroupTitleForeground)
            {
                _dockedTabBar.SetColors(_groupTitlePrimaryColor, _groupTitleSecondaryColor);
            }
        }

        _dockedTabBar.SetOuterCornerRadius(_expandedOuterCornerRadius);
        _dockedTabBar.SetState(style!, _groupPresentation!.Members);
        _dockedTabBar.Visibility = Visibility.Visible;
        double t = WidgetGroupDockedTabBar.Thickness;
        ContentCornerClipHost.Margin = style switch
        {
            WidgetGroupNavigationStyles.TabsLeft => new Thickness(t, 0, 0, 0),
            WidgetGroupNavigationStyles.TabsRight => new Thickness(0, 0, t, 0),
            _ => new Thickness(0, 0, 0, t)
        };
    }
}

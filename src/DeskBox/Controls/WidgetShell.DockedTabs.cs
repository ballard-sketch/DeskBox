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
                ShowGroupTitleName(true);
            }

            return;
        }

        if (_dockedTabBar is null)
        {
            _dockedTabBar = new WidgetGroupDockedTabBar();
            _dockedTabBar.MemberInvoked += (_, e) => GroupMemberInvoked?.Invoke(this, e);
            _dockedTabBar.RemoveMemberRequested += (_, e) => GroupMemberRemoveRequested?.Invoke(this, e);
            _dockedTabBar.ReorderRequested += (_, e) =>
            {
                if (GroupMemberReorderRequested is { } handler)
                {
                    handler(this, e);
                }
                else
                {
                    e.Complete(false);
                }
            };
            Grid.SetRow(_dockedTabBar, 1);
            ShellRoot.Children.Add(_dockedTabBar);
            if (_hasPendingGroupTitleForeground)
            {
                _dockedTabBar.SetColors(_groupTitlePrimaryColor, _groupTitleSecondaryColor);
            }
        }

        _dockedTabBar.SetOuterCornerRadius(_expandedOuterCornerRadius);
        _dockedTabBar.SetState(
            style!, _groupPresentation!.Members, _groupPresentation.HoverSwitchEnabled);
        ShowGroupTitleName(false);
        _dockedTabBar.Visibility = Visibility.Visible;
        double t = WidgetGroupDockedTabBar.Thickness;
        ContentCornerClipHost.Margin = style switch
        {
            WidgetGroupNavigationStyles.TabsLeft => new Thickness(t, 0, 0, 0),
            WidgetGroupNavigationStyles.TabsRight => new Thickness(0, 0, t, 0),
            _ => new Thickness(0, 0, 0, t)
        };
    }

    // The docked bar already names the active tab. The title row stays for the
    // buttons and for dragging the window.
    private void ShowGroupTitleName(bool visible)
    {
        WidgetGroupTitleSwitcher? switcher = visible ? GroupTitleSwitcher : EnsureGroupTitleSwitcher();
        if (switcher is not null)
        {
            switcher.Opacity = visible ? 1 : 0;
            switcher.IsHitTestVisible = visible;
        }
    }
}

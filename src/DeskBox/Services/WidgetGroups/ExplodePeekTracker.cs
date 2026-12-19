namespace DeskBox.Services;

/// <summary>
/// Decides when a temporary "exploded" view folds back: once the pointer has
/// visited a widget and then stayed away, or if it never arrives at all.
/// </summary>
internal sealed class ExplodePeekTracker
{
    internal static readonly TimeSpan LeaveDelay = TimeSpan.FromMilliseconds(600);
    internal static readonly TimeSpan ArrivalTimeout = TimeSpan.FromSeconds(8);

    private bool _visited;
    private TimeSpan _away;

    /// <param name="overWidget">Pointer is on or right beside an exploded widget.</param>
    /// <param name="overOwnWindow">Pointer is on another DeskBox window, such as a menu.</param>
    /// <param name="buttonDown">A click or drag is in progress.</param>
    /// <returns>True when the widgets should be gathered now.</returns>
    internal bool Update(bool overWidget, bool overOwnWindow, bool buttonDown, TimeSpan elapsed)
    {
        _visited |= overWidget;
        if (overWidget || buttonDown || (_visited && overOwnWindow))
        {
            _away = TimeSpan.Zero;
            return false;
        }

        _away += elapsed;
        return _away >= (_visited ? LeaveDelay : ArrivalTimeout);
    }
}

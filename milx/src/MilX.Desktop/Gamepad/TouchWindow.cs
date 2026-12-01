namespace MilX.Desktop.Gamepad;

/// <summary>
/// Two fingers as the two edges of an integration window.
///
/// The touchpad's width stands for the retention range the peak panel shows, so the window is
/// drawn where it is seen: the left finger is the start, the right one the end, whichever finger
/// touched first. Landmarks (the run's own borders, the apex) are reported when an edge crosses
/// them, so the controller can give a detent under the thumb at each one.
/// </summary>
public sealed class TouchWindow
{
    private double _lastFrom = double.NaN;
    private double _lastTo = double.NaN;

    /// <summary>The narrowest window the gesture will produce, in minutes.</summary>
    public double MinimumWidth { get; init; } = 0.005;

    public double From { get; private set; } = double.NaN;
    public double To { get; private set; } = double.NaN;
    public bool IsValid => !double.IsNaN(From) && !double.IsNaN(To) && To > From;

    public void Reset()
    {
        From = To = _lastFrom = _lastTo = double.NaN;
    }

    /// <summary>
    /// Places the window from two finger positions (0…1) over the view <paramref name="viewMin"/>…<paramref name="viewMax"/>.
    /// Returns how many landmarks an edge crossed since the last call.
    /// </summary>
    public int Update(double x1, double x2, double viewMin, double viewMax, IReadOnlyList<double>? landmarks = null)
    {
        if (double.IsNaN(viewMin) || double.IsNaN(viewMax) || viewMax <= viewMin) return 0;
        var a = viewMin + Math.Clamp(Math.Min(x1, x2), 0, 1) * (viewMax - viewMin);
        var b = viewMin + Math.Clamp(Math.Max(x1, x2), 0, 1) * (viewMax - viewMin);
        if (b - a < MinimumWidth)
        {
            var mid = (a + b) / 2;
            a = mid - MinimumWidth / 2;
            b = mid + MinimumWidth / 2;
        }
        From = a;
        To = b;
        var crossings = 0;
        if (landmarks is not null && !double.IsNaN(_lastFrom))
        {
            foreach (var m in landmarks)
            {
                if (double.IsNaN(m)) continue;
                if (Crossed(_lastFrom, a, m)) crossings++;
                if (Crossed(_lastTo, b, m)) crossings++;
            }
        }
        _lastFrom = a;
        _lastTo = b;
        return crossings;
    }

    private static bool Crossed(double before, double after, double mark) =>
        (before < mark && after >= mark) || (before > mark && after <= mark);
}

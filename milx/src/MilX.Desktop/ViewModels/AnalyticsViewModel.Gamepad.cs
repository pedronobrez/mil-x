using Avalonia;
using MilX.Desktop.Controls;
using MilX.Desktop.Gamepad;
using MilX.Pipeline.Curation;

namespace MilX.Desktop.ViewModels;

/// <summary>
/// What the game controller asks of the review, beyond the commands the keyboard already reaches:
/// moving and zooming the retention view of the peak panels, stepping through samples and evidence
/// tabs, a provisional integration window drawn while two fingers are on the touchpad, the peaks the
/// Δm/z ruler measures, and the confidence index of the selected feature.
/// </summary>
public sealed partial class AnalyticsViewModel
{
    /// <summary>The label a provisional window carries, so it can be found and taken away again.</summary>
    private const string TouchpadWindowLabel = "touchpad";

    /// <summary>The evidence tabs, in order: MS/MS, Isotopes, Candidates, Abundance, Feature map, Samples, Statistics, Trend, Other polarity.</summary>
    public const int EvidenceTabCount = 9;
    public const int Ms2Tab = 0;
    public const int IsotopeTab = 1;

    private ReviewPanelViewModel? FocusedPanel()
    {
        var id = SelectedSampleRow?.Peak.FileId;
        if (id is not null && _allPanels.TryGetValue(id.Value, out var p)) return p;
        return Panels.FirstOrDefault() ?? _allPanels.Values.FirstOrDefault();
    }

    /// <summary>The retention range the panel in focus shows; NaN when no trace is loaded.</summary>
    public (double Min, double Max) CurrentRtView()
    {
        var panel = FocusedPanel();
        if (panel is null) return (double.NaN, double.NaN);
        return ViewOf(panel);
    }

    private static (double Min, double Max) ViewOf(ReviewPanelViewModel panel)
    {
        if (!double.IsNaN(panel.FixedXMin) && !double.IsNaN(panel.FixedXMax) && panel.FixedXMax > panel.FixedXMin)
            return (panel.FixedXMin, panel.FixedXMax);
        if (panel.FullTrace.Count == 0) return (double.NaN, double.NaN);
        return (panel.FullTrace[0].X, panel.FullTrace[^1].X);
    }

    private IEnumerable<ReviewPanelViewModel> ViewTargets()
    {
        if (LinkX) return _allPanels.Values.Where(p => p.FullTrace.Count > 0);
        var focused = FocusedPanel();
        return focused is null ? Enumerable.Empty<ReviewPanelViewModel>() : new[] { focused };
    }

    /// <summary>Moves the retention view by a fraction of its width; positive is later retention.</summary>
    public void PanRt(double fraction)
    {
        if (fraction == 0) return;
        foreach (var panel in ViewTargets())
        {
            var (min, max) = ViewOf(panel);
            if (double.IsNaN(min)) continue;
            var shift = (max - min) * fraction;
            panel.FixedXMin = min + shift;
            panel.FixedXMax = max + shift;
        }
    }

    /// <summary>Scales the retention view about its centre; a factor below one zooms in.</summary>
    public void ZoomRt(double factor)
    {
        if (factor <= 0 || Math.Abs(factor - 1) < 1e-9) return;
        foreach (var panel in ViewTargets())
        {
            var (min, max) = ViewOf(panel);
            if (double.IsNaN(min)) continue;
            var centre = (min + max) / 2;
            var half = Math.Clamp((max - min) / 2 * factor, 0.01, 60);
            panel.FixedXMin = centre - half;
            panel.FixedXMax = centre + half;
        }
    }

    /// <summary>The view the zoom mode gives, as when the feature was opened.</summary>
    public void ResetRtView() => ApplyAllViews();

    /// <summary>Every panel framed on its own integrated peak, one peak width either side.</summary>
    public void ZoomToPeaks()
    {
        foreach (var panel in _allPanels.Values.Where(p => p.FullTrace.Count > 0))
        {
            var p = panel.Sample;
            if (!p.HasPeak || double.IsNaN(p.RtLeft) || double.IsNaN(p.RtRight)) continue;
            var w = Math.Max(0.05, p.RtRight - p.RtLeft);
            panel.FixedXMin = p.RtLeft - w;
            panel.FixedXMax = p.RtRight + w;
        }
    }

    /// <summary>Where the window edges should give a detent: the run's own borders and the apex in the sample in focus.</summary>
    public IReadOnlyList<double> IntegrationLandmarks()
    {
        var p = FocusedPanel()?.Sample;
        if (p is null || !p.HasPeak) return Array.Empty<double>();
        return new[] { p.RtLeft, p.Rt, p.RtRight };
    }

    /// <summary>
    /// Where a window shaped with the sticks starts: the window in the integration boxes, else the
    /// peak of the sample in focus, else the middle third of the view. Null with no trace on screen.
    /// </summary>
    public (double From, double To)? IntegrationWindowOrPeak()
    {
        if (TryIntegrationWindow(out var from, out var to)) return (from, to);
        var peak = FocusedPanel()?.Sample;
        if (peak is { HasPeak: true } && !double.IsNaN(peak.RtLeft) && !double.IsNaN(peak.RtRight) && peak.RtRight > peak.RtLeft)
            return (peak.RtLeft, peak.RtRight);
        var (min, max) = CurrentRtView();
        if (double.IsNaN(min) || max <= min) return null;
        var third = (max - min) / 3;
        return (min + third, max - third);
    }

    /// <summary>Shows a window being drawn on the touchpad on every panel, without touching the integration boxes yet.</summary>
    public void PreviewIntegrationWindow(double from, double to)
    {
        if (double.IsNaN(from) || double.IsNaN(to) || to <= from) return;
        foreach (var panel in _allPanels.Values)
        {
            var kept = (panel.Windows ?? Array.Empty<ShadedWindow>()).Where(w => w.Label != TouchpadWindowLabel);
            panel.Windows = kept.Append(new ShadedWindow(from, to, WindowKind.Neutral, TouchpadWindowLabel)).ToList();
        }
        IntegrationHint = $"Touchpad window {from:F3}–{to:F3} min. Click the touchpad to set it, lift the fingers to cancel.";
    }

    public void ClearIntegrationPreview()
    {
        foreach (var panel in _allPanels.Values)
        {
            if (panel.Windows is null || panel.Windows.All(w => w.Label != TouchpadWindowLabel)) continue;
            panel.Windows = panel.Windows.Where(w => w.Label != TouchpadWindowLabel).ToList();
        }
    }

    /// <summary>Moves the sample in focus along the review grid; the page follows.</summary>
    public bool StepSample(int delta)
    {
        var rows = SampleRows;
        if (rows.Count == 0) return false;
        var i = SelectedSampleRow is null ? (delta > 0 ? -1 : rows.Count) : rows.ToList().IndexOf(SelectedSampleRow);
        var next = Math.Clamp(i + delta, 0, rows.Count - 1);
        if (next == i) return false;
        SelectedSampleRow = rows[next];   // the panel highlight and the page follow in OnSelectedSampleRowChanged
        return true;
    }

    public void StepEvidenceTab(int delta) => EvidenceTab = ((EvidenceTab + delta) % EvidenceTabCount + EvidenceTabCount) % EvidenceTabCount;

    /// <summary>Magnifies the sample in focus, or closes the magnified panel.</summary>
    public void ToggleMagnifyFocused() => MagnifiedPanel = MagnifiedPanel is null ? FocusedPanel() : null;

    public bool PageForward()
    {
        if (Page >= PageCount - 1) return false;
        Page++;
        return true;
    }

    public bool PageBack()
    {
        if (Page <= 0) return false;
        Page--;
        return true;
    }

    /// <summary>Toggles one of the softer tags on the selected feature (no move to the next one: these ask for a second look).</summary>
    public bool ToggleTagFromPad(PeakSpotTagKind tag)
    {
        if (SelectedRow is null) return false;
        SelectedRow.ToggleTag(tag);
        AfterCuration();
        return SelectedRow.HasTag(tag);
    }

    /// <summary>True when the selected feature is the last of the list as shown.</summary>
    public bool AtLastFeature()
    {
        var rows = RowsInOrder();
        return rows.Count > 0 && SelectedRow is not null && ReferenceEquals(rows[^1], SelectedRow);
    }

    public bool AllShownReviewed => IonRows.Count > 0 && IonRows.All(r => r.Reviewed);

    /// <summary>True when re-integration can run: an editable result, a feature, and a window in the boxes.</summary>
    public bool CanReintegrate => _container is not null && SelectedRow?.Spot.Spot is not null && TryIntegrationWindow(out _, out _);

    /// <summary>The spectrum the ruler measures: the isotope envelope on the Isotopes tab, the product spectrum otherwise.</summary>
    public (IReadOnlyList<(double Mz, double Intensity)> Peaks, double ToleranceDa, string Label) RulerSpectrum()
    {
        if (EvidenceTab == IsotopeTab)
            return (IsotopePeaks.Select(p => (p.X, p.Y)).ToList(), Ms1Tolerance, "MS1 isotopes");
        var ms2Tol = _session?.Parameter?.CentroidMs2Tolerance is > 0 and < 1 ? _session.Parameter.CentroidMs2Tolerance : 0.025;
        return (Ms2Peaks.Select(p => (p.X, p.Y)).ToList(), ms2Tol, "MS/MS");
    }

    /// <summary>Whether the touchpad measures m/z (a spectrum is the evidence on show) rather than drawing an integration window.</summary>
    public bool TouchpadMeasures => EvidenceTab is Ms2Tab or IsotopeTab && MagnifiedPanel is null;

    /// <summary>The confidence index of the selected feature, for the light bar and the haptics; null with nothing selected.</summary>
    public ConfidenceResult? SelectedConfidence()
    {
        var row = SelectedRow;
        if (row is null) return null;
        var spot = row.Spot;
        var score = spot.MatchResult?.TotalScore ?? spot.Score;
        return ConfidenceIndex.Compute(new ConfidenceInput(
            row.Level, score, spot.MsmsAssigned, spot.SignalToNoiseAverage, spot.FillPercent, spot.IsotopeWeight, row.BlankPercent));
    }
}

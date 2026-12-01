using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using MilX.Desktop.Gamepad;

namespace MilX.Desktop.Controls;

/// <summary>
/// The spectrum the Δm/z ruler measures, drawn across the same m/z range the touchpad stands for,
/// so the fingers and the picture agree: the left edge of the touchpad is the left edge of this
/// strip. The two peaks under the fingers are marked and joined.
/// </summary>
public sealed class RulerStrip : Control
{
    public static readonly StyledProperty<IReadOnlyList<(double Mz, double Intensity)>?> PeaksProperty =
        AvaloniaProperty.Register<RulerStrip, IReadOnlyList<(double Mz, double Intensity)>?>(nameof(Peaks));
    public static readonly StyledProperty<int> MarkAProperty = AvaloniaProperty.Register<RulerStrip, int>(nameof(MarkA), -1);
    public static readonly StyledProperty<int> MarkBProperty = AvaloniaProperty.Register<RulerStrip, int>(nameof(MarkB), -1);

    static RulerStrip()
    {
        AffectsRender<RulerStrip>(PeaksProperty, MarkAProperty, MarkBProperty);
    }

    public IReadOnlyList<(double Mz, double Intensity)>? Peaks { get => GetValue(PeaksProperty); set => SetValue(PeaksProperty, value); }
    public int MarkA { get => GetValue(MarkAProperty); set => SetValue(MarkAProperty, value); }
    public int MarkB { get => GetValue(MarkBProperty); set => SetValue(MarkBProperty, value); }

    public override void Render(DrawingContext ctx)
    {
        var dark = Charts.ChartTheme.IsDark(this, Application.Current?.ActualThemeVariant);
        var ink = dark ? Color.FromRgb(200, 204, 214) : Color.FromRgb(60, 64, 76);
        var accent = Color.FromRgb(0, 120, 215);
        var w = Bounds.Width;
        var h = Bounds.Height;
        ctx.DrawRectangle(new SolidColorBrush(dark ? Color.FromRgb(32, 34, 41) : Color.FromRgb(246, 247, 250)), null, new Rect(0, 0, w, h), 6, 6);
        var peaks = Peaks;
        if (peaks is null || peaks.Count == 0 || w < 20 || h < 20) return;
        var (min, max) = MassDeltaRuler.Range(peaks);
        var top = peaks.Max(p => p.Intensity);
        if (top <= 0) return;
        double X(double mz) => (mz - min) / (max - min) * w;
        var baseLine = h - 18;
        var pen = new Pen(new SolidColorBrush(ink), 1.2);
        for (var i = 0; i < peaks.Count; i++)
        {
            var x = X(peaks[i].Mz);
            var y = baseLine - peaks[i].Intensity / top * (baseLine - 22);
            var marked = i == MarkA || i == MarkB;
            ctx.DrawLine(marked ? new Pen(new SolidColorBrush(accent), 3) : pen, new Point(x, baseLine), new Point(x, y));
            if (marked)
            {
                var t = new FormattedText(peaks[i].Mz.ToString("F4", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold), 11, new SolidColorBrush(accent));
                ctx.DrawText(t, new Point(Math.Clamp(x - t.Width / 2, 2, w - t.Width - 2), Math.Max(2, y - t.Height - 2)));
            }
        }
        ctx.DrawLine(pen, new Point(0, baseLine), new Point(w, baseLine));
        if (MarkA >= 0 && MarkB >= 0 && MarkA < peaks.Count && MarkB < peaks.Count && MarkA != MarkB)
        {
            var xa = X(peaks[MarkA].Mz);
            var xb = X(peaks[MarkB].Mz);
            var accentPen = new Pen(new SolidColorBrush(accent), 2);
            ctx.DrawLine(accentPen, new Point(xa, baseLine + 9), new Point(xb, baseLine + 9));
            ctx.DrawLine(accentPen, new Point(xa, baseLine + 4), new Point(xa, baseLine + 14));
            ctx.DrawLine(accentPen, new Point(xb, baseLine + 4), new Point(xb, baseLine + 14));
        }
    }
}

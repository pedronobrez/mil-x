namespace MilX.Desktop.Gamepad;

/// <summary>The evidence about one feature that the confidence index reads; plain numbers, so it is tested without a run.</summary>
/// <param name="Level">"confident", "suggested", "m/z only" or empty (unknown), as the ion table prints it.</param>
/// <param name="TotalScore">MS-DIAL's total score, 0…1 (NaN or 0 when there is no match).</param>
/// <param name="HasMsMs">A product spectrum was assigned.</param>
/// <param name="SignalToNoise">Mean signal-to-noise over the samples (MS-DIAL's).</param>
/// <param name="FillPercent">Fill percentage, 0…100.</param>
/// <param name="IsotopeWeight">0 for a monoisotopic ion, 1 for M+1 and so on, −1 when undecided.</param>
/// <param name="BlankPercent">Blank height over sample height, %, NaN without blanks.</param>
public sealed record ConfidenceInput(string Level, double TotalScore, bool HasMsMs, double SignalToNoise, double FillPercent, int IsotopeWeight, double BlankPercent);

/// <summary>One factor of the index, for the controller window to show beside the colour.</summary>
public sealed record ConfidenceFactor(string Name, double Value, string Note);

public sealed record ConfidenceResult(double Value, string Band, IReadOnlyList<ConfidenceFactor> Factors);

/// <summary>
/// A 0…1 triage index of how much a feature's annotation deserves to be believed, for the light
/// bar and the haptics. It is a heuristic for ordering attention, not a probability: no part of
/// it is calibrated against a set of known identities, and it must not be reported as one.
///
/// It multiplies two halves. The annotation half is how the name was reached (a full spectral match,
/// a low-score suggestion, a mass alone, nothing) scaled by the match score. The peak half is
/// whether there is a real chromatographic peak behind it: signal-to-noise on a log scale (S/N 3
/// counts as nothing, 100 as full marks) and how many samples carry it. Then two penalties for
/// the two most common traps of an untargeted table: an ion that is an isotope of another feature,
/// and a feature the blanks carry as well. The annotation weighs more (exponent 0.6 against 0.4)
/// because the light is about the name; a perfect peak with no name still shows red.
/// </summary>
public static class ConfidenceIndex
{
    public const double LowBand = 0.40;
    public const double HighBand = 0.70;

    public static ConfidenceResult Compute(ConfidenceInput x)
    {
        var levelBase = x.Level switch
        {
            "confident" => 1.0,
            "suggested" => 0.55,
            "m/z only" => 0.30,
            _ => 0.08,
        };
        var score = double.IsNaN(x.TotalScore) ? 0 : Math.Clamp(x.TotalScore, 0, 1);
        var msms = x.HasMsMs ? 1.0 : 0.7;
        var annotation = levelBase * (0.4 + 0.6 * score) * msms;

        var sn = x.SignalToNoise > 0 ? Math.Clamp((Math.Log10(x.SignalToNoise) - Math.Log10(3)) / (2 - Math.Log10(3)), 0, 1) : 0;
        var fill = Math.Clamp(x.FillPercent / 100.0, 0, 1);
        var peak = 0.15 + 0.85 * (0.6 * sn + 0.4 * fill);

        var isotope = x.IsotopeWeight > 0 ? 0.5 : 1.0;
        var blank = double.IsNaN(x.BlankPercent) ? 1.0
            : x.BlankPercent <= 10 ? 1.0
            : x.BlankPercent >= 50 ? 0.3
            : 1.0 - 0.7 * (x.BlankPercent - 10) / 40;

        var value = Math.Pow(annotation, 0.6) * Math.Pow(peak, 0.4) * isotope * blank;
        value = Math.Clamp(value, 0, 1);

        var factors = new List<ConfidenceFactor>
        {
            new("Annotation", annotation, x.Level.Length == 0 ? "unknown" : $"{x.Level}, score {score:0.00}{(x.HasMsMs ? "" : ", no MS/MS")}"),
            new("Peak", peak, $"S/N {(x.SignalToNoise > 0 ? x.SignalToNoise.ToString("0") : "—")}, fill {x.FillPercent:0} %"),
        };
        if (isotope < 1) factors.Add(new ConfidenceFactor("Isotope", isotope, $"M+{x.IsotopeWeight} of another ion"));
        if (blank < 1) factors.Add(new ConfidenceFactor("Blank", blank, $"blank at {x.BlankPercent:0} % of samples"));
        return new ConfidenceResult(value, Band(value), factors);
    }

    public static string Band(double v) => v >= HighBand ? "high" : v >= LowBand ? "medium" : "low";

    /// <summary>
    /// The light-bar colour: red at 0, amber at 0.5, green at 1, interpolated in a straight line in
    /// RGB between the three. Full brightness, because the bar is seen out of the corner of an eye.
    /// </summary>
    public static (byte R, byte G, byte B) Colour(double v)
    {
        v = double.IsNaN(v) ? 0 : Math.Clamp(v, 0, 1);
        (double r, double g, double b) red = (230, 40, 30), amber = (255, 170, 0), green = (30, 200, 60);
        var (a, z, t) = v < 0.5 ? (red, amber, v / 0.5) : (amber, green, (v - 0.5) / 0.5);
        byte L(double p, double q) => (byte)Math.Round(p + (q - p) * t);
        return (L(a.r, z.r), L(a.g, z.g), L(a.b, z.b));
    }

    /// <summary>How bright the scale is shown on a feature with no verdict yet, against a verdict's full colour.</summary>
    public const double UnreviewedBrightness = 0.45;

    /// <summary>
    /// The scale's colour for a feature the analyst has not judged: the same hue, dimmer. Its two ends
    /// are red and green as well, and at full brightness a low confidence could not be told from a
    /// misannotation, nor a high one from a confirmation.
    /// </summary>
    public static (byte R, byte G, byte B) Unreviewed(double v)
    {
        var (r, g, b) = Colour(v);
        byte D(byte c) => (byte)Math.Round(c * UnreviewedBrightness);
        return (D(r), D(g), D(b));
    }

    /// <summary>The analyst's verdict, which overrides the scale: pure green for confirmed, pure red for misannotation.</summary>
    public static (byte R, byte G, byte B) VerdictColour(bool confirmed) => confirmed ? ((byte)0, (byte)255, (byte)0) : ((byte)255, (byte)0, (byte)0);
}

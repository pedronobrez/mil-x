using System.Globalization;

namespace MilX.Desktop.Gamepad;

/// <summary>A mass difference the ruler knows how to name.</summary>
public sealed record KnownDelta(string Name, double Mass, int Charge = 1);

/// <summary>What the ruler reads with two fingers on two peaks.</summary>
public sealed record RulerReading(double MzA, double MzB, double IntensityA, double IntensityB, double Delta, KnownDelta? Match, double ErrorMilliDa, double ErrorPpm)
{
    public string Describe()
    {
        var d = Delta.ToString("F4", CultureInfo.InvariantCulture);
        var head = $"Δm/z {d}  ({MzA.ToString("F4", CultureInfo.InvariantCulture)} → {MzB.ToString("F4", CultureInfo.InvariantCulture)})";
        if (Match is null) return head + " · no known difference within tolerance";
        var err = $"{ErrorMilliDa.ToString("+0.0;-0.0", CultureInfo.InvariantCulture)} mDa, {ErrorPpm.ToString("+0.0;-0.0", CultureInfo.InvariantCulture)} ppm";
        return $"{head} · {Match.Name} ({err})";
    }
}

/// <summary>
/// Two fingers on the touchpad, two peaks of the spectrum, and the distance between them named.
///
/// Each finger's horizontal position is read as an m/z across the same range the controller window
/// draws the spectrum in, then snapped to a peak: the most intense one within a small catch radius,
/// because a finger is not a cursor and the peak worth measuring is the one that stands out. The
/// distance is then compared with a short table: the ¹³C isotope spacing at charge 1 to 4 (which is
/// how a charge state is read from an envelope), the common neutral losses of lipid and metabolite
/// MS/MS, and the differences between the usual adducts.
/// </summary>
public static class MassDeltaRuler
{
    /// <summary>¹³C − ¹²C.</summary>
    public const double IsotopeSpacing = 1.0033548;

    public static readonly IReadOnlyList<KnownDelta> Known = BuildKnown();

    private static IReadOnlyList<KnownDelta> BuildKnown()
    {
        var list = new List<KnownDelta>();
        for (var z = 1; z <= 4; z++) list.Add(new KnownDelta($"¹³C isotope, charge {z}+", IsotopeSpacing / z, z));
        list.AddRange(new[]
        {
            new KnownDelta("2 × ¹³C, charge 1+", 2 * IsotopeSpacing),
            new KnownDelta("loss of H₂O", 18.0105647),
            new KnownDelta("loss of NH₃ / [M+NH₄]⁺ vs [M+H]⁺", 17.0265491),
            new KnownDelta("loss of CO", 27.9949146),
            new KnownDelta("loss of CO₂", 43.9898292),
            new KnownDelta("loss of HCOOH / [M+HCOO]⁻ vs [M−H]⁻", 46.0054792),
            new KnownDelta("CH₂ (one carbon in a chain)", 14.0156501),
            new KnownDelta("C₂H₄", 28.0313001),
            new KnownDelta("H₂ (one double bond)", 2.0156501),
            new KnownDelta("[M+Na]⁺ vs [M+H]⁺", 21.9819443),
            new KnownDelta("[M+K]⁺ vs [M+H]⁺", 37.9558816),
            new KnownDelta("[M+K]⁺ vs [M+Na]⁺", 15.9739373),
            new KnownDelta("[M+Cl]⁻ vs [M−H]⁻", 35.9766777),
            new KnownDelta("phosphocholine loss (PC, SM)", 183.0660452),
            new KnownDelta("phosphoethanolamine loss (PE)", 141.0190942),
            new KnownDelta("serine loss (PS, negative)", 87.0320284),
            new KnownDelta("phosphoserine loss (PS, positive)", 185.0089238),
            new KnownDelta("inositol phosphate + NH₃ loss (PI)", 277.0562730),
            new KnownDelta("hexose loss", 162.0528235),
            new KnownDelta("deoxyhexose loss", 146.0579088),
            new KnownDelta("glycerol loss", 92.0473441),
        });
        return list;
    }

    /// <summary>The m/z range the spectrum is drawn over, with a margin, so the ends are reachable by a finger.</summary>
    public static (double Min, double Max) Range(IReadOnlyList<(double Mz, double Intensity)> peaks)
    {
        if (peaks.Count == 0) return (0, 1);
        var min = peaks.Min(p => p.Mz);
        var max = peaks.Max(p => p.Mz);
        var pad = Math.Max(0.5, (max - min) * 0.05);
        return (min - pad, max + pad);
    }

    /// <summary>
    /// The peak under a finger at <paramref name="x"/> (0…1 across the range): the most intense within
    /// 3 % of the range, otherwise the nearest. −1 when there are no peaks.
    /// </summary>
    public static int Snap(IReadOnlyList<(double Mz, double Intensity)> peaks, double x, (double Min, double Max) range)
    {
        if (peaks.Count == 0) return -1;
        var mz = range.Min + Math.Clamp(x, 0, 1) * (range.Max - range.Min);
        var radius = (range.Max - range.Min) * 0.03;
        int best = -1, nearest = 0;
        for (var i = 0; i < peaks.Count; i++)
        {
            if (Math.Abs(peaks[i].Mz - mz) < Math.Abs(peaks[nearest].Mz - mz)) nearest = i;
            if (Math.Abs(peaks[i].Mz - mz) <= radius && (best < 0 || peaks[i].Intensity > peaks[best].Intensity)) best = i;
        }
        return best >= 0 ? best : nearest;
    }

    /// <summary>The reading between two peaks, named when a known difference lies within <paramref name="toleranceDa"/>.</summary>
    public static RulerReading Measure((double Mz, double Intensity) a, (double Mz, double Intensity) b, double toleranceDa)
    {
        if (a.Mz > b.Mz) (a, b) = (b, a);
        var delta = b.Mz - a.Mz;
        KnownDelta? match = null;
        var error = double.PositiveInfinity;
        foreach (var k in Known)
        {
            var e = delta - k.Mass;
            if (Math.Abs(e) <= toleranceDa && Math.Abs(e) < Math.Abs(error))
            {
                match = k;
                error = e;
            }
        }
        if (match is null) return new RulerReading(a.Mz, b.Mz, a.Intensity, b.Intensity, delta, null, double.NaN, double.NaN);
        return new RulerReading(a.Mz, b.Mz, a.Intensity, b.Intensity, delta, match, error * 1000, error / b.Mz * 1e6);
    }
}

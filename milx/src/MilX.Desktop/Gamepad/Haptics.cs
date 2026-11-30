namespace MilX.Desktop.Gamepad;

/// <summary>One step of a vibration: both motors for a while, or a pause when both are zero.</summary>
public readonly record struct HapticStep(double Low, double High, int Milliseconds);

/// <summary>
/// The vocabulary of the vibration. Each pattern means one thing and is distinct by feel, not just
/// by strength: the light right motor gives short "ticks", the heavy left one gives "thumps".
///
/// The one that matters most is arriving on a feature. A well-supported annotation gives a single
/// barely-there tick, so a long run of good features is quiet; a medium one a firmer tap; a weak
/// one two thumps, which is the hand telling the eye to look before pressing Cross.
/// </summary>
public static class HapticPatterns
{
    public static IReadOnlyList<HapticStep> ArriveOnFeature(double confidence) => ConfidenceIndex.Band(confidence) switch
    {
        "high" => new[] { new HapticStep(0, 0.35, 25) },
        "medium" => new[] { new HapticStep(0.25, 0.55, 55) },
        _ => new[] { new HapticStep(0.85, 0.3, 70), new HapticStep(0, 0, 70), new HapticStep(0.85, 0.3, 70) },
    };

    public static readonly IReadOnlyList<HapticStep> Confirm = new[] { new HapticStep(0, 0.6, 30) };
    public static readonly IReadOnlyList<HapticStep> Reject = new[] { new HapticStep(0.5, 0, 40), new HapticStep(0, 0, 50), new HapticStep(0.5, 0, 40) };
    public static readonly IReadOnlyList<HapticStep> Tag = new[] { new HapticStep(0.2, 0.4, 35) };

    /// <summary>A border crossing a landmark (the run's own border, the apex) while the window is being drawn.</summary>
    public static readonly IReadOnlyList<HapticStep> Detent = new[] { new HapticStep(0, 0.45, 15) };

    /// <summary>The window was set, or a measurement kept.</summary>
    public static readonly IReadOnlyList<HapticStep> Commit = new[] { new HapticStep(0.3, 0.7, 45) };

    /// <summary>The ruler's two peaks are an explained distance apart (an isotope spacing, a known loss).</summary>
    public static readonly IReadOnlyList<HapticStep> RulerMatch = new[] { new HapticStep(0, 0.7, 30), new HapticStep(0, 0, 40), new HapticStep(0, 0.7, 30) };

    /// <summary>The action could not be done: nothing selected, no window, an exported result.</summary>
    public static readonly IReadOnlyList<HapticStep> Refused = new[] { new HapticStep(0.6, 0, 120) };

    /// <summary>The end of the list, or every feature in the filter reviewed.</summary>
    public static readonly IReadOnlyList<HapticStep> End = new[] { new HapticStep(0.5, 0.5, 280) };

    public static readonly IReadOnlyList<HapticStep> Saved = new[] { new HapticStep(0, 0.5, 40), new HapticStep(0, 0, 40), new HapticStep(0, 0.5, 40), new HapticStep(0, 0, 40), new HapticStep(0, 0.5, 40) };
}

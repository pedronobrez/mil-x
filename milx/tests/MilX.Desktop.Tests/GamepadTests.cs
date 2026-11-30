using MilX.Desktop.Gamepad;
using Xunit;

namespace MilX.Desktop.Tests;

/// <summary>
/// The controller's logic, driven with scripted states: no SDL, no device, no window. What the
/// buttons do, how the sticks repeat, what colour a feature gets, what the ruler names and where
/// two fingers put an integration window.
/// </summary>
public class GamepadTests
{
    private static GamepadState Press(params PadButton[] buttons)
    {
        uint bits = 0;
        foreach (var b in buttons) bits |= GamepadState.Bit(b);
        return GamepadState.Idle with { Buttons = bits };
    }

    // ------------------------------------------------------------------ mapping

    [Fact]
    public void A_press_fires_once_on_the_edge_not_while_held()
    {
        var m = new InputMapper();
        Assert.Equal(new[] { GamepadAction.ConfirmAndNext }, m.Update(Press(PadButton.Cross), 0.016).Actions);
        Assert.Empty(m.Update(Press(PadButton.Cross), 0.016).Actions);
        Assert.Empty(m.Update(GamepadState.Idle, 0.016).Actions);
        Assert.Equal(new[] { GamepadAction.ConfirmAndNext }, m.Update(Press(PadButton.Cross), 0.016).Actions);
    }

    [Fact]
    public void L1_is_a_shift_key_that_gives_the_softer_tags()
    {
        var m = new InputMapper();
        Assert.Empty(m.Update(Press(PadButton.L1), 0.016).Actions);
        Assert.Equal(new[] { GamepadAction.TagLowQuality }, m.Update(Press(PadButton.L1, PadButton.Cross), 0.016).Actions);
        Assert.Equal(new[] { GamepadAction.TagCoelution }, m.Update(Press(PadButton.L1, PadButton.Circle), 0.016).Actions);
    }

    [Fact]
    public void Every_one_of_the_five_MS_DIAL_tags_is_reachable()
    {
        var actions = ControllerMap.Buttons.Select(b => b.Action).ToHashSet();
        Assert.Contains(GamepadAction.ConfirmAndNext, actions);
        Assert.Contains(GamepadAction.RejectAndNext, actions);
        Assert.Contains(GamepadAction.TagLowQuality, actions);
        Assert.Contains(GamepadAction.TagCoelution, actions);
        Assert.Contains(GamepadAction.TagOverannotation, actions);
    }

    [Fact]
    public void No_button_and_layer_is_bound_twice()
    {
        var keys = ControllerMap.Buttons.Select(b => (b.Button, b.WithL1)).ToList();
        Assert.Equal(keys.Count, keys.Distinct().Count());
    }

    [Fact]
    public void Every_binding_is_labelled_in_both_languages()
    {
        foreach (var b in ControllerMap.Buttons)
        {
            Assert.False(string.IsNullOrWhiteSpace(b.En));
            Assert.False(string.IsNullOrWhiteSpace(b.Pt));
        }
    }

    [Fact]
    public void The_PS_button_does_nothing_because_macOS_owns_it()
    {
        var m = new InputMapper();
        Assert.Empty(m.Update(Press(PadButton.PS), 0.016).Actions);
    }

    [Fact]
    public void A_held_dpad_repeats_after_a_pause()
    {
        var m = new InputMapper();
        var count = m.Update(Press(PadButton.DpadRight), 0.016).Actions.Count;
        for (var i = 0; i < 20; i++) count += m.Update(Press(PadButton.DpadRight), 0.016).Actions.Count;   // 0.32 s: still the pause
        Assert.Equal(1, count);
        for (var i = 0; i < 30; i++) count += m.Update(Press(PadButton.DpadRight), 0.016).Actions.Count;   // +0.48 s
        Assert.InRange(count, 3, 6);
    }

    [Fact]
    public void Clearing_tags_with_a_held_chord_does_not_repeat()
    {
        var m = new InputMapper();
        var count = m.Update(Press(PadButton.L1, PadButton.DpadDown), 0.016).Actions.Count(a => a == GamepadAction.ClearTags);
        for (var i = 0; i < 100; i++) count += m.Update(Press(PadButton.L1, PadButton.DpadDown), 0.016).Actions.Count(a => a == GamepadAction.ClearTags);
        Assert.Equal(1, count);
    }

    [Fact]
    public void A_stick_inside_the_dead_zone_does_nothing()
    {
        Assert.Equal(0, InputMapper.Shape(0.1));
        Assert.Equal(0, InputMapper.Shape(-0.14));
        Assert.Equal(1, InputMapper.Shape(1), 6);
        Assert.True(InputMapper.Shape(0.2) > 0 && InputMapper.Shape(0.2) < 0.1);
    }

    [Fact]
    public void The_right_stick_browses_faster_the_further_it_is_pushed()
    {
        int Steps(double y)
        {
            var m = new InputMapper();
            var n = 0;
            for (var i = 0; i < 60; i++) n += m.Update(GamepadState.Idle with { RightY = y }, 1 / 60.0).Actions.Count(a => a == GamepadAction.NextFeature);
            return n;
        }
        Assert.True(Steps(1.0) > Steps(0.65));
        Assert.Equal(0, Steps(0.3));
    }

    [Fact]
    public void Triggers_zoom_in_and_out()
    {
        var m = new InputMapper();
        Assert.True(m.Update(GamepadState.Idle with { R2 = 0.8 }, 0.016).Zoom > 0);
        Assert.True(m.Update(GamepadState.Idle with { L2 = 0.8 }, 0.016).Zoom < 0);
        Assert.Equal(0, m.Update(GamepadState.Idle with { L2 = 0.03 }, 0.016).Zoom);
    }

    [Fact]
    public void Two_fingers_beginning_and_ending_are_reported()
    {
        var m = new InputMapper();
        var two = GamepadState.Idle with { Finger1 = new TouchFinger(true, 0.2, 0.5), Finger2 = new TouchFinger(true, 0.7, 0.5) };
        Assert.True(m.Update(two, 0.016).TwoFingersBegan);
        Assert.False(m.Update(two, 0.016).TwoFingersBegan);
        Assert.True(m.Update(GamepadState.Idle, 0.016).TwoFingersEnded);
    }

    [Fact]
    public void A_press_made_while_away_does_not_fire_on_return()
    {
        var m = new InputMapper();
        m.Reset(Press(PadButton.Cross));
        Assert.Empty(m.Update(Press(PadButton.Cross), 0.016).Actions);
    }

    // ------------------------------------------------------------------ confidence

    private static ConfidenceInput Good => new("confident", 0.92, true, 250, 100, 0, 2);

    [Fact]
    public void A_full_match_on_a_clean_peak_is_high()
    {
        var r = ConfidenceIndex.Compute(Good);
        Assert.Equal("high", r.Band);
        Assert.True(r.Value > 0.8);
    }

    [Fact]
    public void An_unknown_is_low_however_good_its_peak()
    {
        Assert.Equal("low", ConfidenceIndex.Compute(Good with { Level = "", TotalScore = 0 }).Band);
    }

    [Fact]
    public void Each_weakness_lowers_the_index()
    {
        var baseline = ConfidenceIndex.Compute(Good).Value;
        Assert.True(ConfidenceIndex.Compute(Good with { Level = "suggested" }).Value < baseline);
        Assert.True(ConfidenceIndex.Compute(Good with { HasMsMs = false }).Value < baseline);
        Assert.True(ConfidenceIndex.Compute(Good with { SignalToNoise = 5 }).Value < baseline);
        Assert.True(ConfidenceIndex.Compute(Good with { FillPercent = 30 }).Value < baseline);
        Assert.True(ConfidenceIndex.Compute(Good with { IsotopeWeight = 1 }).Value < baseline);
        Assert.True(ConfidenceIndex.Compute(Good with { BlankPercent = 60 }).Value < baseline);
    }

    [Fact]
    public void The_index_stays_between_zero_and_one_on_nonsense()
    {
        var r = ConfidenceIndex.Compute(new ConfidenceInput("confident", double.NaN, true, double.NaN, 500, -1, double.NaN));
        Assert.InRange(r.Value, 0, 1);
        var s = ConfidenceIndex.Compute(new ConfidenceInput("weird", -4, false, -1, -10, 3, 1e9));
        Assert.InRange(s.Value, 0, 1);
    }

    [Fact]
    public void The_colour_runs_red_amber_green()
    {
        Assert.Equal(((byte)230, (byte)40, (byte)30), ConfidenceIndex.Colour(0));
        Assert.Equal(((byte)255, (byte)170, (byte)0), ConfidenceIndex.Colour(0.5));
        Assert.Equal(((byte)30, (byte)200, (byte)60), ConfidenceIndex.Colour(1));
    }

    [Fact]
    public void A_weak_feature_is_felt_more_than_a_strong_one()
    {
        double Energy(IReadOnlyList<HapticStep> p) => p.Sum(s => (s.Low + s.High) * s.Milliseconds);
        Assert.True(Energy(HapticPatterns.ArriveOnFeature(0.1)) > Energy(HapticPatterns.ArriveOnFeature(0.55)));
        Assert.True(Energy(HapticPatterns.ArriveOnFeature(0.55)) > Energy(HapticPatterns.ArriveOnFeature(0.95)));
    }

    // ------------------------------------------------------------------ ruler

    [Theory]
    [InlineData(1, 627.8460, 628.8494)]
    [InlineData(2, 627.8460, 628.3477)]
    [InlineData(3, 627.8460, 628.1805)]
    public void The_ruler_reads_the_charge_from_an_isotope_envelope(int charge, double a, double b)
    {
        var r = MassDeltaRuler.Measure((a, 100), (b, 60), 0.005);
        Assert.NotNull(r.Match);
        Assert.Equal(charge, r.Match!.Charge);
        Assert.Contains("isotope", r.Match.Name);
    }

    [Fact]
    public void The_ruler_names_a_phosphocholine_loss()
    {
        var r = MassDeltaRuler.Measure((786.6007, 100), (603.5347, 40), 0.01);
        Assert.NotNull(r.Match);
        Assert.Contains("phosphocholine", r.Match!.Name);
        Assert.InRange(r.ErrorMilliDa, -1, 1);
    }

    [Fact]
    public void An_unexplained_distance_says_so()
    {
        var r = MassDeltaRuler.Measure((500.0, 1), (533.333, 1), 0.005);
        Assert.Null(r.Match);
        Assert.Contains("no known difference", r.Describe());
    }

    [Fact]
    public void A_finger_snaps_to_the_tall_peak_near_it_not_the_nearest_speck()
    {
        var peaks = new List<(double, double)> { (100, 5), (500, 1000), (502, 3), (900, 50) };
        var range = MassDeltaRuler.Range(peaks);
        var x = (502 - range.Min) / (range.Max - range.Min);   // right on the small peak
        Assert.Equal(1, MassDeltaRuler.Snap(peaks, x, range));
    }

    // ------------------------------------------------------------------ touch window

    [Fact]
    public void Two_fingers_place_the_window_across_the_visible_range_in_either_order()
    {
        var w = new TouchWindow();
        w.Update(0.75, 0.25, 10, 12);
        Assert.Equal(10.5, w.From, 6);
        Assert.Equal(11.5, w.To, 6);
        Assert.True(w.IsValid);
    }

    [Fact]
    public void Fingers_together_still_give_a_window()
    {
        var w = new TouchWindow();
        w.Update(0.5, 0.5, 10, 12);
        Assert.True(w.IsValid);
    }

    [Fact]
    public void An_edge_crossing_a_landmark_is_counted_once()
    {
        var w = new TouchWindow();
        var marks = new[] { 10.9 };
        Assert.Equal(0, w.Update(0.40, 0.80, 10, 12, marks));   // from 10.8
        Assert.Equal(1, w.Update(0.50, 0.80, 10, 12, marks));   // from 11.0: crossed 10.9
        Assert.Equal(0, w.Update(0.55, 0.80, 10, 12, marks));
    }

    // ------------------------------------------------------------------ vibration

    private sealed class FakePad : IGamepadDevice
    {
        public List<(double Low, double High, int Ms)> Calls { get; } = new();
        public GamepadCapabilities? Connected { get; set; } = new("DualSense Wireless Controller", true, true, true, true);
        public string? Unavailable => null;
        public GamepadState Poll() => GamepadState.Idle;
        public void Rumble(double low, double high, int milliseconds) => Calls.Add((low, high, milliseconds));
        public void SetLightBar(byte r, byte g, byte b) { }
        public void Dispose() { }
    }

    [Fact]
    public void A_pattern_plays_step_by_step_on_the_frame_clock()
    {
        var pad = new FakePad();
        var player = new HapticPlayer(pad) { Strength = 1 };
        player.Play(HapticPatterns.Reject);   // thump, pause, thump
        Assert.Equal(1, pad.Calls.Count);
        player.Tick(0.045);
        Assert.Equal(2, pad.Calls.Count);
        Assert.Equal(0, pad.Calls[1].Low);
        player.Tick(0.055);
        Assert.Equal(3, pad.Calls.Count);
        Assert.True(pad.Calls[2].Low > 0);
        player.Tick(0.1);
        Assert.False(player.IsPlaying);
    }

    [Fact]
    public void Switched_off_or_without_motors_it_stays_still()
    {
        var pad = new FakePad();
        var player = new HapticPlayer(pad) { Enabled = false };
        player.Play(HapticPatterns.End);
        Assert.Empty(pad.Calls);
        pad.Connected = pad.Connected! with { HasRumble = false };
        player.Enabled = true;
        player.Play(HapticPatterns.End);
        Assert.Empty(pad.Calls);
    }

    [Fact]
    public void Strength_scales_both_motors()
    {
        var pad = new FakePad();
        var player = new HapticPlayer(pad) { Strength = 0.5 };
        player.Play(new[] { new HapticStep(0.8, 0.6, 50) });
        Assert.Equal(0.4, pad.Calls[0].Low, 6);
        Assert.Equal(0.3, pad.Calls[0].High, 6);
    }
}

namespace MilX.Desktop.Gamepad;

/// <summary>What the mapper made of one frame of the controller.</summary>
public sealed class MappedFrame
{
    /// <summary>Discrete actions, in the order they happened.</summary>
    public List<GamepadAction> Actions { get; } = new();

    /// <summary>Retention-time pan, −1…1 per second of view width (left stick, shaped for precision near the centre).</summary>
    public double Pan { get; set; }

    /// <summary>Zoom, −1…1: positive zooms in (R2), negative out (L2).</summary>
    public double Zoom { get; set; }

    public TouchFinger Finger1 { get; set; }
    public TouchFinger Finger2 { get; set; }

    /// <summary>The fingers went from fewer than two to two this frame.</summary>
    public bool TwoFingersBegan { get; set; }

    /// <summary>The fingers went from two to fewer this frame without a click: the gesture was let go.</summary>
    public bool TwoFingersEnded { get; set; }

    public bool L1Held { get; set; }
}

/// <summary>
/// Turns raw controller states into review actions. Pure: no SDL and no UI, so it is tested with
/// scripted states. It handles the four things that make a controller pleasant rather than
/// twitchy: a dead zone on the sticks, presses counted on the edge rather than the level, L1 as a
/// shift key read at the moment of the press, and auto-repeat on held directions, faster the
/// further a stick is pushed.
/// </summary>
public sealed class InputMapper
{
    public const double DeadZone = 0.15;

    private GamepadState _last = GamepadState.Idle;
    private readonly Dictionary<string, double> _repeatTimers = new();

    /// <summary>First repeat after a held D-pad press, then the steady rate.</summary>
    public double DpadFirstRepeat { get; init; } = 0.40;
    public double DpadRepeat { get; init; } = 0.12;

    public MappedFrame Update(GamepadState state, double dt)
    {
        var frame = new MappedFrame { L1Held = state.IsDown(PadButton.L1) };

        foreach (var button in Enum.GetValues<PadButton>())
        {
            if (button == PadButton.L1 || button == PadButton.PS) continue;
            var now = state.IsDown(button);
            var before = _last.IsDown(button);
            if (now && !before)
            {
                var action = ControllerMap.Resolve(button, frame.L1Held);
                if (action != GamepadAction.None) frame.Actions.Add(action);
                if (IsDpad(button)) _repeatTimers["dpad" + (int)button] = DpadFirstRepeat;
            }
            else if (now && IsDpad(button) && !frame.L1Held)
            {
                var key = "dpad" + (int)button;
                var t = (_repeatTimers.TryGetValue(key, out var v) ? v : DpadFirstRepeat) - dt;
                if (t <= 0)
                {
                    var action = ControllerMap.Resolve(button, false);
                    if (Repeats(action)) frame.Actions.Add(action);
                    t += DpadRepeat;
                }
                _repeatTimers[key] = t;
            }
        }

        // the right stick browses: up and down step through features, left and right through samples
        StickSteps(frame, "ry", Shape(state.RightY), dt, GamepadAction.NextFeature, GamepadAction.PreviousFeature);
        StickSteps(frame, "rx", Shape(state.RightX), dt, GamepadAction.NextSample, GamepadAction.PreviousSample);
        // the left stick's vertical axis turns the pages of the peak panels
        StickSteps(frame, "ly", Shape(state.LeftY), dt, GamepadAction.NextPage, GamepadAction.PreviousPage);

        var lx = Shape(state.LeftX);
        frame.Pan = lx * Math.Abs(lx);
        frame.Zoom = Math.Clamp(Trigger(state.R2) - Trigger(state.L2), -1, 1);

        frame.Finger1 = state.Finger1;
        frame.Finger2 = state.Finger2;
        var nowTwo = state.FingerCount == 2;
        var wasTwo = _last.FingerCount == 2;
        frame.TwoFingersBegan = nowTwo && !wasTwo;
        frame.TwoFingersEnded = !nowTwo && wasTwo;

        _last = state;
        return frame;
    }

    /// <summary>Forgets held buttons, so a press that began while MIL-X was in the background does not fire on return.</summary>
    public void Reset(GamepadState current)
    {
        _last = current;
        _repeatTimers.Clear();
    }

    /// <summary>
    /// A stick held past half travel steps once at once, then repeats: every 0.35 s at half travel,
    /// every 0.06 s fully pushed. Down (positive) is "next".
    /// </summary>
    private void StickSteps(MappedFrame frame, string key, double value, double dt, GamepadAction positive, GamepadAction negative)
    {
        var magnitude = Math.Abs(value);
        if (magnitude < 0.5)
        {
            _repeatTimers.Remove(key);
            return;
        }
        var interval = 0.35 - (magnitude - 0.5) / 0.5 * 0.29;
        if (!_repeatTimers.TryGetValue(key, out var t))
        {
            frame.Actions.Add(value > 0 ? positive : negative);
            _repeatTimers[key] = interval;
            return;
        }
        t -= dt;
        if (t <= 0)
        {
            frame.Actions.Add(value > 0 ? positive : negative);
            t = interval;
        }
        _repeatTimers[key] = t;
    }

    /// <summary>Dead zone, then the remaining travel rescaled to 0…1, so the response starts at zero rather than jumping.</summary>
    public static double Shape(double v)
    {
        var a = Math.Abs(v);
        if (a < DeadZone) return 0;
        return Math.Sign(v) * Math.Min(1, (a - DeadZone) / (1 - DeadZone));
    }

    private static double Trigger(double v) => v < 0.05 ? 0 : (v - 0.05) / 0.95;

    private static bool IsDpad(PadButton b) => b is PadButton.DpadUp or PadButton.DpadDown or PadButton.DpadLeft or PadButton.DpadRight;

    private static bool Repeats(GamepadAction a) => a is GamepadAction.NextFeature or GamepadAction.PreviousFeature or GamepadAction.NextUnreviewed;
}

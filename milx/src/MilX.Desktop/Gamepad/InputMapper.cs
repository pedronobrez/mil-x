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

    /// <summary>Navigation mode: scroll velocity, −1…1 on each axis (right stick, and the triggers vertically).</summary>
    public double ScrollX { get; set; }
    public double ScrollY { get; set; }

    /// <summary>
    /// Review mode with L1 held: the speed of each edge of the integration window, −1…1 (left stick the
    /// left edge, right stick the right one), shaped so that a light push moves a hair.
    /// </summary>
    public double EdgeLeft { get; set; }
    public double EdgeRight { get; set; }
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
    private double _optionsHeld = -1;
    private bool _optionsLongFired;
    private bool _l1UsedAsShift;

    /// <summary>How far a trigger is pulled to count as a press in navigation mode.</summary>
    public const double TriggerPress = 0.5;

    private static readonly string[] StickKeys = { "lx", "ly", "rx", "ry" };

    /// <summary>How long Options is held to switch mode, in seconds.</summary>
    public const double LongPress = 0.6;

    /// <summary>Which table the buttons are read with.</summary>
    public PadMode Mode { get; set; } = PadMode.Review;

    /// <summary>First repeat after a held D-pad press, then the steady rate.</summary>
    public double DpadFirstRepeat { get; init; } = 0.40;
    public double DpadRepeat { get; init; } = 0.12;

    public MappedFrame Update(GamepadState state, double dt)
    {
        var frame = new MappedFrame { L1Held = state.IsDown(PadButton.L1) };

        var nav = Mode == PadMode.Navigate;
        foreach (var button in Enum.GetValues<PadButton>())
        {
            if (button == PadButton.L1 || button == PadButton.PS || button == PadButton.Options) continue;
            var now = state.IsDown(button);
            var before = _last.IsDown(button);
            if (now && !before)
            {
                if (frame.L1Held) _l1UsedAsShift = true;
                var action = ControllerMap.Resolve(button, frame.L1Held, Mode);
                if (action != GamepadAction.None) frame.Actions.Add(action);
                if (IsDpad(button)) _repeatTimers["dpad" + (int)button] = DpadFirstRepeat;
            }
            else if (now && IsDpad(button) && !frame.L1Held)
            {
                var key = "dpad" + (int)button;
                var t = (_repeatTimers.TryGetValue(key, out var v) ? v : DpadFirstRepeat) - dt;
                if (t <= 0)
                {
                    var action = ControllerMap.Resolve(button, false, Mode);
                    if (Repeats(action)) frame.Actions.Add(action);
                    t += DpadRepeat;
                }
                _repeatTimers[key] = t;
            }
        }

        // L1: a shift key in both modes; in navigation, a tap of it alone is "previous workspace"
        var l1Now = state.IsDown(PadButton.L1);
        var l1Before = _last.IsDown(PadButton.L1);
        if (l1Now && !l1Before) _l1UsedAsShift = false;
        if (!l1Now && l1Before && nav && !_l1UsedAsShift) frame.Actions.Add(GamepadAction.PreviousWorkspace);

        // Options: a tap opens the menu, a hold switches mode, L1 + Options is the chord of the table
        var optNow = state.IsDown(PadButton.Options);
        var optBefore = _last.IsDown(PadButton.Options);
        if (optNow && !optBefore)
        {
            if (frame.L1Held)
            {
                _l1UsedAsShift = true;
                var chord = ControllerMap.Resolve(PadButton.Options, true, Mode);
                if (chord != GamepadAction.None && chord != ControllerMap.Resolve(PadButton.Options, false, Mode)) frame.Actions.Add(chord);
                _optionsHeld = -1;
            }
            else
            {
                _optionsHeld = 0;
                _optionsLongFired = false;
            }
        }
        else if (optNow && _optionsHeld >= 0)
        {
            _optionsHeld += dt;
            if (!_optionsLongFired && _optionsHeld >= LongPress)
            {
                _optionsLongFired = true;
                frame.Actions.Add(GamepadAction.ToggleMode);
            }
        }
        else if (!optNow && optBefore)
        {
            if (_optionsHeld >= 0 && !_optionsLongFired) frame.Actions.Add(ControllerMap.Resolve(PadButton.Options, false, Mode));
            _optionsHeld = -1;
        }

        if (nav)
        {
            // left stick: hop focus; right stick and triggers: scroll
            StickSteps(frame, "ly", Shape(state.LeftY), dt, GamepadAction.FocusDown, GamepadAction.FocusUp);
            StickSteps(frame, "lx", Shape(state.LeftX), dt, GamepadAction.FocusRight, GamepadAction.FocusLeft);
            var rx = Shape(state.RightX);
            var ry = Shape(state.RightY);
            frame.ScrollX = rx * Math.Abs(rx);
            frame.ScrollY = ry * Math.Abs(ry);
            // the triggers hop between the areas of the screen: one hop per pull past half travel
            if (state.L2 >= TriggerPress && _last.L2 < TriggerPress) frame.Actions.Add(GamepadAction.PreviousZone);
            if (state.R2 >= TriggerPress && _last.R2 < TriggerPress) frame.Actions.Add(GamepadAction.NextZone);
            frame.Finger1 = state.Finger1;
            frame.Finger2 = state.Finger2;
            frame.TwoFingersBegan = state.FingerCount == 2 && _last.FingerCount != 2;
            frame.TwoFingersEnded = state.FingerCount != 2 && _last.FingerCount == 2;
            _last = state;
            return frame;
        }

        if (frame.L1Held)
        {
            // L1 and the sticks shape the integration window: one thumb on each edge. Cubed, so the
            // first third of the travel is for hundredths of a minute and the rim for crossing the view.
            var el = Shape(state.LeftX);
            var er = Shape(state.RightX);
            frame.EdgeLeft = el * el * el;
            frame.EdgeRight = er * er * er;
            if (el != 0 || er != 0) _l1UsedAsShift = true;
            foreach (var key in StickKeys) _repeatTimers.Remove(key);
            frame.Finger1 = state.Finger1;
            frame.Finger2 = state.Finger2;
            var two = state.FingerCount == 2;
            var was = _last.FingerCount == 2;
            frame.TwoFingersBegan = two && !was;
            frame.TwoFingersEnded = !two && was;
            _last = state;
            return frame;
        }

        // the left stick's vertical axis steps through the features, so the right thumb never has to
        // leave the verdict buttons during a pass
        StickSteps(frame, "ly", Shape(state.LeftY), dt, GamepadAction.NextFeature, GamepadAction.PreviousFeature);
        // the right stick: left and right through the samples, up and down through the pages of peak panels
        StickSteps(frame, "rx", Shape(state.RightX), dt, GamepadAction.NextSample, GamepadAction.PreviousSample);
        StickSteps(frame, "ry", Shape(state.RightY), dt, GamepadAction.NextPage, GamepadAction.PreviousPage);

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
        _optionsHeld = -1;
        _l1UsedAsShift = true;   // an L1 already held does not count as a tap when released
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

    private static bool Repeats(GamepadAction a) => a is GamepadAction.NextFeature or GamepadAction.PreviousFeature or GamepadAction.NextUnreviewed
        or GamepadAction.ArrowUp or GamepadAction.ArrowDown or GamepadAction.ArrowLeft or GamepadAction.ArrowRight;
}

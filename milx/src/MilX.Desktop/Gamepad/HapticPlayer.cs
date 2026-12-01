namespace MilX.Desktop.Gamepad;

/// <summary>
/// Plays vibration patterns one step at a time, driven by the controller's own frame clock rather
/// than by timers, so a pattern never outlives the frame loop and a new pattern cleanly replaces
/// the one still playing (the newest event is the one that matters).
/// </summary>
public sealed class HapticPlayer
{
    private readonly IGamepadDevice _device;
    private readonly Queue<HapticStep> _steps = new();
    private double _remaining;

    public HapticPlayer(IGamepadDevice device) { _device = device; }

    public bool Enabled { get; set; } = true;

    /// <summary>Overall strength, 0…1, applied to both motors.</summary>
    public double Strength { get; set; } = 1.0;

    public bool IsPlaying => _remaining > 0 || _steps.Count > 0;

    public void Play(IReadOnlyList<HapticStep> pattern)
    {
        if (!Enabled || _device.Connected?.HasRumble != true) return;
        _steps.Clear();
        foreach (var s in pattern) _steps.Enqueue(s);
        _remaining = 0;
        Advance();
    }

    public void Stop()
    {
        _steps.Clear();
        _remaining = 0;
        _device.Rumble(0, 0, 0);
    }

    /// <summary>Called every frame with the seconds since the last one.</summary>
    public void Tick(double dt)
    {
        if (_remaining <= 0 && _steps.Count == 0) return;
        _remaining -= dt * 1000;
        if (_remaining <= 0) Advance();
    }

    private void Advance()
    {
        while (_remaining <= 0)
        {
            if (_steps.Count == 0)
            {
                _remaining = 0;
                return;
            }
            var step = _steps.Dequeue();
            var s = Math.Clamp(Strength, 0, 1);
            // a little longer than the step, so the motors do not stop for a frame between steps
            if (step.Low <= 0 && step.High <= 0) _device.Rumble(0, 0, 0);
            else _device.Rumble(step.Low * s, step.High * s, step.Milliseconds + 20);
            _remaining += step.Milliseconds;
        }
    }
}

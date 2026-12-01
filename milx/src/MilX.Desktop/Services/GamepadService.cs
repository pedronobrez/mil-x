using System.Diagnostics;
using Avalonia.Threading;
using MilX.Desktop.Gamepad;

namespace MilX.Desktop.Services;

/// <summary>
/// The frame loop of the game controller: sixty times a second, on the interface thread, read the
/// controller, turn the reading into actions, advance the vibration. Nothing here knows what the
/// actions mean; <see cref="ViewModels.GamepadViewModel"/> does.
///
/// The controller is ignored while MIL-X is not the active application: a controller left on the
/// desk should not be reviewing features behind a browser. On return, whatever is held is taken as
/// the starting point, so a press made while away does not fire.
/// </summary>
public sealed class GamepadService : IDisposable
{
    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly InputMapper _mapper = new();
    private TimeSpan _last;
    private bool _wasActive;
    private GamepadCapabilities? _lastConnected;

    public GamepadService(IGamepadDevice device)
    {
        Device = device;
        Haptics = new HapticPlayer(device);
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Input, (_, _) => Tick());
    }

    public IGamepadDevice Device { get; }
    public HapticPlayer Haptics { get; }

    /// <summary>Asked every frame; false while another application is in front.</summary>
    public Func<bool> IsApplicationActive { get; set; } = () => true;

    /// <summary>The last raw reading, for the live picture of the controller.</summary>
    public GamepadState State { get; private set; } = GamepadState.Idle;

    public event Action<MappedFrame, double>? Frame;
    public event Action<GamepadCapabilities?>? ConnectionChanged;

    public bool IsRunning => _timer.IsEnabled;

    /// <summary>Which table the buttons are read with: review or navigation.</summary>
    public PadMode Mode
    {
        get => _mapper.Mode;
        set
        {
            if (_mapper.Mode == value) return;
            _mapper.Mode = value;
            _mapper.Reset(State);
        }
    }

    public void Start()
    {
        if (Device.Unavailable is not null || _timer.IsEnabled) return;
        _last = _clock.Elapsed;
        _timer.Start();
    }

    public void Stop()
    {
        _timer.Stop();
        Haptics.Stop();
    }

    private void Tick()
    {
        var now = _clock.Elapsed;
        var dt = Math.Clamp((now - _last).TotalSeconds, 0, 0.1);
        _last = now;

        GamepadState state;
        try
        {
            state = Device.Poll();
        }
        catch (Exception)
        {
            // a native failure must not take the application down with it
            Stop();
            return;
        }
        if (!Equals(Device.Connected, _lastConnected))
        {
            _lastConnected = Device.Connected;
            _mapper.Reset(state);
            ConnectionChanged?.Invoke(Device.Connected);
        }
        State = state;
        Haptics.Tick(dt);

        var active = IsApplicationActive();
        if (!active)
        {
            if (_wasActive) Haptics.Stop();
            _wasActive = false;
            return;
        }
        if (!_wasActive)
        {
            _mapper.Reset(state);
            _wasActive = true;
        }
        if (Device.Connected is null) return;
        Frame?.Invoke(_mapper.Update(state, dt), dt);
    }

    public void Dispose()
    {
        Stop();
        Device.Dispose();
    }
}

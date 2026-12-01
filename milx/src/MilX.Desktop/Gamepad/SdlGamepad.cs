using System.Runtime.InteropServices;

namespace MilX.Desktop.Gamepad;

/// <summary>
/// A controller read through SDL2. Polled, not evented: <see cref="Poll"/> is called from the UI
/// thread on a timer, which on macOS is the main thread SDL wants, and the event queue is switched
/// off so nothing piles up in it.
/// </summary>
public sealed unsafe class SdlGamepad : IGamepadDevice
{
    private IntPtr _pad;
    private bool _initialised;
    private int _scanCountdown;

    public SdlGamepad()
    {
        if (!Sdl2Native.EnsureLoaded())
        {
            Unavailable = Sdl2Native.LoadError;
            return;
        }
        // Bluetooth rumble and the light bar need SDL's "enhanced" DualSense reports; without this
        // hint a wireless controller answers the buttons but ignores the motors.
        Sdl2Native.SetHint("SDL_JOYSTICK_HIDAPI_PS5_RUMBLE", "1");
        Sdl2Native.SetHint("SDL_JOYSTICK_HIDAPI_PS4_RUMBLE", "1");
        // the player-number LEDs under the touchpad stay dark: the light bar is the signal
        Sdl2Native.SetHint("SDL_JOYSTICK_HIDAPI_PS5_PLAYER_LED", "0");
        // MIL-X has no SDL window, so SDL would treat it as a background application; the service
        // itself ignores the controller while MIL-X is not the active application
        Sdl2Native.SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS", "1");
        if (Sdl2Native.SDL_InitSubSystem(Sdl2Native.InitGameController | Sdl2Native.InitJoystick | Sdl2Native.InitEvents) != 0)
        {
            Unavailable = "SDL2 could not start its controller support: " + Sdl2Native.Error();
            return;
        }
        Sdl2Native.SDL_GameControllerEventState(Sdl2Native.Ignore);
        Sdl2Native.SDL_JoystickEventState(Sdl2Native.Ignore);
        _initialised = true;
        Version = Sdl2Native.Version();
    }

    public string? Unavailable { get; }
    public string Version { get; } = string.Empty;
    public string? LibraryPath => Sdl2Native.LoadedFrom;
    public GamepadCapabilities? Connected { get; private set; }

    public GamepadState Poll()
    {
        if (!_initialised) return GamepadState.Idle;
        Sdl2Native.SDL_GameControllerUpdate();
        if (_pad != IntPtr.Zero && Sdl2Native.SDL_GameControllerGetAttached(_pad) == 0)
        {
            Sdl2Native.SDL_GameControllerClose(_pad);
            _pad = IntPtr.Zero;
            Connected = null;
        }
        if (_pad == IntPtr.Zero)
        {
            // looking for a new controller costs a device enumeration; twice a second is plenty
            if (_scanCountdown-- > 0) return GamepadState.Idle;
            _scanCountdown = 30;
            TryOpen();
            if (_pad == IntPtr.Zero) return GamepadState.Idle;
        }
        return Read();
    }

    private void TryOpen()
    {
        var n = Sdl2Native.SDL_NumJoysticks();
        for (var i = 0; i < n; i++)
        {
            if (Sdl2Native.SDL_IsGameController(i) == 0) continue;
            var pad = Sdl2Native.SDL_GameControllerOpen(i);
            if (pad == IntPtr.Zero) continue;
            _pad = pad;
            var name = Marshal.PtrToStringUTF8(Sdl2Native.SDL_GameControllerName(pad)) ?? "Controller";
            var type = Sdl2Native.SDL_GameControllerGetType != null ? Sdl2Native.SDL_GameControllerGetType(pad) : -1;
            var touch = Sdl2Native.SDL_GameControllerGetNumTouchpads != null && Sdl2Native.SDL_GameControllerGetTouchpadFinger != null
                        && Sdl2Native.SDL_GameControllerGetNumTouchpads(pad) > 0;
            var rumble = Sdl2Native.SDL_GameControllerRumble != null
                         && (Sdl2Native.SDL_GameControllerHasRumble == null || Sdl2Native.SDL_GameControllerHasRumble(pad) != 0);
            var led = Sdl2Native.SDL_GameControllerSetLED != null
                      && (Sdl2Native.SDL_GameControllerHasLED == null || Sdl2Native.SDL_GameControllerHasLED(pad) != 0);
            var dualSense = type == Sdl2Native.ControllerTypePs5 || name.Contains("DualSense", StringComparison.OrdinalIgnoreCase);
            Connected = new GamepadCapabilities(name, dualSense, touch, rumble, led);
            return;
        }
    }

    private GamepadState Read()
    {
        uint buttons = 0;
        foreach (var b in AllButtons)
        {
            if (Sdl2Native.SDL_GameControllerGetButton(_pad, (int)b) != 0) buttons |= GamepadState.Bit(b);
        }
        double Axis(int a) => Math.Clamp(Sdl2Native.SDL_GameControllerGetAxis(_pad, a) / 32767.0, -1, 1);
        TouchFinger f1 = default, f2 = default;
        if (Connected?.HasTouchpad == true)
        {
            f1 = Finger(0);
            f2 = Finger(1);
        }
        return new GamepadState(buttons, Axis(0), Axis(1), Axis(2), Axis(3), Math.Max(0, Axis(4)), Math.Max(0, Axis(5)), f1, f2);
    }

    private TouchFinger Finger(int index)
    {
        byte state;
        float x, y, pressure;
        if (Sdl2Native.SDL_GameControllerGetTouchpadFinger(_pad, 0, index, &state, &x, &y, &pressure) != 0) return default;
        return new TouchFinger(state != 0, Math.Clamp(x, 0f, 1f), Math.Clamp(y, 0f, 1f));
    }

    private static readonly PadButton[] AllButtons = Enum.GetValues<PadButton>();

    public void Rumble(double low, double high, int milliseconds)
    {
        if (_pad == IntPtr.Zero || Connected?.HasRumble != true) return;
        static ushort U(double v) => (ushort)Math.Round(Math.Clamp(v, 0, 1) * 65535);
        Sdl2Native.SDL_GameControllerRumble(_pad, U(low), U(high), (uint)Math.Max(0, milliseconds));
    }

    public void SetLightBar(byte r, byte g, byte b)
    {
        if (_pad == IntPtr.Zero || Connected?.HasLed != true) return;
        Sdl2Native.SDL_GameControllerSetLED(_pad, r, g, b);
    }

    public void Dispose()
    {
        if (_pad != IntPtr.Zero)
        {
            Rumble(0, 0, 0);
            Sdl2Native.SDL_GameControllerClose(_pad);
            _pad = IntPtr.Zero;
        }
        if (_initialised)
        {
            Sdl2Native.SDL_QuitSubSystem(Sdl2Native.InitGameController | Sdl2Native.InitJoystick | Sdl2Native.InitEvents);
            _initialised = false;
        }
    }
}

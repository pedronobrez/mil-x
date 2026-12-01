namespace MilX.Desktop.Gamepad;

/// <summary>The controls of a DualSense, under PlayStation names. The values are SDL's button numbers.</summary>
public enum PadButton
{
    Cross = 0,
    Circle = 1,
    Square = 2,
    Triangle = 3,
    Create = 4,
    PS = 5,
    Options = 6,
    L3 = 7,
    R3 = 8,
    L1 = 9,
    R1 = 10,
    DpadUp = 11,
    DpadDown = 12,
    DpadLeft = 13,
    DpadRight = 14,
    /// <summary>The microphone mute button (SDL's MISC1 on a PS5 controller).</summary>
    Mute = 15,
    /// <summary>A click of the touchpad.</summary>
    TouchpadClick = 20,
}

/// <summary>One finger on the touchpad: position from 0 to 1 (left to right, top to bottom).</summary>
public readonly record struct TouchFinger(bool Down, double X, double Y);

/// <summary>Everything the controller says at one instant. Sticks −1…1 (down and right positive), triggers 0…1.</summary>
public readonly record struct GamepadState(
    uint Buttons,
    double LeftX, double LeftY,
    double RightX, double RightY,
    double L2, double R2,
    TouchFinger Finger1, TouchFinger Finger2)
{
    public static readonly GamepadState Idle = new(0, 0, 0, 0, 0, 0, 0, default, default);

    public bool IsDown(PadButton b) => (Buttons & Bit(b)) != 0;

    public static uint Bit(PadButton b) => 1u << (int)b;

    public int FingerCount => (Finger1.Down ? 1 : 0) + (Finger2.Down ? 1 : 0);
}

/// <summary>What a connected controller can do; the window shows it, so a missing feature is visible rather than silent.</summary>
public sealed record GamepadCapabilities(string Name, bool IsDualSense, bool HasTouchpad, bool HasRumble, bool HasLed);

/// <summary>A controller, real or scripted. The tests drive the same mapper through a fake one.</summary>
public interface IGamepadDevice : IDisposable
{
    /// <summary>Null when nothing is connected.</summary>
    GamepadCapabilities? Connected { get; }

    /// <summary>Why the controller cannot be used at all (no SDL2), or null.</summary>
    string? Unavailable { get; }

    /// <summary>Reads the controller; opens one that has just been plugged in, forgets one that has gone.</summary>
    GamepadState Poll();

    /// <summary>Drives the two motors (0…1) for a duration. The low one is the heavy left motor, the high one the light right motor.</summary>
    void Rumble(double low, double high, int milliseconds);

    void SetLightBar(byte r, byte g, byte b);
}

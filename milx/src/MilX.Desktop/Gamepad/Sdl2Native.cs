using System.Runtime.InteropServices;

namespace MilX.Desktop.Gamepad;

/// <summary>
/// The handful of SDL2 calls the controller needs, bound by hand.
///
/// SDL2 is what reads a DualSense properly on every desktop: buttons, sticks, both triggers as
/// analogue values, the touchpad with two fingers, the two rumble motors and the light bar. It is
/// loaded at run time rather than linked, for two reasons. The application must start and work
/// exactly as before on a machine without it, so a missing library is a message in the controller
/// window, not a crash. And the calls are taken as function pointers, one by one, so a library
/// too old to have one of them (the rumble query arrived in 2.0.18) loses that one feature and
/// nothing else.
///
/// Where it is looked for, in order: MILX_SDL2_PATH; next to the application (the bundle carries a
/// copy when make-app-bundle.sh found one); Homebrew on Apple Silicon and on Intel; the system.
/// </summary>
internal static unsafe class Sdl2Native
{
    public const uint InitJoystick = 0x00000200;
    public const uint InitGameController = 0x00002000;
    public const uint InitEvents = 0x00004000;
    public const int Ignore = 0;

    /// <summary>SDL_CONTROLLER_TYPE_PS5.</summary>
    public const int ControllerTypePs5 = 7;
    /// <summary>SDL_CONTROLLER_TYPE_PS4.</summary>
    public const int ControllerTypePs4 = 6;

    private static IntPtr _lib;
    private static bool _tried;

    public static string? LoadedFrom { get; private set; }
    public static string? LoadError { get; private set; }

    // ------------------------------------------------------------------ entry points
    public static delegate* unmanaged[Cdecl]<uint, int> SDL_InitSubSystem;
    public static delegate* unmanaged[Cdecl]<uint, void> SDL_QuitSubSystem;
    public static delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int> SDL_SetHint;
    public static delegate* unmanaged[Cdecl]<IntPtr> SDL_GetError;
    public static delegate* unmanaged[Cdecl]<byte*, void> SDL_GetVersion;
    public static delegate* unmanaged[Cdecl]<int> SDL_NumJoysticks;
    public static delegate* unmanaged[Cdecl]<int, int> SDL_IsGameController;
    public static delegate* unmanaged[Cdecl]<int, IntPtr> SDL_GameControllerOpen;
    public static delegate* unmanaged[Cdecl]<IntPtr, void> SDL_GameControllerClose;
    public static delegate* unmanaged[Cdecl]<IntPtr, int> SDL_GameControllerGetAttached;
    public static delegate* unmanaged[Cdecl]<IntPtr, IntPtr> SDL_GameControllerName;
    public static delegate* unmanaged[Cdecl]<void> SDL_GameControllerUpdate;
    public static delegate* unmanaged[Cdecl]<int, int> SDL_GameControllerEventState;
    public static delegate* unmanaged[Cdecl]<int, int> SDL_JoystickEventState;
    public static delegate* unmanaged[Cdecl]<IntPtr, int, byte> SDL_GameControllerGetButton;
    public static delegate* unmanaged[Cdecl]<IntPtr, int, short> SDL_GameControllerGetAxis;

    // optional: absent in older libraries, and then the feature is simply off
    public static delegate* unmanaged[Cdecl]<IntPtr, int> SDL_GameControllerGetType;
    public static delegate* unmanaged[Cdecl]<IntPtr, int> SDL_GameControllerGetNumTouchpads;
    public static delegate* unmanaged[Cdecl]<IntPtr, int, int> SDL_GameControllerGetNumTouchpadFingers;
    public static delegate* unmanaged[Cdecl]<IntPtr, int, int, byte*, float*, float*, float*, int> SDL_GameControllerGetTouchpadFinger;
    public static delegate* unmanaged[Cdecl]<IntPtr, ushort, ushort, uint, int> SDL_GameControllerRumble;
    public static delegate* unmanaged[Cdecl]<IntPtr, int> SDL_GameControllerHasRumble;
    public static delegate* unmanaged[Cdecl]<IntPtr, int> SDL_GameControllerHasLED;
    public static delegate* unmanaged[Cdecl]<IntPtr, byte, byte, byte, int> SDL_GameControllerSetLED;

    /// <summary>Loads the library once; false (with <see cref="LoadError"/>) when it is not there or too old.</summary>
    public static bool EnsureLoaded()
    {
        if (_tried) return _lib != IntPtr.Zero;
        _tried = true;
        foreach (var candidate in Candidates())
        {
            if (NativeLibrary.TryLoad(candidate, out var handle))
            {
                _lib = handle;
                LoadedFrom = candidate;
                break;
            }
        }
        if (_lib == IntPtr.Zero)
        {
            LoadError = OperatingSystem.IsMacOS()
                ? "SDL2 was not found. Install it with `brew install sdl2`, or set MILX_SDL2_PATH to libSDL2-2.0.0.dylib."
                : "SDL2 was not found. Install the SDL2 runtime (libsdl2-2.0-0, or SDL2.dll beside the application), or set MILX_SDL2_PATH.";
            return false;
        }
        try
        {
            SDL_InitSubSystem = (delegate* unmanaged[Cdecl]<uint, int>)Required("SDL_InitSubSystem");
            SDL_QuitSubSystem = (delegate* unmanaged[Cdecl]<uint, void>)Required("SDL_QuitSubSystem");
            SDL_SetHint = (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int>)Required("SDL_SetHint");
            SDL_GetError = (delegate* unmanaged[Cdecl]<IntPtr>)Required("SDL_GetError");
            SDL_GetVersion = (delegate* unmanaged[Cdecl]<byte*, void>)Required("SDL_GetVersion");
            SDL_NumJoysticks = (delegate* unmanaged[Cdecl]<int>)Required("SDL_NumJoysticks");
            SDL_IsGameController = (delegate* unmanaged[Cdecl]<int, int>)Required("SDL_IsGameController");
            SDL_GameControllerOpen = (delegate* unmanaged[Cdecl]<int, IntPtr>)Required("SDL_GameControllerOpen");
            SDL_GameControllerClose = (delegate* unmanaged[Cdecl]<IntPtr, void>)Required("SDL_GameControllerClose");
            SDL_GameControllerGetAttached = (delegate* unmanaged[Cdecl]<IntPtr, int>)Required("SDL_GameControllerGetAttached");
            SDL_GameControllerName = (delegate* unmanaged[Cdecl]<IntPtr, IntPtr>)Required("SDL_GameControllerName");
            SDL_GameControllerUpdate = (delegate* unmanaged[Cdecl]<void>)Required("SDL_GameControllerUpdate");
            SDL_GameControllerEventState = (delegate* unmanaged[Cdecl]<int, int>)Required("SDL_GameControllerEventState");
            SDL_JoystickEventState = (delegate* unmanaged[Cdecl]<int, int>)Required("SDL_JoystickEventState");
            SDL_GameControllerGetButton = (delegate* unmanaged[Cdecl]<IntPtr, int, byte>)Required("SDL_GameControllerGetButton");
            SDL_GameControllerGetAxis = (delegate* unmanaged[Cdecl]<IntPtr, int, short>)Required("SDL_GameControllerGetAxis");
        }
        catch (EntryPointNotFoundException ex)
        {
            LoadError = $"The SDL2 library at {LoadedFrom} is too old: {ex.Message}. SDL 2.0.18 or later is needed.";
            NativeLibrary.Free(_lib);
            _lib = IntPtr.Zero;
            return false;
        }
        SDL_GameControllerGetType = (delegate* unmanaged[Cdecl]<IntPtr, int>)Optional("SDL_GameControllerGetType");
        SDL_GameControllerGetNumTouchpads = (delegate* unmanaged[Cdecl]<IntPtr, int>)Optional("SDL_GameControllerGetNumTouchpads");
        SDL_GameControllerGetNumTouchpadFingers = (delegate* unmanaged[Cdecl]<IntPtr, int, int>)Optional("SDL_GameControllerGetNumTouchpadFingers");
        SDL_GameControllerGetTouchpadFinger = (delegate* unmanaged[Cdecl]<IntPtr, int, int, byte*, float*, float*, float*, int>)Optional("SDL_GameControllerGetTouchpadFinger");
        SDL_GameControllerRumble = (delegate* unmanaged[Cdecl]<IntPtr, ushort, ushort, uint, int>)Optional("SDL_GameControllerRumble");
        SDL_GameControllerHasRumble = (delegate* unmanaged[Cdecl]<IntPtr, int>)Optional("SDL_GameControllerHasRumble");
        SDL_GameControllerHasLED = (delegate* unmanaged[Cdecl]<IntPtr, int>)Optional("SDL_GameControllerHasLED");
        SDL_GameControllerSetLED = (delegate* unmanaged[Cdecl]<IntPtr, byte, byte, byte, int>)Optional("SDL_GameControllerSetLED");
        return true;
    }

    private static IntPtr Required(string name) => NativeLibrary.GetExport(_lib, name);

    private static IntPtr Optional(string name) => NativeLibrary.TryGetExport(_lib, name, out var p) ? p : IntPtr.Zero;

    private static IEnumerable<string> Candidates()
    {
        var env = Environment.GetEnvironmentVariable("MILX_SDL2_PATH");
        if (!string.IsNullOrWhiteSpace(env)) yield return env;
        var here = AppContext.BaseDirectory;
        if (OperatingSystem.IsMacOS())
        {
            yield return Path.Combine(here, "libSDL2-2.0.0.dylib");
            yield return Path.Combine(here, "..", "Frameworks", "libSDL2-2.0.0.dylib");
            yield return "/opt/homebrew/lib/libSDL2-2.0.0.dylib";
            yield return "/usr/local/lib/libSDL2-2.0.0.dylib";
            yield return "/opt/local/lib/libSDL2-2.0.0.dylib";
            yield return "libSDL2-2.0.0.dylib";
        }
        else if (OperatingSystem.IsWindows())
        {
            yield return Path.Combine(here, "SDL2.dll");
            yield return "SDL2.dll";
        }
        else
        {
            yield return Path.Combine(here, "libSDL2-2.0.so.0");
            yield return "libSDL2-2.0.so.0";
            yield return "libSDL2.so";
        }
    }

    public static void SetHint(string name, string value)
    {
        var n = Marshal.StringToCoTaskMemUTF8(name);
        var v = Marshal.StringToCoTaskMemUTF8(value);
        try { SDL_SetHint(n, v); }
        finally
        {
            Marshal.FreeCoTaskMem(n);
            Marshal.FreeCoTaskMem(v);
        }
    }

    public static string Error() => Marshal.PtrToStringUTF8(SDL_GetError()) ?? string.Empty;

    public static string Version()
    {
        var v = stackalloc byte[3];
        SDL_GetVersion(v);
        return $"{v[0]}.{v[1]}.{v[2]}";
    }
}

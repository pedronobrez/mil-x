namespace MilX.Desktop.Gamepad;

/// <summary>What a navigation action did, so the controller can answer under the thumb.</summary>
public enum NavOutcome { Nothing, Moved, Activated, Opened }

/// <summary>What has focus, as far as the hints under the window need to know.</summary>
public enum FocusKind { None, Button, Toggle, Text, Choice, List, ReviewTable, Tab, Slider, Chart, Tree, Cell, Number, Adjusting, Other }

/// <summary>Where the controller is on the screen: the kind of control that has focus and the area it is in.</summary>
public sealed record NavContext(FocusKind Kind, string? Zone, bool InDialog)
{
    public static readonly NavContext Empty = new(FocusKind.None, null, false);
}

/// <summary>
/// The interface side of navigation mode: moving focus, pressing what has focus, scrolling, and the
/// touchpad's cursor. Implemented by the window layer (Views/GamepadNavigator.cs), which is the only
/// place that can see controls; the view model only says what was asked.
/// </summary>
public interface IUiNavigator
{
    NavOutcome Do(GamepadAction action);

    /// <summary>Continuous scroll, −1…1 on each axis.</summary>
    void Scroll(double x, double y, double dt);

    /// <summary>The touchpad as a trackpad: the raw state, because a drag needs press and release, not edges.</summary>
    void Pointer(GamepadState state, double dt);

    /// <summary>Shows or hides the focus highlight and the cursor as navigation mode starts and ends.</summary>
    void SetActive(bool active);

    /// <summary>What has focus now; read every frame of navigation mode, so it must be cheap.</summary>
    NavContext Context() => NavContext.Empty;
}

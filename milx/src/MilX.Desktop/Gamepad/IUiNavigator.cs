namespace MilX.Desktop.Gamepad;

/// <summary>What a navigation action did, so the controller can answer under the thumb.</summary>
public enum NavOutcome { Nothing, Moved, Activated, Opened }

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
}

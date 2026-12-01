namespace MilX.Desktop.Gamepad;

/// <summary>One entry of the strip under the window that says what the buttons do right now: the button, and its effect here.</summary>
public sealed record PadHint(string Glyph, string Text);

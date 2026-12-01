using Avalonia;
using Avalonia.Controls;

namespace MilX.Desktop.Views;

/// <summary>
/// Marks a part of a view as an area the controller knows by name: <c>views:Pad.Zone="Ion table|Tabela de íons"</c>
/// (English, then Portuguese). The triggers hop from area to area, the D-pad stays inside one until
/// there is nothing further that way, and the menu lists the screen's buttons under these names.
///
/// A view that marks nothing still has areas: every <c>Border.panel</c> and <c>Border.band</c> is
/// one, named by its eyebrow label when it has one (see <see cref="GamepadNavigator"/>).
/// </summary>
public static class Pad
{
    public static readonly AttachedProperty<string?> ZoneProperty =
        AvaloniaProperty.RegisterAttached<Control, string?>("Zone", typeof(Pad));

    public static string? GetZone(Control control) => control.GetValue(ZoneProperty);
    public static void SetZone(Control control, string? value) => control.SetValue(ZoneProperty, value);

    /// <summary>The name in the language asked for; a single name serves both.</summary>
    public static string Name(string zone, string language)
    {
        var at = zone.IndexOf('|');
        if (at < 0) return zone;
        return language == "pt" ? zone[(at + 1)..] : zone[..at];
    }
}

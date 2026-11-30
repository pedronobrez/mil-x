using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using MilX.Desktop.Gamepad;

namespace MilX.Desktop.Controls;

/// <summary>
/// The controller drawn flat, the way a game's "controls" screen shows it, with every button
/// labelled with what it does in the review. It is live: a pressed button lights up, the sticks
/// move, the fingers on the touchpad show as dots, the light bar takes the colour of the selected
/// feature's confidence, and holding L1 brings the second layer's labels forward.
///
/// The labels come from <see cref="ControllerMap"/>, the same table the input mapper reads, so the
/// picture cannot describe a layout the controller does not have.
/// </summary>
public sealed class DualSenseDiagram : Control
{
    public static readonly StyledProperty<GamepadState> StateProperty =
        AvaloniaProperty.Register<DualSenseDiagram, GamepadState>(nameof(State), GamepadState.Idle);
    public static readonly StyledProperty<Color> LightColorProperty =
        AvaloniaProperty.Register<DualSenseDiagram, Color>(nameof(LightColor), Color.FromRgb(70, 70, 80));
    public static readonly StyledProperty<string> LabelLanguageProperty =
        AvaloniaProperty.Register<DualSenseDiagram, string>(nameof(LabelLanguage), "en");
    public static readonly StyledProperty<string> TouchModeProperty =
        AvaloniaProperty.Register<DualSenseDiagram, string>(nameof(TouchMode), string.Empty);
    public static readonly StyledProperty<bool> ConnectedProperty =
        AvaloniaProperty.Register<DualSenseDiagram, bool>(nameof(Connected));
    public static readonly StyledProperty<PadMode> ModeProperty =
        AvaloniaProperty.Register<DualSenseDiagram, PadMode>(nameof(Mode), PadMode.Review);

    static DualSenseDiagram()
    {
        AffectsRender<DualSenseDiagram>(StateProperty, LightColorProperty, LabelLanguageProperty, TouchModeProperty, ConnectedProperty, ModeProperty);
    }

    public GamepadState State { get => GetValue(StateProperty); set => SetValue(StateProperty, value); }
    public Color LightColor { get => GetValue(LightColorProperty); set => SetValue(LightColorProperty, value); }
    /// <summary>"pt" or "en".</summary>
    public string LabelLanguage { get => GetValue(LabelLanguageProperty); set => SetValue(LabelLanguageProperty, value); }
    public string TouchMode { get => GetValue(TouchModeProperty); set => SetValue(TouchModeProperty, value); }
    public bool Connected { get => GetValue(ConnectedProperty); set => SetValue(ConnectedProperty, value); }
    /// <summary>Which layout the labels describe.</summary>
    public PadMode Mode { get => GetValue(ModeProperty); set => SetValue(ModeProperty, value); }

    // the drawing is laid out on a fixed 1400 × 780 board and scaled to fit
    private const double BoardWidth = 1400;
    private const double BoardHeight = 780;
    private const double Ox = 200;   // where the controller's own coordinates start on the board
    private const double Oy = 130;

    private static Point P(double x, double y) => new(Ox + x, Oy + y);

    // positions of the controls, in the controller's coordinates (body about 180…860 wide)
    private static readonly Point FaceCentre = P(700, 245);
    private static readonly Point DpadCentre = P(300, 245);
    private static readonly Point LeftStick = P(395, 330);
    private static readonly Point RightStick = P(605, 330);
    private static readonly Rect Touchpad = new(P(398, 150), new Size(204, 104));
    private static readonly Point CreatePos = P(362, 172);
    private static readonly Point OptionsPos = P(638, 172);
    private static readonly Point PsPos = P(500, 300);
    private static readonly Point MutePos = P(500, 335);
    private static readonly Rect L1Rect = new(P(230, 108), new Size(110, 18));
    private static readonly Rect R1Rect = new(P(660, 108), new Size(110, 18));
    private static readonly Rect L2Rect = new(P(245, 70), new Size(85, 32));
    private static readonly Rect R2Rect = new(P(670, 70), new Size(85, 32));
    private const double FaceRadius = 18;
    private const double FaceSpread = 42;

    private bool Dark => Charts.ChartTheme.IsDark(this, Application.Current?.ActualThemeVariant);
    private bool Pt => LabelLanguage == "pt";

    public override void Render(DrawingContext context)
    {
        if (Bounds.Width < 50 || Bounds.Height < 50) return;
        var scale = Math.Min(Bounds.Width / BoardWidth, Bounds.Height / BoardHeight);
        var offset = new Point((Bounds.Width - BoardWidth * scale) / 2, (Bounds.Height - BoardHeight * scale) / 2);
        using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(offset.X, offset.Y)))
        {
            DrawBody(context);
            // the leader lines go under the buttons, so the buttons stay legible where the lines end
            DrawCallouts(context);
            DrawControls(context);
        }
    }

    // ------------------------------------------------------------------ palette

    private Color Ink => Dark ? Color.FromRgb(225, 228, 235) : Color.FromRgb(35, 38, 48);
    private Color Muted => Dark ? Color.FromRgb(140, 146, 160) : Color.FromRgb(120, 124, 136);
    private Color BodyFill => Dark ? Color.FromRgb(46, 49, 58) : Color.FromRgb(238, 239, 243);
    private Color BodyEdge => Dark ? Color.FromRgb(98, 104, 118) : Color.FromRgb(150, 154, 166);
    private Color KeyFill => Dark ? Color.FromRgb(28, 30, 36) : Color.FromRgb(52, 55, 66);
    private Color Accent => Color.FromRgb(0, 120, 215);

    private static IBrush B(Color c) => new SolidColorBrush(c);
    private static IBrush B(Color c, byte alpha) => new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));

    private bool Down(PadButton b) => State.IsDown(b);

    // ------------------------------------------------------------------ body

    private void DrawBody(DrawingContext ctx)
    {
        var body = new StreamGeometry();
        using (var g = body.Open())
        {
            g.BeginFigure(P(260, 140), true);
            g.CubicBezierTo(P(380, 125), P(620, 125), P(740, 140));
            g.CubicBezierTo(P(800, 148), P(820, 190), P(830, 250));
            g.CubicBezierTo(P(845, 340), P(860, 430), P(820, 480));
            g.CubicBezierTo(P(790, 515), P(720, 505), P(700, 470));
            g.CubicBezierTo(P(670, 420), P(640, 385), P(600, 378));
            g.CubicBezierTo(P(560, 368), P(440, 368), P(400, 378));
            g.CubicBezierTo(P(360, 385), P(330, 420), P(300, 470));
            g.CubicBezierTo(P(280, 505), P(210, 515), P(180, 480));
            g.CubicBezierTo(P(140, 430), P(155, 340), P(170, 250));
            g.CubicBezierTo(P(180, 190), P(200, 148), P(260, 140));
            g.EndFigure(true);
        }
        // triggers and bumpers sit behind the body's top edge
        DrawTrigger(ctx, L2Rect, State.L2);
        DrawTrigger(ctx, R2Rect, State.R2);
        ctx.DrawRectangle(B(Down(PadButton.L1) ? Accent : KeyFill), new Pen(B(BodyEdge), 1.5), L1Rect, 8, 8);
        ctx.DrawRectangle(B(Down(PadButton.R1) ? Accent : KeyFill), new Pen(B(BodyEdge), 1.5), R1Rect, 8, 8);
        Label(ctx, "L1", L1Rect.Center, 11, Colors.White, true);
        Label(ctx, "R1", R1Rect.Center, 11, Colors.White, true);

        ctx.DrawGeometry(B(BodyFill), new Pen(B(BodyEdge), 2.5), body);

        // the light bar: two strips either side of the touchpad, with a soft glow
        var light = Connected ? LightColor : Color.FromRgb(90, 90, 100);
        foreach (var x in new[] { Touchpad.Left - 12, Touchpad.Right + 6 })
        {
            ctx.DrawRectangle(B(light, 60), null, new Rect(x - 6, Touchpad.Top - 2, 18, Touchpad.Height + 4), 9, 9);
            ctx.DrawRectangle(B(light), null, new Rect(x, Touchpad.Top + 6, 6, Touchpad.Height - 12), 3, 3);
        }
    }

    private void DrawTrigger(DrawingContext ctx, Rect r, double value)
    {
        ctx.DrawRectangle(B(KeyFill), new Pen(B(BodyEdge), 1.5), r, 10, 10);
        if (value > 0.02)
        {
            var h = (r.Height - 4) * Math.Clamp(value, 0, 1);
            ctx.DrawRectangle(B(Accent), null, new Rect(r.X + 2, r.Bottom - 2 - h, r.Width - 4, h), 8, 8);
        }
        Label(ctx, r == L2Rect ? "L2" : "R2", r.Center, 12, Colors.White, true);
    }

    // ------------------------------------------------------------------ controls

    private void DrawControls(DrawingContext ctx)
    {
        // touchpad, with the fingers on it
        ctx.DrawRectangle(B(Down(PadButton.TouchpadClick) ? Color.FromArgb(90, Accent.R, Accent.G, Accent.B) : (Dark ? Color.FromRgb(38, 41, 49) : Color.FromRgb(226, 228, 234))),
            new Pen(B(BodyEdge), 1.5), Touchpad, 14, 14);
        foreach (var f in new[] { State.Finger1, State.Finger2 })
        {
            if (!f.Down) continue;
            var c = new Point(Touchpad.X + f.X * Touchpad.Width, Touchpad.Y + f.Y * Touchpad.Height);
            ctx.DrawEllipse(B(Accent, 70), null, c, 14, 14);
            ctx.DrawEllipse(B(Accent), null, c, 6, 6);
        }
        if (State.Finger1.Down && State.Finger2.Down)
        {
            var a = new Point(Touchpad.X + State.Finger1.X * Touchpad.Width, Touchpad.Bottom - 8);
            var b = new Point(Touchpad.X + State.Finger2.X * Touchpad.Width, Touchpad.Bottom - 8);
            ctx.DrawLine(new Pen(B(Accent), 2), a, b);
        }
        if (Mode == PadMode.Review && !string.IsNullOrEmpty(TouchMode)) Label(ctx, TouchMode, new Point(Touchpad.Center.X, Touchpad.Top + 16), 10.5, Muted, false, Touchpad.Width - 12);

        // D-pad
        var arms = new (PadButton Button, double Dx, double Dy)[] { (PadButton.DpadUp, 0, -1), (PadButton.DpadDown, 0, 1), (PadButton.DpadLeft, -1, 0), (PadButton.DpadRight, 1, 0) };
        foreach (var (button, dx, dy) in arms)
        {
            var c = new Point(DpadCentre.X + dx * 26, DpadCentre.Y + dy * 26);
            var r = dx == 0 ? new Rect(c.X - 12, c.Y - 16, 24, 32) : new Rect(c.X - 16, c.Y - 12, 32, 24);
            ctx.DrawRectangle(B(Down(button) ? Accent : KeyFill), new Pen(B(BodyEdge), 1.2), r, 5, 5);
            var arrow = button switch { PadButton.DpadUp => "▲", PadButton.DpadDown => "▼", PadButton.DpadLeft => "◀", _ => "▶" };
            Label(ctx, arrow, c, 10, Colors.White, false);
        }

        // face buttons, in their PlayStation colours
        DrawFace(ctx, PadButton.Triangle, 0, -1, "△", Color.FromRgb(64, 200, 170));
        DrawFace(ctx, PadButton.Circle, 1, 0, "○", Color.FromRgb(240, 90, 100));
        DrawFace(ctx, PadButton.Cross, 0, 1, "✕", Color.FromRgb(120, 160, 255));
        DrawFace(ctx, PadButton.Square, -1, 0, "□", Color.FromRgb(240, 130, 200));

        // sticks: the cap follows the stick
        DrawStick(ctx, LeftStick, State.LeftX, State.LeftY, Down(PadButton.L3), "L3");
        DrawStick(ctx, RightStick, State.RightX, State.RightY, Down(PadButton.R3), "R3");

        // small buttons
        ctx.DrawRectangle(B(Down(PadButton.Create) ? Accent : KeyFill), null, new Rect(CreatePos.X - 7, CreatePos.Y - 13, 14, 26), 7, 7);
        ctx.DrawRectangle(B(Down(PadButton.Options) ? Accent : KeyFill), null, new Rect(OptionsPos.X - 7, OptionsPos.Y - 13, 14, 26), 7, 7);
        ctx.DrawEllipse(B(KeyFill), new Pen(B(BodyEdge), 1), PsPos, 14, 14);
        Label(ctx, "PS", PsPos, 9, Muted, true);
        ctx.DrawRectangle(B(Down(PadButton.Mute) ? Color.FromRgb(240, 120, 60) : KeyFill), null, new Rect(MutePos.X - 16, MutePos.Y - 5, 32, 10), 5, 5);
    }

    private void DrawFace(DrawingContext ctx, PadButton button, double dx, double dy, string glyph, Color colour)
    {
        var c = new Point(FaceCentre.X + dx * FaceSpread, FaceCentre.Y + dy * FaceSpread);
        var pressed = Down(button);
        if (pressed) ctx.DrawEllipse(B(colour, 90), null, c, FaceRadius + 7, FaceRadius + 7);
        ctx.DrawEllipse(B(pressed ? colour : KeyFill), new Pen(B(BodyEdge), 1.2), c, FaceRadius, FaceRadius);
        Label(ctx, glyph, c, 17, pressed ? Colors.White : colour, true);
    }

    private void DrawStick(DrawingContext ctx, Point centre, double x, double y, bool pressed, string name)
    {
        ctx.DrawEllipse(B(Dark ? Color.FromRgb(30, 32, 38) : Color.FromRgb(210, 212, 220)), new Pen(B(BodyEdge), 1.2), centre, 36, 36);
        var cap = new Point(centre.X + x * 13, centre.Y + y * 13);
        ctx.DrawEllipse(B(pressed ? Accent : KeyFill), new Pen(B(BodyEdge), 1.5), cap, 25, 25);
        ctx.DrawEllipse(null, new Pen(B(Muted, 140), 1), cap, 17, 17);
        Label(ctx, name, cap, 10, Colors.White, true);
    }

    // ------------------------------------------------------------------ callouts

    private sealed record Callout(Point Anchor, string Main, string? Layer, bool Active, bool LayerActive);

    private string Text(PadButton button, bool layer)
    {
        var b = ControllerMap.Find(button, layer, Mode);
        return b is null ? string.Empty : Pt ? b.Pt : b.En;
    }

    private string Analog(string control)
    {
        var a = ControllerMap.AnalogFor(Mode).FirstOrDefault(x => x.Control == control);
        return a is null ? string.Empty : Pt ? a.Pt : a.En;
    }

    private Callout For(Point anchor, PadButton button)
    {
        var main = Text(button, false);
        var layer = Text(button, true);
        return new Callout(anchor, main, layer.Length > 0 ? layer : null, Down(button), Down(button) && Down(PadButton.L1));
    }

    private void DrawCallouts(DrawingContext ctx)
    {
        var face = (double dx, double dy) => new Point(FaceCentre.X + dx * FaceSpread, FaceCentre.Y + dy * FaceSpread);
        var dpad = (double dx, double dy) => new Point(DpadCentre.X + dx * 26, DpadCentre.Y + dy * 26);
        var l1 = Down(PadButton.L1);

        var left = new List<Callout>
        {
            new(L2Rect.Center, Analog("L2"), null, State.L2 > 0.05, false),
            new(L1Rect.Center, Analog("L1"), null, l1, false),
            For(CreatePos, PadButton.Create),
            For(dpad(0, -1), PadButton.DpadUp),
            For(dpad(-1, 0), PadButton.DpadLeft),
            For(dpad(1, 0), PadButton.DpadRight),
            For(dpad(0, 1), PadButton.DpadDown),
            new(LeftStick, Analog("LeftStick"), null, Math.Abs(State.LeftX) > 0.2 || Math.Abs(State.LeftY) > 0.2, false),
            For(new Point(LeftStick.X, LeftStick.Y + 26), PadButton.L3),
        };
        var right = new List<Callout>
        {
            new(R2Rect.Center, Analog("R2"), null, State.R2 > 0.05, false),
            For(R1Rect.Center, PadButton.R1),
            For(OptionsPos, PadButton.Options),
            For(face(0, -1), PadButton.Triangle),
            For(face(1, 0), PadButton.Circle),
            For(face(-1, 0), PadButton.Square),
            For(face(0, 1), PadButton.Cross),
            new(RightStick, Analog("RightStick"), null, Math.Abs(State.RightX) > 0.2 || Math.Abs(State.RightY) > 0.2, false),
            For(new Point(RightStick.X, RightStick.Y + 26), PadButton.R3),
            For(MutePos, PadButton.Mute),
        };
        Column(ctx, left, 10, 315, rightAligned: true, l1);
        Column(ctx, right, 1078, 312, rightAligned: false, l1);

        // which layout this is, top left, where a game puts it
        var modeName = Mode == PadMode.Review ? (Pt ? "MODO REVISÃO" : "REVIEW MODE") : (Pt ? "MODO NAVEGAÇÃO" : "NAVIGATION MODE");
        var other = Pt ? "segure Options para trocar" : "hold Options to switch";
        ctx.DrawText(Make(modeName, 16, Accent, FontWeight.Bold, 300), new Point(14, 10));
        ctx.DrawText(Make(other, 11.5, Muted, FontWeight.Normal, 300), new Point(14, 32));

        // the touchpad above, the light bar and the PS note below
        var touch = Analog("Touchpad") + "\n" + (Pt ? "Clique: " : "Click: ") + Text(PadButton.TouchpadClick, false);
        var touchLayer = Text(PadButton.TouchpadClick, true);
        if (touchLayer.Length > 0) touch += "  ·  L1 + " + (Pt ? "clique: " : "click: ") + touchLayer;
        var tft = Make(touch, 13, Down(PadButton.TouchpadClick) || State.FingerCount > 0 ? Accent : Ink, FontWeight.Normal, 640);
        var tpos = new Point(BoardWidth / 2 - tft.Width / 2, 14);
        ctx.DrawText(tft, tpos);
        ctx.DrawLine(new Pen(B(Muted, 160), 1), new Point(BoardWidth / 2, tpos.Y + tft.Height + 4), new Point(Touchpad.Center.X, Touchpad.Top));

        var bottom = Analog("LightBar") + "   ·   " + (Pt ? "PS: reservado pelo macOS (abre o Launchpad)" : "PS: reserved by macOS (opens Launchpad)");
        var bft = Make(bottom, 12.5, Muted, FontWeight.Normal, 1000);
        ctx.DrawText(bft, new Point(BoardWidth / 2 - bft.Width / 2, BoardHeight - bft.Height - 12));
        var swatch = Connected ? LightColor : Color.FromRgb(90, 90, 100);
        ctx.DrawRectangle(B(swatch), null, new Rect(BoardWidth / 2 - bft.Width / 2 - 26, BoardHeight - bft.Height / 2 - 12 - 7, 16, 14), 4, 4);
    }

    /// <summary>
    /// A column of labels beside the controller, kept in the vertical order of what they point at and
    /// spread evenly so none overlap, each joined to its control by a leader line.
    /// </summary>
    private void Column(DrawingContext ctx, List<Callout> items, double x, double width, bool rightAligned, bool l1)
    {
        items = items.Where(i => i.Main.Length > 0).OrderBy(i => i.Anchor.Y).ToList();
        const double top = 92, bottom = 700;
        var step = items.Count > 1 ? (bottom - top) / (items.Count - 1) : 0;
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var y = top + i * step;
            // with L1 held, a control's second-layer meaning is the one that counts
            var mainActive = item.Active && !(l1 && item.Layer is not null);
            var mainColour = mainActive ? Accent : (l1 && item.Layer is not null ? Muted : Ink);
            var main = Make(item.Main, 13.5, mainColour, mainActive ? FontWeight.Bold : FontWeight.SemiBold, width);
            FormattedText? layer = null;
            if (item.Layer is not null)
            {
                var layerColour = item.LayerActive ? Accent : (l1 ? Ink : Muted);
                layer = Make("L1 + " + item.Layer, 12, layerColour, l1 ? FontWeight.SemiBold : FontWeight.Normal, width);
            }
            var blockHeight = main.Height + (layer?.Height ?? 0);
            var y0 = y - blockHeight / 2;
            var tx = rightAligned ? x + width - main.Width : x;
            ctx.DrawText(main, new Point(tx, y0));
            if (layer is not null) ctx.DrawText(layer, new Point(rightAligned ? x + width - layer.Width : x, y0 + main.Height));

            var edge = rightAligned ? new Point(x + width + 8, y) : new Point(x - 8, y);
            var elbow = new Point(rightAligned ? Math.Min(item.Anchor.X - 30, edge.X + 30) : Math.Max(item.Anchor.X + 30, edge.X - 30), y);
            var pen = new Pen(B(item.Active ? Accent : Muted, item.Active ? (byte)255 : (byte)150), item.Active ? 1.8 : 1);
            ctx.DrawLine(pen, edge, elbow);
            ctx.DrawLine(pen, elbow, item.Anchor);
            ctx.DrawEllipse(B(item.Active ? Accent : Muted), null, item.Anchor, 3, 3);
        }
    }

    // ------------------------------------------------------------------ text

    private static FormattedText Make(string text, double size, Color colour, FontWeight weight, double maxWidth)
    {
        var ft = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default, FontStyle.Normal, weight), size, new SolidColorBrush(colour));
        ft.MaxTextWidth = maxWidth;
        return ft;
    }

    private static void Label(DrawingContext ctx, string text, Point centre, double size, Color colour, bool bold, double maxWidth = 200)
    {
        var ft = Make(text, size, colour, bold ? FontWeight.Bold : FontWeight.Normal, maxWidth);
        ft.TextAlignment = TextAlignment.Center;
        ctx.DrawText(ft, new Point(centre.X - maxWidth / 2, centre.Y - ft.Height / 2));
    }
}

namespace MilX.Desktop.Gamepad;

/// <summary>What a press of the controller does in the review.</summary>
public enum GamepadAction
{
    None,
    ConfirmAndNext,
    RejectAndNext,
    TagLowQuality,
    TagCoelution,
    TagOverannotation,
    ClearTags,
    ApplyWindowToAll,
    ApplyWindowToSample,
    ResetWindow,
    ToggleMagnify,
    NextFeature,
    PreviousFeature,
    NextUnreviewed,
    NextSample,
    PreviousSample,
    NextPage,
    PreviousPage,
    NextEvidenceTab,
    PreviousEvidenceTab,
    Undo,
    Redo,
    ResetView,
    ZoomToPeak,
    ToggleControllerWindow,
    SaveReview,
    ToggleHaptics,
    TouchpadCommit,

    // ---- navigation mode: the whole interface without mouse or keyboard
    /// <summary>Held Options: switch between review and navigation.</summary>
    ToggleMode,
    /// <summary>D-pad: the arrow key goes to the focused control first; when it does not use it, focus moves.</summary>
    ArrowUp,
    ArrowDown,
    ArrowLeft,
    ArrowRight,
    /// <summary>Left stick: focus moves to the nearest control in that direction, whatever has focus.</summary>
    FocusUp,
    FocusDown,
    FocusLeft,
    FocusRight,
    FocusNext,
    FocusPrevious,
    Activate,
    Back,
    Erase,
    ContextMenu,
    CommandPalette,
    PreviousWorkspace,
    NextWorkspace,
    PointerClick,
    PointerShiftClick,

    // ---- both modes
    /// <summary>Options: the menu of everything that can be done here — areas, the screen's own buttons, workspaces, menus.</summary>
    OpenMenu,
    /// <summary>L2 / R2 in navigation: focus hops to the previous / next area of the screen.</summary>
    PreviousZone,
    NextZone,
}

/// <summary>The two ways the controller is read: reviewing features, or driving the whole interface.</summary>
public enum PadMode
{
    Review,
    Navigate,
}

/// <summary>One button, alone or with L1 held, and what it does; in English and in Portuguese.</summary>
public sealed record ButtonBinding(PadButton Button, bool WithL1, GamepadAction Action, string En, string Pt);

/// <summary>A control that is not a button press (a stick, a trigger, the touchpad), described for the map.</summary>
public sealed record AnalogBinding(string Control, string En, string Pt);

/// <summary>
/// The whole layout, in one place. The mapper reads it to decide what a press does and the
/// controller window reads it to draw the map, so the picture cannot drift from the behaviour:
/// change a line here and both follow.
///
/// The layout keeps the verdict on the face buttons, where a thumb rests: Cross and Circle are the
/// two answers a pass gives most, and both move on to the next feature. L1 is a shift key, never an
/// action of its own, and gives the face buttons the three softer verdicts, so all five MS-DIAL tags
/// are one press or one chord away. The PS button is left alone: macOS opens Launchpad with it.
/// </summary>
public static class ControllerMap
{
    public static readonly IReadOnlyList<ButtonBinding> Buttons = new ButtonBinding[]
    {
        new(PadButton.Cross, false, GamepadAction.ConfirmAndNext, "Confirm, next feature · again: take it back", "Confirmar e avançar · de novo: retira"),
        new(PadButton.Circle, false, GamepadAction.RejectAndNext, "Misannotation, next feature · again: take it back", "Anotação errada e avançar · de novo: retira"),
        new(PadButton.Triangle, false, GamepadAction.ApplyWindowToAll, "Re-integrate all samples", "Reintegrar todas as amostras"),
        new(PadButton.Square, false, GamepadAction.ToggleMagnify, "Magnify sample in focus", "Ampliar amostra em foco"),

        new(PadButton.Cross, true, GamepadAction.TagLowQuality, "Tag: low quality spectrum", "Tag: espectro de baixa qualidade"),
        new(PadButton.Circle, true, GamepadAction.TagCoelution, "Tag: coelution", "Tag: coeluição"),
        new(PadButton.Square, true, GamepadAction.TagOverannotation, "Tag: overannotation", "Tag: sobreanotação"),
        new(PadButton.Triangle, true, GamepadAction.ApplyWindowToSample, "Re-integrate this sample only", "Reintegrar só esta amostra"),

        new(PadButton.DpadRight, false, GamepadAction.NextFeature, "Next feature", "Próxima feature"),
        new(PadButton.DpadLeft, false, GamepadAction.PreviousFeature, "Previous feature", "Feature anterior"),
        // the way out of Analytics from review mode; leaving it starts navigation mode
        new(PadButton.DpadRight, true, GamepadAction.NextWorkspace, "Next workspace (leaves the review)", "Próximo workspace (sai da revisão)"),
        new(PadButton.DpadLeft, true, GamepadAction.PreviousWorkspace, "Previous workspace (leaves the review)", "Workspace anterior (sai da revisão)"),
        new(PadButton.DpadUp, false, GamepadAction.NextUnreviewed, "Next unreviewed", "Próxima não revisada"),
        new(PadButton.DpadDown, false, GamepadAction.ResetWindow, "Window back to the run's", "Janela de volta à do run"),
        new(PadButton.DpadDown, true, GamepadAction.ClearTags, "Clear tags", "Limpar tags"),

        new(PadButton.R1, false, GamepadAction.NextEvidenceTab, "Next evidence tab", "Próxima aba de evidência"),
        new(PadButton.R1, true, GamepadAction.PreviousEvidenceTab, "Previous evidence tab", "Aba de evidência anterior"),

        new(PadButton.L3, false, GamepadAction.ResetView, "Reset retention view", "Restaurar vista de RT"),
        new(PadButton.R3, false, GamepadAction.ZoomToPeak, "Zoom to the peak", "Zoom no pico"),

        new(PadButton.Create, false, GamepadAction.Undo, "Undo", "Desfazer"),
        new(PadButton.Create, true, GamepadAction.Redo, "Redo", "Refazer"),
        new(PadButton.Options, false, GamepadAction.OpenMenu, "Menu · hold: navigation mode", "Menu · segurar: modo navegação"),
        new(PadButton.Options, true, GamepadAction.SaveReview, "Save review", "Salvar revisão"),
        new(PadButton.Mute, false, GamepadAction.ToggleHaptics, "Vibration on/off", "Vibração liga/desliga"),
        new(PadButton.TouchpadClick, false, GamepadAction.TouchpadCommit, "Set window / keep measurement", "Fixar janela / guardar medida"),
    };

    /// <summary>
    /// Navigation mode: the controller as a television remote for the whole application. Focus moves
    /// between controls, Cross presses what has focus, Circle backs out, and the parts of the
    /// interface that only a mouse could reach (a chart, a drag) are reached by the touchpad as a
    /// trackpad. Text fields open an on-screen keyboard; file dialogs become an in-application browser.
    /// </summary>
    public static readonly IReadOnlyList<ButtonBinding> NavButtons = new ButtonBinding[]
    {
        new(PadButton.Cross, false, GamepadAction.Activate, "Press / open / type into · on the ion table: review", "Apertar / abrir / digitar · na tabela de íons: revisar"),
        new(PadButton.Circle, false, GamepadAction.Back, "Back / close", "Voltar / fechar"),
        new(PadButton.Square, false, GamepadAction.Erase, "Backspace · folder up", "Apagar · pasta acima"),
        new(PadButton.Square, true, GamepadAction.ContextMenu, "Context menu", "Menu de contexto"),
        new(PadButton.Triangle, false, GamepadAction.CommandPalette, "Every menu command", "Todos os comandos do menu"),

        new(PadButton.DpadUp, false, GamepadAction.ArrowUp, "↑ in the control, else move focus", "↑ no controle, senão move o foco"),
        new(PadButton.DpadDown, false, GamepadAction.ArrowDown, "↓ in the control, else move focus", "↓ no controle, senão move o foco"),
        new(PadButton.DpadLeft, false, GamepadAction.ArrowLeft, "← in the control, else move focus", "← no controle, senão move o foco"),
        new(PadButton.DpadRight, false, GamepadAction.ArrowRight, "→ in the control, else move focus", "→ no controle, senão move o foco"),

        new(PadButton.L1, false, GamepadAction.PreviousWorkspace, "Previous workspace / tab", "Workspace / aba anterior"),
        new(PadButton.R1, false, GamepadAction.NextWorkspace, "Next workspace / tab", "Próximo workspace / aba"),
        new(PadButton.Create, false, GamepadAction.FocusNext, "Next control (Tab)", "Próximo controle (Tab)"),
        new(PadButton.Create, true, GamepadAction.FocusPrevious, "Previous control", "Controle anterior"),
        new(PadButton.Options, false, GamepadAction.OpenMenu, "Menu · hold: review mode", "Menu · segurar: modo revisão"),
        new(PadButton.Mute, false, GamepadAction.ToggleHaptics, "Vibration on/off", "Vibração liga/desliga"),
        new(PadButton.TouchpadClick, false, GamepadAction.PointerClick, "Click at the cursor", "Clique no cursor"),
        new(PadButton.TouchpadClick, true, GamepadAction.PointerShiftClick, "⇧-click / ⇧-drag at the cursor", "⇧-clique / ⇧-arrastar no cursor"),
    };

    public static readonly IReadOnlyList<AnalogBinding> NavAnalog = new AnalogBinding[]
    {
        new("L1", "Previous workspace · hold: second layer", "Workspace anterior · segurar: segunda camada"),
        new("LeftStick", "Jump focus to the nearest control", "Salta o foco para o controle mais próximo"),
        new("RightStick", "Scroll what is under focus", "Rola o que está sob o foco"),
        new("L2", "Previous area of the screen", "Área anterior da tela"),
        new("R2", "Next area of the screen", "Próxima área da tela"),
        new("Touchpad", "Trackpad: one finger moves the cursor, click clicks, click held and moved drags · on Analytics, two fingers start the review",
                        "Trackpad: um dedo move o cursor, clique clica, clique segurado e movido arrasta · em Analytics, dois dedos iniciam a revisão"),
        new("LightBar", "White: navigation mode", "Branca: modo navegação"),
    };

    public static readonly IReadOnlyList<AnalogBinding> Analog = new AnalogBinding[]
    {
        new("L1", "Hold: second layer (grey labels) · with the sticks: the window's edges", "Segurar: segunda camada (rótulos cinza) · com os analógicos: as bordas da janela"),
        new("LeftStick", "↑ ↓ browse features · ← → pan retention time · L1: left edge of the window", "↑ ↓ percorre features · ← → desloca o RT · L1: borda esquerda da janela"),
        new("RightStick", "↑ ↓ panel pages · ← → sample in focus · L1: right edge of the window", "↑ ↓ páginas de painéis · ← → amostra em foco · L1: borda direita da janela"),
        new("L2", "Zoom out (pressure = speed)", "Zoom out (pressão = velocidade)"),
        new("R2", "Zoom in (pressure = speed)", "Zoom in (pressão = velocidade)"),
        new("Touchpad", "Two fingers draw the integration window · L1 + two fingers on MS/MS or Isotopes: measure Δm/z",
                        "Dois dedos desenham a janela de integração · L1 + dois dedos em MS/MS ou Isótopos: medem Δm/z"),
        new("LightBar", "Dim: confidence in the annotation (red → green) · bright green / red: your verdict", "Fraca: confiança na anotação (vermelho → verde) · verde / vermelho forte: seu veredito"),
    };

    public static IReadOnlyList<ButtonBinding> ButtonsFor(PadMode mode) => mode == PadMode.Navigate ? NavButtons : Buttons;
    public static IReadOnlyList<AnalogBinding> AnalogFor(PadMode mode) => mode == PadMode.Navigate ? NavAnalog : Analog;

    /// <summary>The action of a press, given whether L1 is held. A chord without a binding falls back to the plain press.</summary>
    public static GamepadAction Resolve(PadButton button, bool l1Held, PadMode mode = PadMode.Review)
    {
        var table = ButtonsFor(mode);
        if (l1Held)
        {
            foreach (var b in table)
            {
                if (b.Button == button && b.WithL1) return b.Action;
            }
        }
        foreach (var b in table)
        {
            if (b.Button == button && !b.WithL1) return b.Action;
        }
        return GamepadAction.None;
    }

    public static ButtonBinding? Find(PadButton button, bool withL1, PadMode mode = PadMode.Review)
    {
        foreach (var b in ButtonsFor(mode))
        {
            if (b.Button == button && b.WithL1 == withL1) return b;
        }
        return null;
    }
}

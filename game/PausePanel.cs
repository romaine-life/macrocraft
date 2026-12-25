using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>The menu on Escape. Like every panel it stops the whole game behind it, so no clock runs and no key or click reaches the fight until it closes.</summary>
public partial class PausePanel : CanvasLayer
{
    readonly BattleScreen _b; Action? _goOn; Button? _again; string _said = "";
    public PausePanel(BattleScreen b) { _b = b; Layer = 15; ProcessMode = ProcessModeEnum.Always; }

    public override void _Ready()
    {
        _goOn = Main.I.Hold(); var root = new Control { Theme = Ui.Theme }; AddChild(root.Full()); root.AddChild(new ColorRect { Color = new(.03f, .04f, .05f, .6f) }.Full()); var mid = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; root.AddChild(new Page(mid));
        var v = new VBoxContainer { CustomMinimumSize = new(300, 0) }; v.With(Ui.Label("Paused", 28), MenuParts.GoSmall("Carry on", Close, "Esc")); if (_b.Started) v.AddChild(_again = Ui.Btn(_said = AgainSays, Again));
        v.With(Ui.Btn("Field guide (F9)", GuideScreen.Toggle), Ui.Btn("Packages (F4)", PackagesScreen.Toggle), Ui.Btn("Tuning (F10)", TuningPanel.Toggle), _b.World.FullBase ? Ui.Btn("Build plans", () => PlanScreen.Open()) : Ui.Btn("Open in lab", () => Go(() => Main.I.Show(LabScreen.FromBattle(_b)))), Ui.Btn("Controls (F1)", () => Main.I.OpenSheet(Sheet.Controls())), Ui.Btn("Settings", () => Main.I.OpenSheet(Sheet.Settings())), Ui.Btn("Leave", () => Go(Main.I.Leave))); var card = new PanelContainer(); card.AddThemeStyleboxOverride("panel", Skin.Plate(22)); mid.AddChild(card.With(v)); PageTurn.In(root);
    }

    string AgainSays => $"{_b.AgainSays ?? (_b.Over ? "Retry" : "Start over")} ({Keys.Map.Cap("restart")})";
    /// <summary>The key may have been changed since, in the settings opened from here. A button draws its own key and has no text to change, so another one takes its place.</summary>
    public override void _Process(double dt) { if (_again is not { } old || AgainSays == _said) return; old.AddSibling(_again = Ui.Btn(_said = AgainSays, Again)); old.GetParent().RemoveChild(old); old.QueueFree(); }

    public void Close() { if (_goOn == null) return; _goOn(); _goOn = null; QueueFree(); }
    /// <summary>Closed first, because a fight may want to ask before it gives up, and that card needs the game to run.</summary>
    void Again() { Close(); _b.Retry(); }
    void Go(Action go) { Close(); _b.Depart(go); }

    public override void _Input(InputEvent e)
    {
        // A panel opened from here has the keys until it closes.
        if (_goOn == null || Main.I.Covered || e is not InputEventKey { Pressed: true, Echo: false } k || KeyWalk.Wants(k)) return; GetViewport().SetInputAsHandled();
        string? id = Keys.Map.Find(Keys.Name(k), k.CtrlPressed, k.ShiftPressed, k.AltPressed, KeyWhen.Both).Id;
        if (k.Keycode == Key.Escape || id == "menu2") Close(); else if (id == "pause") { Close(); _b.Paused = false; } else if (id == "restart" && _b.Started) Again(); else Main.I.OpenPanel(k);
    }
}

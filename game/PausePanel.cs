using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>The menu on Escape. Like every panel it stops the whole game behind it, so no clock runs and no key or click reaches the fight until it closes.</summary>
public partial class PausePanel : CanvasLayer
{
    readonly BattleScreen _b; Action? _goOn; readonly VBoxContainer _v = new() { CustomMinimumSize = new(300, 0) };
    public PausePanel(BattleScreen b) { _b = b; Layer = 15; ProcessMode = ProcessModeEnum.Always; }

    public override void _Ready()
    {
        _goOn = Main.I.Hold(); var root = new Control { Theme = Ui.Theme }; AddChild(root.Full()); root.AddChild(new ColorRect { Color = new(.03f, .04f, .05f, .6f) }.Full()); var mid = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; root.AddChild(new Page(mid));
        var card = new PanelContainer(); card.AddThemeStyleboxOverride("panel", Skin.Plate(22)); mid.AddChild(card.With(_v)); Fill(); AddChild(new OnKeys(Fill)); PageTurn.In(root);
    }
    /// <summary>Again whenever a key was changed, because the settings open from here.</summary>
    void Fill()
    {
        // Whoever puts something of this menu on F10, as StarCraft does, gets that here, and the button for the panel names no key.
        static string To(string panel, string key) => Own(key) == null ? $"{panel} ({key})" : panel;
        _v.Clear(); _v.With(Ui.Label("Paused", 28), MenuParts.GoSmall("Carry on", Close, "Esc")); if (_b.Started) _v.AddChild(Ui.Btn($"{_b.AgainSays ?? (_b.Over ? "Retry" : "Start over")} ({Keys.Map.Cap("restart")})", Again));
        _v.With(Ui.Btn(To("Field guide", "F9"), GuideScreen.Toggle), Ui.Btn(To("Packages", "F4"), PackagesScreen.Toggle), Ui.Btn(To("Tuning", "F10"), TuningPanel.Toggle), _b.World.FullBase ? Ui.Btn("Build plans", () => PlanScreen.Open()) : Ui.Btn("Open in lab", () => Go(() => Main.I.Show(LabScreen.FromBattle(_b)))), Ui.Btn(To("Controls", "F1"), () => Main.I.OpenSheet(Sheet.Controls())), Ui.Btn("Settings", () => Main.I.OpenSheet(Sheet.Settings())), Ui.Btn("Leave", () => Go(Main.I.Leave)));
    }
    /// <summary>What the player's own keys do in this menu. They go before those of the panels.</summary>
    static string? Own(string key, bool ctrl = false, bool shift = false, bool alt = false) => Keys.Map.Find(key, ctrl, shift, alt, KeyWhen.Both).Id is ("menu2" or "pause" or "restart") and var id ? id : null;

    public void Close() { if (_goOn == null) return; _goOn(); _goOn = null; QueueFree(); }
    /// <summary>Closed first, because a fight may want to ask before it gives up, and that card needs the game to run.</summary>
    void Again() { Close(); _b.Retry(); }
    void Go(Action go) { Close(); _b.Depart(go); }

    public override void _Input(InputEvent e)
    {
        // A panel opened from here has the keys until it closes.
        if (_goOn == null || Main.I.Covered || e is not InputEventKey { Pressed: true, Echo: false } k || KeyWalk.Wants(k)) return; GetViewport().SetInputAsHandled();
        string? id = Own(Keys.Name(k), k.CtrlPressed, k.ShiftPressed, k.AltPressed); if (k.Keycode == Key.Escape || id == "menu2") Close(); else if (id == "pause") { Close(); _b.Paused = false; } else if (id == "restart" && _b.Started) Again(); else Main.I.OpenPanel(k);
    }
}

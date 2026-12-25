using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>A dimmed sheet over the whole screen with a panel in the middle. Closes on Escape, its button, or a click outside.</summary>
public partial class Sheet : CanvasLayer
{
    readonly Control _body; readonly string _title; public Action? Closed;
    public Sheet(string title, Control body) { _title = title; _body = body; Layer = 20; ProcessMode = ProcessModeEnum.Always; }
    public override void _Ready()
    {
        var root = new Control { Theme = Ui.Theme }; AddChild(root.Full()); root.AddChild(Ui.Dimmed(Close).Full());
        var c = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; root.AddChild(new Page(c)); var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 14); var card = new PanelContainer(); card.AddThemeStyleboxOverride("panel", Skin.Plate(22)); c.AddChild(card.With(v.With(Modal.Head(_title, null, Close), _body))); PageTurn.In(root);
    }
    public override void _Input(InputEvent e) { if (e is InputEventKey { Pressed: true, Keycode: Key.Escape or Key.F1 }) { GetViewport().SetInputAsHandled(); Close(); } }
    public void Close() { Closed?.Invoke(); QueueFree(); }

    public static Sheet Controls()
    {
        if (Main.I.Current is MakerScreen) return MakerScreen.Help();
        var all = new VBoxContainer(); all.AddThemeConstantOverride("separation", 18); Fill(all); return new Sheet("Controls", all).With(new OnKeys(() => Fill(all)));
    }
    static void Fill(VBoxContainer all)
    {
        all.Clear(); var cols = new HBoxContainer(); cols.AddThemeConstantOverride("separation", 48); string K(string id) => $"‹{Keys.Map.Cap(id)}›"; string q = string.Join(" ", Enumerable.Range(1, 4).Select(i => K("package" + i)));
        // Written out once somebody has moved one of them.
        string Row(IEnumerable<string> ids, string usual) => ids.Any(Keys.Map.Changed.ContainsKey) ? string.Join(" ", ids.Select(K)) : usual;
        string squads = Row(Enumerable.Range(1, 9).Select(i => "squad" + i), "‹1› to ‹9›"), view = Row(["left", "right", "up", "down"], "arrows");
        cols.With(Block("Orders", ("Right-click", "Move, or attack the enemy clicked"), ($"{K("attack")} then click", "Attack: does whatever the package says"), ($"{K("patrol")} then click", "Patrol there and back"), (K("stop"), "Stop"), (K("hold"), "Hold position"), (K("ability"), "Use the selected units' ability, at the mouse"), ("Hold ‹Shift›", "Add the order after the ones before it"), ("On the small map", "Every order works there too")),
            Block("Packages", (q, "Give ground, stand, go round them, and whatever the fight lends you. Tap one and the selected units switch to it"), (K("manual"), "Manual: no package at all"), ("Hold any of those", "Borrow it: let go and they return to what they had"), ($"{K("package4")} again", "The second package on that key, if a fight lends you two. Hold it to borrow that one. Quick presses in a row count as one"), ("‹Shift› and any of those", "Switch once the orders you gave are done"), (K("rules"), "Show what rule every unit is following"), ("‹F4›", "Read and change your packages")),
            Block("Squads", (squads, "Pick a squad. Twice to look at it"), ("Hold a number", Profile.I.Set.Visits ? "Give an order, let go, and your old selection is back" : "The same as pressing it. Settings can make it borrow the squad"), ("‹Ctrl› ‹Shift› ‹Alt›", "With a number: make that squad, add to it, or make it and leave the old one"), ("Double-click", "Pick every unit of that kind on screen"), (K("army"), "Pick the whole army"), (K("kind"), "In a mixed selection, aim package keys at one kind")),
            Block("View and fight", (K("alert"), "Look where you're being hit"), (K("centre"), "Look at the selection"), ($"Wheel, middle button, {view}", "Zoom, drag, move the view"), ($"‹Ctrl› and {K("spot1")}", $"Save a view. {Keys.Map.Cap("spot1")} alone comes back to it. {Keys.Map.Cap("spot2")}, {Keys.Map.Cap("spot3")} and {Keys.Map.Cap("spot4")} too"), (K("pause"), "Pause. Look round as long as you like. No orders until you go on"), (K("restart"), "Start over"), ($"{K("build")} {K("train1")} to {K("train5")} {K("overtime")}", "With a base: new building, the card's buttons, overtime"), ($"{K("orders")} {K("plan1")} {K("plan2")} {K("plan3")}", "Read the build plan, or start another"), (K("byhand"), "Stop the plan and run the base by hand")));
        var foot = MenuParts.WithKeys("On every page: ‹Tab› and the arrow keys go to anything you can press, ‹Enter› does what the amber button says, and ‹Esc› goes back.", 18, Ui.Dim);
        all.With(cols, new Hairline(Ui.Line), new HBoxContainer().With(foot.Fill(), Ui.Btn("Change keys", () => Main.I.OpenSheet(KeysSheet.Open()))));
        static VBoxContainer Block(string name, params (string K, string T)[] rows)
        {
            var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 9); v.AddChild(Skin.Cap(name)); foreach (var (k, t) in rows) { var l = Ui.Label(t, 17, Ui.Dim, true); l.CustomMinimumSize = new(290, 0); l.AddThemeConstantOverride("line_spacing", 0); var r = new VBoxContainer(); r.AddThemeConstantOverride("separation", 2); v.AddChild(r.With(MenuParts.WithKeys(k), l)); }
            return v;
        }
    }

    public static Sheet Settings() => new SettingsPage();
}

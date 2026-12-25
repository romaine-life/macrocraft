using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Setting up a whole game: who to face, how they open, and which plan your own base starts on.</summary>
public partial class SkirmishScreen : Control
{
    static Level _level = Level.Recruit; static Opening? _opening; readonly HBoxContainer _cols = new();
    public static void Go(Level l, Opening? o) { _level = l; _opening = o; Main.I.Fight(Skirmish.Make(l, o ?? (Opening)(GD.Randi() % 3))); }

    public override void _Ready()
    {
        this.Full(); Theme = Ui.Theme; AddChild(new ColorRect { Color = Ui.Ink }.Full()); var pad = new MarginContainer(); foreach (var s in new[] { "left", "right" }) pad.AddThemeConstantOverride("margin_" + s, 60); pad.AddThemeConstantOverride("margin_top", 34); pad.AddThemeConstantOverride("margin_bottom", 34); AddChild(pad.Full());
        var page = new VBoxContainer(); page.AddThemeConstantOverride("separation", 22); pad.AddChild(page); var words = new VBoxContainer().Fill(); words.AddThemeConstantOverride("separation", 0); var home = Ui.Btn("Main menu", Main.I.ShowMenu, 18); home.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        page.AddChild(new HBoxContainer().With(words.With(Ui.Label("Skirmish", 46), Ui.Label("A whole game. You both start with a depot and six workers. Destroy every depot they have.", 20, Ui.Dim)), home)); _cols.AddThemeConstantOverride("separation", 40); _cols.SizeFlagsVertical = SizeFlags.ExpandFill; page.AddChild(_cols);
        var go = Ui.Btn("Start", () => Go(_level, _opening), 28); go.CustomMinimumSize = new(240, 60); go.SizeFlagsHorizontal = SizeFlags.ShrinkBegin; page.AddChild(go); Build();
    }

    /// <summary>The card at the end of a whole game: how both bases did, and what the enemy was up to.</summary>
    public static PanelContainer End(BattleScreen b, bool won)
    {
        var w = b.World; var v = new VBoxContainer { CustomMinimumSize = new(640, 0) }; v.AddThemeConstantOverride("separation", 12); v.With(Ui.Label(won ? "Won" : "Lost", 40, won ? Ui.Good : Ui.Bad), Ui.Label(won ? $"Their last depot fell after {PlanText.Clock(w.Time)}." : $"Your last depot fell after {PlanText.Clock(w.Time)}.", 19));
        var g = new GridContainer { Columns = 3 }; g.AddThemeConstantOverride("h_separation", 40); g.AddThemeConstantOverride("v_separation", 4); v.AddChild(g); void Row(string name, string a, string c) => g.With(Ui.Label(name, 18, Ui.Dim), Ui.Label(a, 18, new("9fd0ff")), Ui.Label(c, 18, new("ffab8f")));
        var (us, them) = (w.Bases[0], w.Bases[1]); Row("", "You", "Them"); Row("Minerals brought in", $"{us.Mined:0}", $"{them.Mined:0}"); Row("Left unspent", $"{w.Minerals[0]:0}", $"{w.Minerals[1]:0}"); Row("Trained", $"{us.UnitsMade}", $"{them.UnitsMade}"); Row("Workers lost", $"{us.WorkersLost}", $"{them.WorkersLost}");
        v.AddChild(Ui.Label($"They played {b.Sc.EnemyPlan!.Name}. {b.Sc.EnemyPlan.Note}", 18, Ui.Dim, true)); var row = new HBoxContainer(); v.AddChild(row);
        row.With(Ui.Btn("Again (Enter)", b.Retry, 20), Ui.Btn("Read their plan", () => Read(b, b.Sc.EnemyPlan), 20), Ui.Btn("Watch replay", () => b.StartReplay(0), 20), Ui.Btn("New game", () => Main.I.Show(new SkirmishScreen()), 20), Ui.Btn("Leave", Main.I.ShowMenu, 20)); return new PanelContainer().With(v);
    }
    static void Read(Node host, BuildPlan p)
    {
        var m = new Modal(p.Name, p.Note, 760); var list = new VBoxContainer().Fill(); list.AddThemeConstantOverride("separation", 5); var pad = new MarginContainer().Fill(); pad.AddThemeConstantOverride("margin_right", 14); m.Body.AddChild(new ScrollContainer { CustomMinimumSize = new(0, 480), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }.With(pad.With(list)));
        for (int i = 0; i < p.Lines.Count; i++) list.AddChild(Ui.Label($"{i + 1}.  {PlanText.Describe(p.Lines[i])}", 18, PlanText.IsArmyOrder(p.Lines[i].Do) ? new("ffab8f") : null, true));
        m.Body.AddChild(new HBoxContainer().With(Ui.Btn("Copy it to my plans", () => { var c = PlanEditor.Copy(p); m.Close(); BasePanel.Now?.Say($"Saved as {c.Name}."); }, 19, "Without the lines that move an army. That part stays yours."))); m.On(host);
    }

    void Build()
    {
        _cols.Clear(); VBoxContainer Col(string t, string sub) { var v = new VBoxContainer().Fill(); v.AddThemeConstantOverride("separation", 10); _cols.AddChild(v.With(Ui.Label(t, 26, Ui.Accent), Ui.Label(sub, 18, Ui.Dim, true))); return v; }
        var who = Col("Who you face", "They all play by your rules. The better ones have better plans and packages."); foreach (var l in Enum.GetValues<Level>()) who.AddChild(Modal.Choice(l.ToString() + (Profile.I.Won.Contains(Skirmish.Id(l)) ? "   beaten" : ""), Skirmish.Describe(l), () => { _level = l; Build(); }, _level == l));
        var how = Col("How they open", "Each opening has another it does badly against."); foreach (var o in Enum.GetValues<Opening>()) how.AddChild(Modal.Choice(o.ToString(), Skirmish.Describe(o), () => { _opening = o; Build(); }, _opening == o)); how.AddChild(Modal.Choice("Surprise me", "Find out by scouting.", () => { _opening = null; Build(); }, _opening == null));
        var sc = Skirmish.Make(Level.Recruit, Opening.Steady); var mine = Col("Your build plan", "What your base does by itself. You can switch or stop it at any time."); var keys = Profile.PlansFor(sc); int on = Profile.PlanOn(sc);
        for (int i = 0; i < 3; i++) if (keys[i] is { } p) { int k = i; mine.AddChild(Modal.Choice($"{p.Name}   ({Keys.Map.Cap("plan" + (i + 1))})", p.Note, () => { Profile.SetPlanOn(sc, k); Build(); }, on == k)); } mine.AddChild(Modal.Choice("No plan", "Run the whole base by hand.", () => { Profile.SetPlanOn(sc, -1); Build(); }, on < 0)); mine.AddChild(Ui.Btn("Read and change plans", () => PlanScreen.Open(sc, Build), 18));
    }
}

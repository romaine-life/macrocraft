using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Setting up a whole game: who to face, how they open, and which plan your own base starts on.</summary>
public partial class SkirmishScreen : Control
{
    static Level _level = Level.Recruit; static Opening? _opening; readonly HBoxContainer _cols = new();
    public static void Go(Level l, Opening? o) { _level = l; _opening = o; Profile.I.SkirmishLevel = l.ToString(); Profile.I.SkirmishOpening = o?.ToString() ?? ""; Profile.Save(); Main.I.Fight(Skirmish.Make(l, o ?? (Opening)(GD.Randi() % 3))); }

    public override void _Ready()
    {
        // Starts from what was chosen last time.
        if (Enum.TryParse(Profile.I.SkirmishLevel, out Level last)) _level = last; _opening = Enum.TryParse(Profile.I.SkirmishOpening, out Opening first) ? first : null;
        this.Full(); Theme = Ui.Theme; AddChild(new ColorRect { Color = Ui.Ink }.Full()); var pad = new MarginContainer(); foreach (var s in new[] { "left", "right" }) pad.AddThemeConstantOverride("margin_" + s, 60); pad.AddThemeConstantOverride("margin_top", 34); pad.AddThemeConstantOverride("margin_bottom", 34); AddChild(pad.Full());
        var page = new VBoxContainer(); page.AddThemeConstantOverride("separation", 22); pad.AddChild(page); var words = new VBoxContainer().Fill(); words.AddThemeConstantOverride("separation", 0); var home = Ui.Btn("Main menu", Main.I.ShowMenu, 18); home.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        page.AddChild(new HBoxContainer().With(words.With(Ui.Label("Skirmish", 46), Ui.Label("A whole game. You both start with a depot and six workers. Destroy every depot they have.", 20, Ui.Dim)), home)); _cols.AddThemeConstantOverride("separation", 40); page.AddChild(_cols);
        var go = Ui.Btn("Start", () => Go(_level, _opening), 28); go.CustomMinimumSize = new(240, 64); go.SizeFlagsHorizontal = SizeFlags.ShrinkBegin; var sc = Skirmish.Make(Level.Recruit, Opening.Steady);
        var facts = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkEnd }.Fill(); facts.AddThemeConstantOverride("separation", 8); foreach (string t in new[] { "Minerals run out, so sooner or later you need a depot beside a fresh patch.", $"Every depot feeds {Profile.Tuning.PeoplePerDepot:0} people. Workers count too.", "Your build plan runs the base, but only you can order overtime, and only you move the army." }) facts.AddChild(Ui.Label(t, 19, Ui.Dim, true)); facts.AddChild(new Control { CustomMinimumSize = new(0, 10) }); facts.AddChild(go);
        var low = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.End }; low.AddThemeConstantOverride("separation", 40); page.AddChild(low.With(facts, new BaseMap(sc) { SizeFlagsVertical = SizeFlags.ShrinkEnd })); Build();
    }

    /// <summary>The ground a skirmish is fought on: both bases, and the minerals nobody has taken yet.</summary>
    sealed partial class BaseMap : Control
    {
        readonly Scenario _s; public BaseMap(Scenario s) { _s = s; CustomMinimumSize = new(500, 500 * s.Height / s.Width); MouseFilter = MouseFilterEnum.Ignore; }
        public override void _Draw()
        {
            float k = Size.X / _s.Width; Vector2 P(System.Numerics.Vector2 p) => new Vector2(p.X, p.Y) * k; var font = Ui.Theme.DefaultFont ?? ThemeDB.FallbackFont; void Name(Vector2 at, string t, Color c) { var z = font.GetStringSize(t, HorizontalAlignment.Left, -1, 17); DrawString(font, at - new Vector2(z.X / 2, 0), t, HorizontalAlignment.Left, -1, 17, c); }
            DrawRect(new(Vector2.Zero, Size), new("2f3a2c")); foreach (var w in _s.Walls) DrawRect(new(P(new(w.X, w.Y)), new Vector2(w.W, w.H) * k), new("6d6a60")); foreach (var m in _s.Minerals) DrawCircle(P(m), 3, new("7fd4e6"));
            foreach (var d in _s.Sites)
            {
                var at = P(d); int team = _s.Squads.FirstOrDefault(q => q.Kind == UnitKind.Depot && new System.Numerics.Vector2(q.X, q.Y) == d)?.Team ?? -1; var c = team == 0 ? Ui.Mine : team == 1 ? Ui.Theirs : Ui.Dim with { A = .8f };
                if (team >= 0) { DrawRect(new(at - new Vector2(9, 9), new(18, 18)), c); Name(at + new Vector2(team == 0 ? 34 : -36, 6), team == 0 ? "You" : "Them", Colors.White); } else DrawArc(at, 9, 0, MathF.Tau, 24, c, 2, true);
            }
            DrawRect(new(Vector2.Zero, Size), Ui.Line, false, 1);
        }
    }

    /// <summary>The card at the end of a whole game: how both bases did, and what the enemy was up to.</summary>
    public static PanelContainer End(BattleScreen b, bool won)
    {
        var w = b.World; var v = new VBoxContainer { CustomMinimumSize = new(640, 0) }; v.AddThemeConstantOverride("separation", 12); v.With(Ui.Label(won ? "Won" : "Lost", 40, won ? Ui.Good : Ui.Bad), Ui.Label(won ? $"Their last depot fell after {PlanText.Clock(w.Time)}." : $"Your last depot fell after {PlanText.Clock(w.Time)}.", 19));
        var g = new GridContainer { Columns = 3 }; g.AddThemeConstantOverride("h_separation", 40); g.AddThemeConstantOverride("v_separation", 4); v.AddChild(g); void Row(string name, string a, string c) => g.With(Ui.Label(name, 18, Ui.Dim), Ui.Label(a, 18, new("9fd0ff")), Ui.Label(c, 18, new("ffab8f")));
        var (us, them) = (w.Bases[0], w.Bases[1]); Row("", "You", "Them"); Row("Minerals brought in", $"{us.Mined:0}", $"{them.Mined:0}"); Row("Left unspent", $"{w.Minerals[0]:0}", $"{w.Minerals[1]:0}"); Row("Trained", $"{us.UnitsMade}", $"{them.UnitsMade}"); Row("Soldiers lost", $"{us.SoldiersLost}", $"{them.SoldiersLost}"); Row("Workers lost", $"{us.WorkersLost}", $"{them.WorkersLost}"); if (Advice(w, won) is { } tip) v.AddChild(Ui.Label(tip, 19, null, true));
        v.AddChild(Ui.Label($"Their plan was {b.Sc.EnemyPlan!.Name}. {b.Sc.EnemyPlan.Note}", 18, Ui.Dim, true)); var row = new HBoxContainer(); v.AddChild(row);
        // After a win the next thing to try is somebody better.
        if (won && Enum.TryParse(Profile.I.SkirmishLevel, out Level l) && l < Level.General) row.AddChild(Ui.Btn($"Face a {l + 1}", () => Go(l + 1, null), 20));
        row.With(Ui.Btn("Again (Enter)", b.Retry, 20), Ui.Btn("Read their plan", () => Read(b, b.Sc.EnemyPlan), 20), Ui.Btn("Watch replay", () => b.StartReplay(0), 20), Ui.Btn("New game", () => Main.I.Show(new SkirmishScreen()), 20), Ui.Btn("Leave", Main.I.ShowMenu, 20)); return new PanelContainer().With(v);
    }
    /// <summary>The one thing that would have helped most, going by the numbers.</summary>
    static string? Advice(World w, bool won)
    {
        var (us, them) = (w.Bases[0], w.Bases[1]); float left = w.Minerals[0]; int rifles = (int)(left / w.T[UnitKind.Rifle].Cost); if (won) return left > 500 ? $"You still had {left:0} minerals. Spent sooner, that is {rifles} more rifles and a quicker win." : null;
        if (left > 400) return $"{left:0} minerals were never spent. That is {rifles} rifles who never fought."; if (w.Time < 330) return "They came early. A tower by the minerals and your first soldiers close to home buy you time.";
        if (us.WorkersLost > 9) return $"You lost {us.WorkersLost} workers. A tower by the minerals helps, and so does the line that makes workers run from the enemy."; if (them.Mined > us.Mined * 1.25f) return $"They brought in {them.Mined / us.Mined * 100 - 100:0}% more minerals than you. A second depot sooner, or overtime at your depot, closes that gap.";
        return "You had as much to spend as they did, so it was lost in the fighting. The replay shows which package let you down.";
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
        var who = Col("Who you face", "They all earn and pay just what you do. The better ones have better plans and packages."); foreach (var l in Enum.GetValues<Level>()) who.AddChild(Modal.Choice(l.ToString() + (Profile.I.Won.Contains(Skirmish.Id(l)) ? "   beaten" : ""), Skirmish.Describe(l), () => { _level = l; Build(); }, _level == l));
        var how = Col("How they open", "Each opening has another it does badly against."); foreach (var o in Enum.GetValues<Opening>()) how.AddChild(Modal.Choice(o.ToString(), Skirmish.Describe(o), () => { _opening = o; Build(); }, _opening == o)); how.AddChild(Modal.Choice("Surprise me", "Find out by scouting.", () => { _opening = null; Build(); }, _opening == null));
        var sc = Skirmish.Make(Level.Recruit, Opening.Steady); var mine = Col("Your build plan", "What your base does by itself. You can switch or stop it at any time."); var keys = Profile.PlansFor(sc); int on = Profile.PlanOn(sc);
        for (int i = 0; i < 3; i++) if (keys[i] is { } p) { int k = i; mine.AddChild(Modal.Choice($"{p.Name}   ({Keys.Map.Cap("plan" + (i + 1))})", p.Note, () => { Profile.SetPlanOn(sc, k); Build(); }, on == k)); } mine.AddChild(Modal.Choice("No plan", "Run the whole base by hand.", () => { Profile.SetPlanOn(sc, -1); Build(); }, on < 0)); mine.AddChild(Ui.Btn("Read and change plans", () => PlanScreen.Open(sc, Build), 18));
    }
}

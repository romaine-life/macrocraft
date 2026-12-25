using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>A drill fought by hand, to feel what a package does for you. At the end the two are set side by side.</summary>
public partial class ByHand : BattleScreen
{
    readonly Drill _d; readonly Package? _from; readonly Package _p; CanvasLayer _layer = null!; Control? _end;
    /// <summary>The best attempt at each drill so far, for as long as the game is open.</summary>
    static readonly Dictionary<string, LabResult> Best = new();
    public ByHand(Drill d, Package? p) : base(d.ByHand()) { _d = d; _from = p; _p = (p ?? d.Starter).Clone(); }

    public override void _Ready() { base._Ready(); _layer = new CanvasLayer { Layer = 5 }; AddChild(_layer); }
    public override void _Process(double dt) { base._Process(dt); if (_end != null) _end.Visible = Over && !Replaying; }
    public override void Retry() => Main.I.Show(new ByHand(_d, _from));
    /// <summary>The drill this came from, with the package it was left with.</summary>
    public LabScreen Drill() => new(_d, _from);

    static bool Better(LabResult a, LabResult b) => (a.Passed, a.Won, a.Left, -a.Seconds).CompareTo((b.Passed, b.Won, b.Left, -b.Seconds)) > 0;

    protected override void End()
    {
        bool won = World.Winner == 0; Story = Story.Of(Rec, World.T, World.Winner); int left = World.Units.Count(u => u.Team == 0 && u.Kind.IsSoldier()), started = Rec.Frames[0].Units.Count(u => u.Team == 0 && u.Kind.IsSoldier()), foes = Rec.Frames[0].Units.Count(u => u.Team == 1 && u.Kind.IsSoldier());
        var mine = new LabResult(0, won, _d.Goal.Met(won, left, World.Time), left, started, World.Units.Count(u => u.Team == 1 && u.Kind.IsSoldier()), foes, 0, World.Time); var theirs = _d.Fight(_p).Run(World.T, 0); if (TookOverAt == null && (!Best.TryGetValue(_d.Id, out var top) || Better(mine, top))) Best[_d.Id] = mine;
        Sfx.Play(won ? "win" : "lose"); Settle(); Ask(); _end?.QueueFree(); var v = EndCard.Column();
        v.AddChild(EndCard.Head(mine.Passed ? "Goal met" : won ? "Won, but missed the goal" : "Lost", mine.Passed ? Ui.Good : won ? Ui.Accent : Ui.Bad, "Goal: " + LabScreen.GoalText(_d)));
        var g = new GridContainer { Columns = 5 }; g.AddThemeConstantOverride("h_separation", 34); g.AddThemeConstantOverride("v_separation", 6); void Row(string who, LabResult r, Color c) { g.AddChild(Ui.Label(who, 21, c)); g.AddChild(Ui.Label(r.Passed ? "Goal met" : r.Won ? "Won only" : "Lost", 21, r.Passed ? Ui.Good : r.Won ? Ui.Accent : Ui.Bad)); g.AddChild(Ui.Label($"{r.Left} of {r.Started} left", 21)); g.AddChild(Ui.Label($"{r.EnemyLeft} of theirs left", 21)); g.AddChild(Ui.Label($"{r.Seconds:0.0} s", 21)); }
        Row("You, by hand", mine, Ui.Text); if (Best.TryGetValue(_d.Id, out var best) && !ReferenceEquals(best, mine)) Row("Your best by hand", best, Ui.Dim); Row(_p.Name + ", by itself", theirs, Ui.Text); v.AddChild(g);
        v.With(new HSeparator(), Ui.Label(Verdict(mine, theirs), 19, null, true)); var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 10);
        v.AddChild(row.With(Ui.Btn("Back to the drill (Enter)", Main.I.Leave, 20), Ui.Btn($"Retry ({Keys.Map.Cap("restart")})", Retry, 20), Ui.Btn(won ? "Watch replay" : "See where it turned", () => { StartReplay(0); if (!won) GoToTurn(); }, 20)));
        _end = EndCard.Put(_layer, v);
    }

    string Verdict(LabResult me, LabResult it) =>
        me.Passed && it.Passed ? "You can do it by hand. The package does it every time, and leaves your hands free for the rest of the battle." :
        me.Passed ? "Your hands know something your package doesn't yet. What did you do that it doesn't? Write that down as a rule." :
        it.Passed ? "The package gives every unit its own orders, many times a second. Nobody clicks that fast." :
        Better(me, it) ? "Neither made it, but you did better than the package. What did you do that it doesn't?" : "Neither made it. Watch where it turned, then change one rule.";
}

using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>In a paused fight or a replay: the picked unit's rules, with each condition marked true or false and the live value behind it.</summary>
public partial class WhyPanel : PanelContainer
{
    /// <summary>True while it takes the place of the plain rule list.</summary>
    public static bool Showing; public static float Top;
    readonly BattleScreen _b; readonly VBoxContainer _v = new(); Task<Dictionary<int, Thinking>?>? _job; (int Tick, int Id) _asked = (-1, 0), _shown = (-1, 0); Dictionary<int, Thinking>? _got; int _gotTick = -1; World? _of; Explainer? _explain; double _since; readonly ScrollContainer _scroll = new() { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
    public WhyPanel(BattleScreen b) { _b = b; Visible = false; Theme = Ui.Theme; AddThemeStyleboxOverride("panel", Skin.Plate(14)); }
    public override void _Ready()
    {
        _v.AddThemeConstantOverride("separation", 4); _scroll.AddChild(_v.Fill()); AddChild(_scroll);
    }

    public override void _ExitTree() => Showing = false;
    public override void _Process(double dt)
    {
        int id = _b.Sel.Count == 1 ? _b.Sel.First() : 0; bool on = id != 0 && _b.Now.Tick > 0 && (_b.Replaying || !_b.Over && _b.Paused); var at = _b.Now.Units.FirstOrDefault(u => u.Id == id); if (at.Id == 0 || !at.Kind.IsSoldier()) on = false;
        Visible = Showing = on; if (!on) return; Fit(); int tick = _b.Now.Tick;
        if (_job is { IsCompleted: true } j) { _job = null; if (j.IsFaulted) GD.PushError(j.Exception!.ToString()); else { _got = j.Result; _gotTick = _asked.Tick; _shown = (-1, 0); } }
        // While a replay runs, new words more often than this could not be read anyway.
        if (_gotTick != tick && _job == null && ((_since += dt) > .12 || _b.Paused))
        {
            _since = 0; _asked = (tick, id); if (_of != _b.World) { _of = _b.World; _explain = new(_b.Sc, _of.T.Clone()); } var x = _explain!; var log = _of.Log.ToArray(); var f = _b.Now; _job = Task.Run(() => x.At(f, log));
        }
        if (_got == null && _gotTick < 0 || _shown == (_gotTick, id)) return; _shown = (_gotTick, id); Fill(at);
    }

    void Fill(UnitFrame u)
    {
        _v.Clear(); _v.AddChild(Ui.Label($"{u.Kind}, {Math.Max(1, u.Hp):0} of {u.MaxHp:0} health", 21, (u.Team == 0 ? Ui.Mine : Ui.Theirs).Lightened(.4f)));
        if (FlagWords.Note(_b.Now, u, _b.World.T) is { } note) _v.AddChild(Ui.Label(note, 17, Ui.Accent, true));
        if (u.Team == 1 && !Profile.Knows(_b.Sc)) _v.AddChild(Ui.Label(_b.Sc.Id == FightMaker.Id ? "You can read its package once you've finished the fight it comes from, won or lost." : "You can read its package once you've finished this fight, won or lost.", 17, Ui.Dim, true));
        else if (_got == null) _v.AddChild(Ui.Label("This moment can't be explained.", 17, Ui.Dim, true));
        else if (_got.TryGetValue(u.Id, out var th)) Tell(_v, th);
        // Not measured here: new words have no width yet, so they would count as one word to a line. The next frame has them laid out.
    }
    /// <summary>As tall as its words need, standing on the command card.</summary>
    void Fit() { var room = GetViewportRect().Size; const float w = Grid.CardWide, foot = Grid.Edge + Grid.Tall + Grid.Gap; float h = Math.Min(room.Y - foot - 64, _v.GetCombinedMinimumSize().Y + 30); Position = new(room.X - w - Grid.Edge, room.Y - foot - h); Size = new(w, h); Top = Position.Y; }

    /// <summary>A whole explanation as text.</summary>
    public static void Tell(VBoxContainer v, Thinking th)
    {
        v.AddChild(Ui.Label(th.Doing, 18, Ui.Accent, true)); if (th.TargetIs != "" && th.Follow >= 0) v.AddChild(Ui.Label($"Aiming at the {th.TargetIs}.", 17, null, true)); if (th.Package is not { } p) return; v.AddChild(Ui.Label(p.Name, 17, Ui.Dim));
        foreach (var part in new[] { Part.Reflexes, Part.Attack, Part.LeftAlone })
        {
            if (p[part].Count == 0 || (part != Part.Reflexes && part != th.Reading)) continue; v.AddChild(new HSeparator()); v.AddChild(Ui.Label(part == Part.Attack && th.AloneWithin > 0 ? "Left alone, the same as Attack" : RuleGuide.PartTitle(part), 19));
            for (int i = 0; i < p[part].Count; i++)
            {
                var r = p[part][i]; var t = th[part][i]; bool hot = t.Verdict is Verdict.Followed or Verdict.Picked; v.AddChild(Ui.Label($"{i + 1}. {RuleText.Describe(p[part], i)}", 17, t.Verdict == Verdict.Off ? Ui.Dim : hot ? Ui.Accent : Ui.Text, true));
                foreach (var row in Rows(r, t)) v.AddChild(row); if (t.Why != "" && t.Verdict != Verdict.NotReached) v.AddChild(Ui.Label("     " + t.Why, 16, Tint(t.Verdict), true));
            }
        }
    }

    public static Color Tint(Verdict v) => v switch { Verdict.Followed or Verdict.Picked => Ui.Accent, Verdict.NothingToDo => Ui.Text, _ => Ui.Dim };
    /// <summary>One line for each condition of a rule: a tick or a cross, and the value it looked at.</summary>
    public static IEnumerable<Control> Rows(Rule r, RuleTruth t)
    {
        var needs = RuleText.Needs(r); int all = r.When.Count + needs.Length; bool many = all - r.When.Count(c => c.Kind == Cond.Always) > 1;
        for (int i = 0; i < t.Conds.Length && i < all; i++)
        {
            if (i < r.When.Count && r.When[i].Kind == Cond.Always) continue; string says = i < r.When.Count ? RuleText.Describe(r.When[i]) : RuleText.Describe(r, needs[i - r.When.Count]); var c = t.Conds[i]; var tint = c.Holds ? Ui.Good : Ui.Bad; var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; row.AddThemeConstantOverride("separation", 6);
            var mark = new Control { CustomMinimumSize = new(20, 20), SizeFlagsVertical = SizeFlags.ShrinkBegin, MouseFilter = MouseFilterEnum.Ignore }; mark.Draw += () => IconBtn.Paint(mark, c.Holds ? Glyph.Tick : Glyph.Cross, new(10, 12), 6, tint); row.AddChild(mark);
            row.AddChild(Ui.Label($"{(many ? says + ": " : c.Holds ? "Yes, " : "No, ")}{c.Now}", 16, tint, true).Fill()); ((Control)row.GetChild(1)).CustomMinimumSize = new(280, 0); yield return row;
        }
    }
}

using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>The lab's front page: drills, campaign fights, or a matchup of your own.</summary>
public partial class LabHome : Control
{
    public override void _Ready()
    {
        this.Full(); Theme = Ui.Theme; AddChild(new ColorRect { Color = Ui.Ink }.Full()); var pad = new MarginContainer(); foreach (var s in new[] { "left", "right" }) pad.AddThemeConstantOverride("margin_" + s, 60); pad.AddThemeConstantOverride("margin_top", 34); pad.AddThemeConstantOverride("margin_bottom", 34); AddChild(pad.Full());
        var page = new VBoxContainer(); page.AddThemeConstantOverride("separation", 18); pad.AddChild(page);
        var words = new VBoxContainer().Fill(); words.AddThemeConstantOverride("separation", 0); page.AddChild(new HBoxContainer().With(words.With(Ui.Label("Lab", 46), Ui.Label("Try a package, see what each unit did and why, change one rule, and see the difference.", 20, Ui.Dim)), Top("Packages (F4)", () => PackagesScreen.Toggle()), Top("Tuning (F10)", () => TuningPanel.Toggle()), Top("Main menu", Main.I.ShowMenu)));
        var cols = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill }; cols.AddThemeConstantOverride("separation", 40); page.AddChild(cols);
        var left = new VBoxContainer { SizeFlagsStretchRatio = 2.35f }.Fill(); left.AddThemeConstantOverride("separation", 12); cols.AddChild(left); int done = Drills.All.Count(d => Profile.I.DrillsDone.Contains(d.Id)); left.AddChild(Head("Drills", $"One idea each. You start with a package that isn't good enough, and fix it. {done} of {Drills.All.Count} done."));
        var all = new VBoxContainer(); all.AddThemeConstantOverride("separation", 10); var room = new MarginContainer().Fill(); room.AddThemeConstantOverride("margin_right", 12); left.AddChild(new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }.With(room.With(all.Fill())));
        for (int c = 0, i = 0; i < Drills.All.Count; c++)
        {
            var (title, note, ids) = c < Drills.Chapters.Length ? Drills.Chapters[c] : ("More", "", Drills.All.Skip(i).Select(d => d.Id).ToArray()); var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 12); var sub = Ui.Label(note, 17, Ui.Dim); sub.SizeFlagsVertical = SizeFlags.ShrinkEnd; if (c > 0) all.AddChild(new Control { CustomMinimumSize = new(0, 8) }); all.AddChild(row.With(Ui.Label(title, 22), sub));
            var grid = new GridContainer { Columns = 2 }; grid.AddThemeConstantOverride("h_separation", 12); grid.AddThemeConstantOverride("v_separation", 12); all.AddChild(grid.Fill()); while (i < Drills.All.Count && ids.Contains(Drills.All[i].Id)) grid.AddChild(DrillCard(i, Drills.All[i++])); if (grid.GetChildCount() == 1) grid.AddChild(new Control().Fill());
        }
        var right = new VBoxContainer().Fill(); right.AddThemeConstantOverride("separation", 12); cols.AddChild(right); right.AddChild(Head("Your own matchup", "Any units, any packages, on either side.")); right.AddChild(Ui.Btn("Set up a matchup", () => MatchupCard.Open(this), 20));
        right.AddChild(new Control { CustomMinimumSize = new(0, 10) }); right.AddChild(Head("Campaign fights", "Your units go in with packages only. Enemy packages can be read once you've finished the fight.")); var list = new VBoxContainer().Fill(); list.AddThemeConstantOverride("separation", 6); var inner = new MarginContainer().Fill(); inner.AddThemeConstantOverride("margin_right", 12); right.AddChild(new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }.With(inner.With(list)));
        void Fights(IReadOnlyList<Scenario> all) { for (int i = 0; i < all.Count; i++) { var s = all[i]; var b = Ui.Btn($"{i + 1}.  {s.Title}{(Profile.I.Won.Contains(s.Id) ? "   won" : Profile.I.LostTo.Contains(s.Id) ? "   lost so far" : "")}", () => Main.I.Show(LabScreen.ForCampaign(s)), 19); b.Alignment = HorizontalAlignment.Left; list.AddChild(b); } }
        Fights(Campaign.All); var harder = Skin.Cap("Harder fights"); harder.CustomMinimumSize = new(0, 38); harder.VerticalAlignment = VerticalAlignment.Bottom; list.AddChild(harder); Fights(Challenges.All);
    }
    static Button Top(string s, Action a) { var b = Ui.Btn(s, a, 18); b.SizeFlagsVertical = SizeFlags.ShrinkCenter; return b; }
    static Control Head(string t, string sub) { var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 0); return v.With(Ui.Label(t, 26), Ui.Label(sub, 18, Ui.Dim, true)); }

    static Button DrillCard(int i, Drill d)
    {
        var b = new Button { FocusMode = FocusModeEnum.None, SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new(0, 172) }.Fill(); b.SetMeta("says", d.Title); b.Pressed += () => { Sfx.Play("click"); Main.I.Show(new LabScreen(d)); }; b.AddThemeStyleboxOverride("normal", Ui.Box(Ui.Panel, 4, 6, Ui.Line)); b.AddThemeStyleboxOverride("hover", Ui.Box(Ui.Raised, 4, 6, Ui.Accent));
        var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; v.AddThemeConstantOverride("separation", 4); b.AddChild(v.Full()); v.OffsetLeft = 18; v.OffsetRight = -18; v.OffsetTop = 14; v.OffsetBottom = -12; int best = Profile.I.DrillBest.GetValueOrDefault(d.Id); bool done = Profile.I.DrillsDone.Contains(d.Id);
        // Who is in it, at a glance.
        var who = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; who.AddThemeConstantOverride("separation", 4); foreach (int team in new[] { 0, 1 }) { if (team == 1) { var vs = Ui.Label("v", 16, Ui.Quiet); vs.SizeFlagsVertical = SizeFlags.ShrinkCenter; who.AddChild(vs); } foreach (var k in d.Scenario.Squads.Where(q => q.Team == team).Select(q => q.Kind).Distinct()) who.AddChild(Ui.Portrait(k, team, 36)); }
        var head = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; var name = Ui.Label($"{i + 1}.  {d.Title}", 21).Fill(); name.SizeFlagsVertical = SizeFlags.ShrinkCenter; name.ClipText = true; name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; head.With(name, who);
        v.With(head, Ui.Label(d.Idea, 17, Ui.Dim, true), new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore }, Ui.Label(!done ? "Goal: " + LabScreen.GoalText(d) : best >= Drills.Sturdy * 100 ? $"Dependable: {best} of 100 varied runs{(Profile.I.DrillRules.TryGetValue(d.Id, out int rules) ? $", with {rules} rules" : "")}" : $"Done. Only {best} of 100 varied runs so far, aim for {Drills.Sturdy * 100:0}", 17, done ? best >= Drills.Sturdy * 100 ? Ui.Good : Ui.Accent : Ui.Text, true)); return b;
    }
}

/// <summary>Setting up a matchup: who, how many, with which package, where, and what each side is told.</summary>
public static class MatchupCard
{
    public static void Open(Node host) { var x = Matchup.FromJson(Profile.I.Matchup); var m = new Modal("Set up a matchup", null, 1240); var body = new VBoxContainer(); body.AddThemeConstantOverride("separation", 16); m.Body.AddChild(body); Fill(m, body, x); m.On(host); }

    static void Fill(Modal m, VBoxContainer body, Matchup x)
    {
        void Again() { Profile.I.Matchup = x.ToJson(); body.Clear(); Fill(m, body, x); }
        var sides = new HBoxContainer(); sides.AddThemeConstantOverride("separation", 30); body.AddChild(sides);
        foreach (var (name, tint, list, ours) in new[] { ("Your side", Ui.Mine, x.Ours, true), ("Their side", Ui.Theirs, x.Theirs, false) })
        {
            var v = new VBoxContainer { CustomMinimumSize = new(0, 330) }.Fill(); sides.AddChild(v); v.AddChild(Ui.Label(name, 24, tint.Lightened(.3f)));
            foreach (var e in list.ToList())
            {
                var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 8); var kind = Ui.Btn(e.Kind.ToString(), () => Kinds(m, e.Kind, k => { e.Kind = k; Again(); })); kind.CustomMinimumSize = new(146, 0); row.AddChild(Ui.Portrait(e.Kind, ours ? 0 : 1, 44)); var n = new NumberChip(e.Count, 1, Matchup.MaxCount, 1, "", 110); n.Moved += (c, _) => e.Count = (int)c;
                var pkg = Ui.Btn(e.Package?.Name ?? "No package", () => PackagePicker.Open(m, $"Package for {RuleText.TypeNames(e.Kind)}", null, e.Package, p => { e.Package = p; Again(); })).Fill(); pkg.ClipText = true; row.With(n, kind, pkg, new IconBtn(Glyph.Trash, "Remove this squad", () => { list.Remove(e); Again(); }) { Disabled = list.Count == 1 }); v.AddChild(row);
            }
            if (list.Count < Matchup.MaxSquads) v.AddChild(Ui.Btn("+ Add a squad", () => { list.Add(new() { Kind = ours ? UnitKind.Rifle : UnitKind.Brawler, Count = 5 }); Again(); }));
            v.AddChild(new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill }); var flag = ours ? x.OurFlag : x.TheirFlag; v.AddChild(Pair("Captain", Enum.GetValues<Flag>().Select(f => (f == Flag.None ? "None" : Flags.Name(f), flag == f, (Action)(() => { if (ours) x.OurFlag = f; else x.TheirFlag = f; Again(); }))).ToArray())); if (flag != Flag.None) v.AddChild(Ui.Label(Flags.Says(flag, ours), 17, Ui.Dim)); var now = ours ? x.OurOrder : x.TheirOrder; v.AddChild(Pair("Told to", [("Attack", now == LabOrder.Attack, () => { if (ours) x.OurOrder = LabOrder.Attack; else x.TheirOrder = LabOrder.Attack; Again(); }), ("Stay where they are", now == LabOrder.LeftAlone, () => { if (ours) x.OurOrder = LabOrder.LeftAlone; else x.TheirOrder = LabOrder.LeftAlone; Again(); })]));
        }
        body.AddChild(Ui.Label("Ground", 24)); var maps = new HBoxContainer(); maps.AddThemeConstantOverride("separation", 14); body.AddChild(maps); foreach (var g in Enum.GetValues<Ground>()) maps.AddChild(Map(g, x.Ground == g, () => { x.Ground = g; Again(); }));
        bool still = x.OurOrder == LabOrder.LeftAlone && x.TheirOrder == LabOrder.LeftAlone; var go = Ui.Btn("Run it", () => { Profile.I.Matchup = x.ToJson(); Profile.Save(); m.Close(); Main.I.Show(new LabScreen(Linked(x))); }, 24); go.Disabled = still; body.AddChild(new HBoxContainer().With(go, Ui.Label(still ? "Somebody has to attack." : "", 18, Ui.Bad)));
    }
    /// <summary>Points saved packages back at the player's own, so edits in the lab reach them.</summary>
    static LabFight Linked(Matchup x) { foreach (var e in x.Ours.Concat(x.Theirs)) if (e.Package is { } p && Profile.Mine.Find(q => q.Name == p.Name) is { } mine) e.Package = mine; return x.Build(); }

    public static Control Pair(string? label, (string S, bool On, Action Go)[] opts)
    {
        var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", 4); if (label != null) h.AddChild(Ui.Label(label, 18, Ui.Dim)); foreach (var (s, on, go) in opts) { var b = Ui.Btn(s, go, 17); if (on) Skin.On(b); h.AddChild(b); } return h;
    }
    static void Kinds(Node host, UnitKind now, Action<UnitKind> got)
    {
        var m = new Modal("Which kind of unit?", null, 980); var g = new GridContainer { Columns = 2 }; g.AddThemeConstantOverride("h_separation", 10); m.Body.AddChild(g);
        foreach (var (k, s) in new[] { (UnitKind.Rifle, "Shoots from range. Reloads slowly until it moves."), (UnitKind.Brawler, "Tough, up close. Hits harder when the target is attacked from several sides."), (UnitKind.Lobber, "Lobs slow shells that hit everyone where they land."), (UnitKind.Runner, "Fast and fragile."), (UnitKind.Shieldbearer, "Its shield stops most of what hits it from the front."), (UnitKind.Decoy, "Harmless. Rules mistake it for a badly hurt lobber."), (UnitKind.Keg, "Blows up when it touches an enemy or is shot down, and hurts both sides."), (UnitKind.Harpooner, "Throws a hook that drags the first enemy it hits back to it."), (UnitKind.Medic, "Mends one friend at a time, faster the longer it stays with them."), (UnitKind.Jammer, "Raises a field that switches off every package inside it, on both sides.") }) { var b = Modal.Choice(k.ToString(), s, () => { m.Close(); got(k); }, k == now, null, k).Fill(); g.AddChild(b); } m.On(host);
    }
    static Control Map(Ground g, bool on, Action a)
    {
        var (w, h, walls) = Matchup.Layout(g); var b = new Button { CustomMinimumSize = new(250, 170), FocusMode = Control.FocusModeEnum.None }; b.SetMeta("says", Matchup.GroundName(g)); b.AddThemeStyleboxOverride("normal", Ui.Box(on ? Ui.Lit : Ui.Raised, 4, 5, on ? Ui.Accent : Ui.Line)); b.Pressed += () => { Sfx.Play("click"); a(); };
        b.Draw += () =>
        {
            float k = 120f / 32, x0 = (b.Size.X - w * k) / 2, y0 = 10 + (120 - h * k) / 2; b.DrawRect(new(x0, y0, w * k, h * k), new("5d6349")); foreach (var q in walls) b.DrawRect(new(x0 + q.X * k, y0 + q.Y * k, q.W * k, q.H * k), new("37352f")); float f = (g == Ground.Small ? 7 : 11) * k; b.DrawCircle(new(x0 + f, y0 + h * k / 2), 7, Ui.Mine); b.DrawCircle(new(x0 + w * k - f, y0 + h * k / 2), 7, Ui.Theirs);
            b.DrawString(ThemeDB.FallbackFont, new(0, b.Size.Y - 14), Matchup.GroundName(g), HorizontalAlignment.Center, b.Size.X, 18, on ? Ui.Accent : Ui.Text);
        }; return b;
    }
}

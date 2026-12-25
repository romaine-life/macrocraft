using Godot; using Macrocraft.Sim; using System.Threading.Tasks;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

// The right side: one card about whatever is picked, what the game thinks of the fight, and the way in.
public partial class MakerScreen
{
    readonly VBoxContainer _card = new(), _judge = new(); Label _verdict = null!, _tell = null!; Button _ask = null!, _mend = null!; Control _tellBox = null!, _bar = null!, _upper = null!, _lower = null!; bool _tight; ulong _toldAt; Label? _count;
    CancellationTokenSource? _stop; Task<Ruling>? _job; FightJudge? _judging;

    void BuildRight()
    {
        var p = _upper = Plate(16); p.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight); p.OffsetLeft = -Card - Edge; p.OffsetRight = -Edge; p.OffsetTop = Bar + Edge; _card.AddThemeConstantOverride("separation", 10); p.AddChild(_card);
        var go = MenuParts.Go(Play, Card, 84, () => FightMaker.Missing(D.Now) is null ? ("Play", "Space", true, 0) : ("Play", "Both sides need fighters first", false, 0)); AddChild(go); go.SetMeta("says", "Play"); go.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight); go.OffsetLeft = -Card - Edge; go.OffsetRight = -Edge; go.OffsetTop = -84 - Edge; go.OffsetBottom = -Edge; _plates.Add(go);
        var j = _lower = Plate(16); j.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight); j.GrowVertical = GrowDirection.Begin; j.OffsetLeft = -Card - Edge; j.OffsetRight = -Edge; j.OffsetBottom = -84 - Edge * 2; j.OffsetTop = j.OffsetBottom; _judge.AddThemeConstantOverride("separation", 8); j.AddChild(_judge);
        _ask = MenuParts.Plate("Is it fair?", Judge, Card - 32, 46, "The game plays your fight many times and tells you how it went.").B; _ask.Draw += () => { _ask.DrawString(ThemeDB.FallbackFont, new(0, 30), _job != null ? "Playing it..." : "Is it fair?", HorizontalAlignment.Center, _ask.Size.X, 20, Ui.Text); MenuParts.Cap(_ask, new(_ask.Size.X - 14, 23), "F", Ui.Dim); };
        _judge.With(_ask, _bar = new Control { CustomMinimumSize = new(0, 3), MouseFilter = MouseFilterEnum.Ignore }, _verdict = Ui.Label("", 19, null, true), _mend = Ui.Btn("", Mend, 19)); _verdict.CustomMinimumSize = new(Card - 32, 0); _bar.Draw += () => { if (_judging is { } x && _job != null) { _bar.DrawRect(new(0, 0, _bar.Size.X, 3), Ui.Inset); _bar.DrawRect(new(0, 0, _bar.Size.X * x.Done, 3), Ui.Good); } };
        // One quiet line in the middle for what just happened, or for what there is to do.
        var box = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore }; box.AddThemeStyleboxOverride("panel", Ui.Box(new(.03f, .04f, .05f, .8f), 10, 2)); AddChild(box); box.AddChild(_tell = Ui.Label("", 18)); _tellBox = box; Verdict();
    }

    /// <summary>Says something for a few seconds. The rest of the time the line tells what can be done with what is picked.</summary>
    public void Tell(string s) { _tell.Text = s; _tell.AddThemeColorOverride("font_color", Colors.White); _toldAt = Time.GetTicksMsec(); }
    string Tip() => _about != "" && _hand == null ? _about : _hand is { } h ? h.What is What.Wall or What.Gate ? $"Draw the {(h.What == What.Wall ? "wall" : "gate")} from corner to corner, or click once." : "Click where it should stand. With Shift you can place several." :
        D.On.What switch { What.Squad => D.Now.Squads[D.On.At] is { Attack: not null } ? "Drag the tip of the arrow to send them somewhere else." : D.Now.Squads[D.On.At] is { Team: 1, March: not null } ? "Drag the small square to where they get away." : "Drag them where they should start.", What.Several => "Drag one of them, and they all move. The arrow keys, + and - work on all of them too.", What.Wall or What.Gate => "Drag a corner to change its size.", What.Ring => "Drag the small square to change its size.", _ => D.Now.Squads.Count == 0 ? "Drag units from the left onto the table." : D.Now.Squads.Count > 4 ? "Click anything to change it. Draw a box round several squads to move them together." : "Drag units from the left onto the table. Click anything to change it." };
    void Lines()
    {
        // The fullest card and a long verdict want the same place. Then the lines of the card move closer together.
        float free = _lower.Position.Y - _upper.Position.Y - _upper.Size.Y; if (_tight ? free > 110 : free < Edge) { _tight = !_tight; _card.AddThemeConstantOverride("separation", _tight ? 6 : 10); }
        if (Time.GetTicksMsec() - _toldAt > 4500) { _tell.Text = Tip(); _tell.AddThemeColorOverride("font_color", new("b4c0c9")); } var z = _tellBox.GetCombinedMinimumSize(); _tellBox.Size = z; _tellBox.Position = new(Between.GetCenter().X - z.X / 2, Size.Y - z.Y - Edge * 2 - MakerClock.Tall);
    }

    // ------------------------------------------------------------------ is it fair?

    void Judge()
    {
        if (_job != null) { StopJudging(); return; } if (FightMaker.Missing(D.Now) is { } no) { Tell(no); return; } D.Said = null; _stop = new(); var j = _judging = new FightJudge(D.Now, Profile.Tuning, _stop.Token); _job = Task.Run(j.Rule); Verdict();
    }
    /// <param name="wait">The screen is going away, perhaps with the whole game. Then nothing of ours may still be at work.</param>
    void StopJudging(bool wait = false)
    {
        if (_job is { } job) { _stop!.Cancel(); _job = null; _judging = null; if (wait) try { job.Wait(900); } catch (AggregateException) { } else job.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted); } if (_verdict != null) Verdict();
    }
    void Judging()
    {
        Lines(); if (_job == null) return; _bar.QueueRedraw(); if (!_job.IsCompleted) return; if (_job.IsCompletedSuccessfully) { D.Said = _job.Result; Sfx.Play("package", .5f); } else if (_job.Exception?.GetBaseException() is not OperationCanceledException and { } wrong) GD.PushError("The judge gave up: " + wrong); _job = null; _judging = null; Verdict();
    }
    void Verdict()
    {
        var r = D.Said; _verdict.Visible = r != null; _bar.Visible = _job != null; _mend.Visible = r?.Better != null; if (r != null) { _verdict.Text = r.Says; _verdict.AddThemeColorOverride("font_color", r.Fit == Fit.Right ? Ui.Good.Lightened(.25f) : Ui.Text); _mend.Text = r.Does; } _ask.QueueRedraw();
    }
    /// <summary>Does what the game proposed, and asks it again.</summary>
    void Mend() { if (D.Said?.Better is not { } b) return; D.Mark(); string name = D.Now.Title; D.Now = FightMaker.Copy(b); D.Now.Title = name; Changed(); Show_(); Judge(); }

    // ------------------------------------------------------------------ the card

    static HBoxContainer Row(string label, params Control[] c)
    {
        var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", 8); if (label != "") { var l = Ui.Label(label, 18, new("b4c0c9")); l.CustomMinimumSize = new(122, 34); l.VerticalAlignment = VerticalAlignment.Center; h.AddChild(l); } foreach (var x in c) h.AddChild(x); return h;
    }
    static Label Note(string s) => Ui.Label(s, 17, new("b4c0c9"), true);
    NumberChip Chip(float now, float min, float max, float step, string unit, string key, Action<float> set, float wide = 0) { var c = new NumberChip(now, min, max, step, unit, wide > 0 ? wide : Card - 32 - 130); c.Moved += (v, done) => { D.Mark(key); set(v); Changed(false); }; return c; }
    Button Choice(string s, bool on, Action go, string? tip = null, Texture2D? icon = null) { var b = Ui.Btn(s, () => { if (on) return; D.Mark(); go(); Changed(); }, 17, tip).Fill(); if (icon != null) { b.Icon = icon; b.ExpandIcon = true; b.AddThemeConstantOverride("icon_max_width", 30); } if (on) Skin.On(b); return b; }
    static Control Head(Control? pic, string over, Color tint, Control title, params Control[] keys) { var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", 12); if (pic != null) h.AddChild(pic); var v = new VBoxContainer().Fill(); v.AddThemeConstantOverride("separation", 0); v.SizeFlagsVertical = SizeFlags.ShrinkCenter; h.AddChild(v.With(MenuParts.Small(over, tint, 15), title)); foreach (var k in keys) h.AddChild(k); return h; }
    Control Twice() => new IconBtn(Glyph.Copy, "One more like it (Ctrl+D), or drag it with Ctrl held", Double, 38); Control Bin() => new IconBtn(Glyph.Trash, "Take it away (Delete)", () => Remove(), 38);

    void BuildCard()
    {
        _card.Clear(); _count = null; switch (D.On.What) { case What.Squad: SquadCard(D.On.At); break; case What.Several: SeveralCard(); break; case What.Wall: _card.With(Head(null, "On the table", Ui.Accent, Ui.Label("Wall", 26), Twice(), Bin()), Note("Nobody walks or shoots through it. Shells fly over.")); break; case What.Gate: GateCard(); break; case What.Ring: RingCard(); break; default: TableCard(); break; }
    }

    static string Words(Squad q) => $"{q.Count} {(q.Count == 1 ? RuleText.TypeNoun(q.Kind) : q.Porter ? D.Now.Many : RuleText.TypeNames(q.Kind))}";
    void SquadCard(int i)
    {
        var q = D.Now.Squads[i]; bool ours = q.Team == 0, soldier = q.Kind.IsSoldier(); void Set(Func<Squad, Squad> f) { if (i < D.Now.Squads.Count) D.Now.Squads[i] = f(D.Now.Squads[i]); }
        var face = Ui.Portrait(q.Kind, q.Team, 58); if (soldier) { face.MouseFilter = MouseFilterEnum.Stop; face.MouseDefaultCursorShape = CursorShape.PointingHand; face.TooltipText = "Look them up in the field guide"; face.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) GuideScreen.Open(q.Kind); }; }
        _card.AddChild(Head(face, ours ? "Yours" : "Theirs", (ours ? Ui.Mine : Ui.Theirs).Lightened(.35f), _count = Ui.Label(Words(q), 26), Twice(), Bin()));
        if (soldier || q.Kind == UnitKind.Worker) { _card.AddChild(Row("How many", Chip(q.Count, 1, Room(q.Count), 1, "", "count" + i, v => { Set(x => x with { Count = (int)v }); if (_count != null) _count.Text = Words(D.Now.Squads[i]); }))); _card.AddChild(Row("Side by side", Chip(q.PerRow, 1, Math.Max(15, q.PerRow), 1, "", "row" + i, v => Set(x => x with { PerRow = (int)v })))); }
        if (soldier)
        {
            // The chooser shows the package that is on now, rules and all. For one the player may not read yet it gets a blank in its place.
            bool secret = q.Package is { } hidden && Secret(hidden); var now = secret ? new Package { Name = "Not known yet", Note = "Finish the fight it comes from, won or lost, and you can read it." } : q.Package; var b = Ui.Btn(q.Package == null ? ours ? "None: you decide" : "None" : secret ? "Not known yet" : q.Package.Name, () => PackagePicker.Open(this, $"Package for {(ours ? "your" : "their")} {RuleText.TypeNames(q.Kind)}", ours ? "They start with it. You can still switch them in the fight." : null, now, p => { if (secret && p == now) return; D.Mark(); Set(x => x with { Package = p?.Clone() }); Changed(); }, HereToo(q)), 18, secret ? "Finish the fight it comes from, won or lost, and you can read it." : q.Package == null ? "Choose a package" : PackagePicker.Text(q.Package)).Fitted().Fill(); _card.AddChild(Row(ours ? "Starts with" : "Package", b));
            _card.With(Skin.Cap("Captain"), Captains(q.Team, f => q.Captain == f, f => Set(x => x with { Captain = f, Band = 0 })));
            if (q.Captain is Flag.Hound or Flag.Ram) _card.AddChild(Row("His flag", Choice("Stays", !q.Turns, () => Set(x => x with { Turns = false }), "He waits for the same thing all through the fight."), Choice("Changes", q.Turns, () => Set(x => x with { Turns = true }), "After every charge, or a while without one, the other flag goes up.")));
            if (q.Captain != Flag.None) _card.AddChild(Note(Flags.Says(q.Captain, ours))); else if (q.Band > 0 && D.Now.Squads.Find(x => x.Team == q.Team && x.Band == q.Band && x.Captain != Flag.None) is { } led) _card.AddChild(Note($"They follow the captain of the {Words(led)}."));
        }
        _card.AddChild(new Hairline(Ui.Line, 7)); _card.AddChild(Row("Comes after", Chip(q.At, 0, Math.Max(120, q.At), 1, " s", "at" + i, v => Set(x => x with { At = v }))));
        if (soldier && !ours) _card.AddChild(Row("", Choice("Attacks", q.Attack != null, () => FightMaker.Send(D.Now, i, Errand.Attack), "They go where the arrow points and fight on the way."), Choice("Stays put", q.Attack == null && q.March == null, () => FightMaker.Send(D.Now, i, Errand.Stay), "They wait until somebody comes into view."), Choice("Escapes", q.March != null, () => FightMaker.Send(D.Now, i, Errand.Escape), "They run to the end of the arrow and are gone. Stop them on the way.")));
        if (!ours && q.March != null && D.Now.Gates.Length == 0) _card.AddChild(GetAway());
        if (!ours && (q.Attack != null || q.March != null)) _card.AddChild(Row("Then waits", Chip(q.Delay, 0, Math.Max(60, q.Delay), .5f, " s", "delay" + i, v => Set(x => x with { Delay = v }))));
        if (ours && soldier) _card.AddChild(Row("Key", Chip(q.Group, 0, 9, 1, "", "key" + i, v => Set(x => x with { Group = (int)v }))));
    }
    /// <summary>The captains to choose from. One who blows his horn when he is told to is for your side only: nobody over there would tell him.</summary>
    GridContainer Captains(int team, Func<Flag, bool> on, Action<Flag> set)
    {
        var all = Enum.GetValues<Flag>().Where(f => f != Flag.Own || team == 0 || on(f)).OrderBy(f => f == Flag.None ? 0 : f == Flag.Own ? 1 : 2).ToList(); var g = new GridContainer { Columns = all.Count > 3 ? 2 : 3 }; g.AddThemeConstantOverride("h_separation", 6); g.AddThemeConstantOverride("v_separation", 6);
        foreach (var f in all) g.AddChild(Choice(f == Flag.None ? "None" : Flags.Name(f), on(f), () => set(f), f == Flag.None ? "Nobody leads them." : Flags.Says(f, team == 0), f == Flag.None ? null : FlagArt.Icon(f, team))); return g;
    }
    /// <summary>Several squads at once: when they come, whether they attack, and one captain for all of them.</summary>
    void SeveralCard()
    {
        var all = D.Many.Select(i => D.Now.Squads[i]).ToList(); int team = all.All(q => q.Team == 0) ? 0 : all.All(q => q.Team == 1) ? 1 : -1; bool soldiers = all.All(q => q.Kind.IsSoldier()); void Each(Func<Squad, Squad> f) { foreach (int i in D.Many) if (i < D.Now.Squads.Count) D.Now.Squads[i] = f(D.Now.Squads[i]); }
        _card.AddChild(Head(null, team switch { 0 => "Yours", 1 => "Theirs", _ => "Both sides" }, team < 0 ? Ui.Accent : (team == 0 ? Ui.Mine : Ui.Theirs).Lightened(.35f), Ui.Label($"{all.Count} squads, {all.Sum(q => q.Count)} units", 24), Twice(), Bin())); var faces = new HFlowContainer(); foreach (var (kind, side) in all.Select(q => (q.Kind, q.Team)).Distinct()) faces.AddChild(Ui.Portrait(kind, side, 44)); _card.AddChild(faces);
        if (team >= 0 && soldiers)
        {
            // One of them carries the flag for everybody, so all of them charge together.
            int band = all.Select(q => q.Band).Distinct().Count() == 1 ? all[0].Band : 0; var now = band == 0 ? Flag.None : all.Select(q => q.Captain).FirstOrDefault(f => f != Flag.None);
            _card.With(Skin.Cap("One captain for all"), Captains(team, f => f == now && (f != Flag.None || all.All(q => q.Captain == Flag.None && q.Band == 0)), f => { int free = f == Flag.None ? 0 : D.Now.Squads.Max(q => q.Band) + 1, lead = D.Many.MaxBy(i => D.Now.Squads[i].Count); foreach (int i in D.Many) D.Now.Squads[i] = D.Now.Squads[i] with { Band = free, Captain = i == lead ? f : Flag.None }; }));
        }
        _card.AddChild(new Hairline(Ui.Line, 7)); float first = all.Min(q => q.At); _card.AddChild(Row("Come after", Chip(first, 0, Math.Max(120, first), 1, " s", "together", v => Each(q => q with { At = v }))));
        void All(Errand e) { foreach (int i in D.Many.ToList()) FightMaker.Send(D.Now, i, e); }
        if (team == 1 && soldiers) _card.AddChild(Row("", Choice("Attack", all.All(q => q.Attack != null), () => All(Errand.Attack), "They go where their arrows point and fight on the way."), Choice("Stay put", all.All(q => q.Attack == null && q.March == null), () => All(Errand.Stay), "They wait until somebody comes into view."), Choice("Escape", all.All(q => q.March != null), () => All(Errand.Escape), "They run to the end of their arrows and are gone. Stop them on the way.")));
    }
    /// <summary>What this fight already uses, as far as the player may read it, and what such a squad usually runs. The rest of the lists is what the player has been handed so far.</summary>
    static IEnumerable<Package> HereToo(Squad? q = null) => (q == null ? [] : new[] { Packages.Usual(q.Kind, q.Team == 1) }).Concat(D.Now.Given).Concat(D.Now.Squads.Select(x => x.Package).OfType<Package>()).DistinctBy(p => p.Name).Where(p => !Secret(p));
    /// <summary>The enemy's package from a fight the player hasn't finished. It can be used here, but not read: finding it out is part of that fight.</summary>
    public static bool Secret(Package p) => p.Name != Packages.Chaser().Name /* The lab shows this one from the start. */ && !Profile.Mine.Any(m => m.Name == p.Name) && PackagePicker.Shipped().All(x => x.Name != p.Name) && Campaign.All.Concat(Challenges.All).Where(s => s.Squads.Any(q => q.Team == 1 && q.Package?.Name == p.Name)).ToList() is { Count: > 0 } from && !from.Any(Profile.Knows);

    HBoxContainer GetAway(Action? then = null) => Row("May get away", Chip(D.Now.LetPast, 0, Math.Max(20, D.Now.LetPast), 1, "", "past", v => { D.Now.LetPast = (int)v; then?.Invoke(); }));
    void GateCard() => _card.With(Head(null, "To keep shut", Ui.Bad.Lightened(.3f), Ui.Label("Gate", 26), Twice(), Bin()), Row("May get past", Chip(D.Now.LetPast, 0, Math.Max(20, D.Now.LetPast), 1, "", "past", v => D.Now.LetPast = (int)v)), Note("One more than that, and the fight is lost. It counts for all gates together."));
    void RingCard()
    {
        var s = D.Now; _card.With(Head(null, "To hold", Ui.Accent, Ui.Label(s.Spots.Length > 1 ? "Moving ring" : "Ring", 26), Twice(), Bin()), Row("Hold it for", Chip(s.HoldFor, 5, Math.Max(120, s.HoldFor), 1, " s", "hold", v => D.Now.HoldFor = v)), Row("Size", Chip(s.SpotSize, 2, 14, .5f, "", "size", v => D.Now.SpotSize = v)));
        if (s.Spots.Length > 1) _card.AddChild(Row("Moves every", Chip(s.SpotEvery, 5, 120, 1, " s", "every", v => D.Now.SpotEvery = v))); _card.AddChild(Note(s.Spots.Length > 1 ? "Half of your units have to stand in it. It goes round in the order of the arrows." : "Half of your units have to stand in it. Add a second one, and the ring moves between them."));
    }

    void TableCard()
    {
        var s = D.Now; _card.AddChild(Head(null, "The fight", Ui.Accent, Ui.Label(Goal(s), 22, null, true)));
        // What wins it. A gate or a ring on the table says so by itself.
        bool still = s.SurviveFor > 0; if (!s.Holds && s.BringHome == 0 && !FightMaker.Escapes(s) && !s.Squads.Any(q => q.Target)) { var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", 6); _card.AddChild(h.With(Choice("Beat them all", !still, () => { D.Now.TimeLimit = MathF.Max(10, D.Now.SurviveFor); D.Now.SurviveFor = 0; }), Choice("Hold out", still, () => { D.Now.SurviveFor = MathF.Min(D.Now.TimeLimit, 120); D.Now.TimeLimit = MathF.Max(240, D.Now.SurviveFor + 30); }))); }
        Label big = (Label)_card.GetChild(0).GetChild(0).GetChild(1); _card.AddChild(Row("Clock", Chip(still ? s.SurviveFor : s.TimeLimit, 10, Math.Max(300, s.TimeLimit), 5, " s", "clock", v => { if (D.Now.SurviveFor > 0) { D.Now.SurviveFor = v; D.Now.TimeLimit = MathF.Max(240, v + 30); } else D.Now.TimeLimit = v; big.Text = Goal(D.Now); })));
        if (FightMaker.Escapes(s) && s.Gates.Length == 0) _card.AddChild(GetAway(() => big.Text = Goal(D.Now)));
        _card.With(new Hairline(Ui.Line, 7), Skin.Cap("Packages on your keys"));
        for (int i = 0; i < Math.Min(s.Given.Count, FightMaker.MostGiven); i++)
        {
            int n = i; var p = s.Given[i]; int key = Profile.KeyOf(s, p); string cap_ = key < 0 ? "" : Keys.Map.Cap("package" + (key + 1)); var b = Ui.Btn(p.Name, () => PackagePicker.Open(this, key < 0 ? $"Package on {Keys.Map.Cap("package" + (HomeKeys.Lent + 1))}, second press" : $"Package on {cap_}", null, p, x => { D.Mark(); if (x == null) D.Now.Given.RemoveAt(n); else { D.Now.Given[n] = x.Clone(); D.Now.Given = D.Now.Given.DistinctBy(g => g.Name).ToList(); } Changed(); }, HereToo()), 18, PackagePicker.Text(p)).Fitted().Fill();
            var cap = new Control { CustomMinimumSize = new(34, 34), MouseFilter = MouseFilterEnum.Ignore }; cap.Draw += () => { if (key >= 0) MenuParts.Cap(cap, new(32, 19), cap_, BattleScreen.SlotTint(key), 17); }; _card.AddChild(Row("", cap, b, new IconBtn(Glyph.Close, "Not this one", () => { D.Mark(); D.Now.Given.RemoveAt(n); Changed(); }, 34)));
        }
        if (s.Given.Count < FightMaker.MostGiven) _card.AddChild(Ui.Btn("+ Add a package", () => PackagePicker.Open(this, "Which package do you hand out?", null, null, x => { if (x == null || D.Now.Given.Any(g => g.Name == x.Name)) return; D.Mark(); D.Now.Given.Add(x.Clone()); Changed(); }, HereToo()), 17));
        var own = new HBoxContainer(); own.AddThemeConstantOverride("separation", 6); _card.AddChild(own.With(Choice("Only these", !s.CanEdit, () => D.Now.CanEdit = false, "Whoever plays it has these and nothing else."), Choice("Any package", s.CanEdit, () => D.Now.CanEdit = true, "Whoever plays it can bring any package they like.")));
        _card.With(new Hairline(Ui.Line, 7), Skin.Cap("Table")); var looks = new HBoxContainer(); looks.AddThemeConstantOverride("separation", 6); foreach (var t in Enum.GetValues<TableTop>()) { var b = Choice(t.ToString(), s.Table == t, () => D.Now.Table = t); foreach (var st in new[] { "normal", "hover", "pressed" }) { var box = (StyleBox)b.GetThemeStylebox(st).Duplicate(); box.ContentMarginLeft = box.ContentMarginRight = 3; b.AddThemeStyleboxOverride(st, box); } looks.AddChild(b); } _card.AddChild(looks);
        NumberChip Size_(float now, float lo, float hi, string unit, Action<float> set) { var c = new NumberChip(now, lo, hi, 2, unit, (Card - 40) / 2); Scenario? from = null; c.Moved += (v, done) => { D.Mark("size"); from ??= D.Now; D.Now = FightMaker.Copy(from); set(v); D.Now = FightMaker.Tidy(D.Now); if (done) from = null; Changed(done); }; return c; } // Every value starts from the fight as it was, so that nothing is lost on the way there and back. Undo, or a click on something else, makes this number anew.
        _card.AddChild(Row("", Size_(s.Width, FightMaker.MinWidth, FightMaker.MaxWidth, " wide", v => D.Now.Width = v), Size_(s.Height, FightMaker.MinHeight, FightMaker.MaxHeight, " deep", v => D.Now.Height = v)));
    }
    /// <summary>What it takes to win, in one sentence.</summary>
    public static string Goal(Scenario s) => s.Holds ? $"Hold the ring for {Hud.Clock(s.HoldFor)}. There are {Hud.Clock(s.TimeLimit)} to do it in." : s.BringHome > 0 ? $"Walk the {s.One} home." : s.Gates.Length > 0 ? MenuText.Goal(s) : FightMaker.Escapes(s) ? $"Stop the {s.Many}. {(s.LetPast == 0 ? "Nobody" : $"No more than {MenuText.Number(s.LetPast)}")} may get away." : s.Squads.Any(q => q.Target) ? $"Destroy the {s.One} within {Hud.Clock(s.TimeLimit)}." : s.SurviveFor > 0 ? $"Hold out for {Hud.Clock(s.SurviveFor)}{(s.Squads.Find(q => q.Protect) is { } keep ? $" and keep your {RuleText.TypeNoun(keep.Kind)}" : "")}." : $"Beat them all within {Hud.Clock(s.TimeLimit)}.";
}

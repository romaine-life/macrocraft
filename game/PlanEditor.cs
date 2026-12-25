using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Shows a build plan as numbered sentences whose words are the controls, like the package editor.</summary>
public partial class PlanEditor : VBoxContainer
{
    public BuildPlan? P { get; private set; } public event Action? Changed; public event Action<BuildPlan>? Copied, Deleted;
    readonly VBoxContainer _head = new(), _lines = new(); readonly HFlowContainer _add = new(); ScrollContainer _scroll = null!; readonly List<Control> _cards = new(); readonly List<string> _undo = new(); string _last = "";
    /// <summary>Set when a fight with a table to point at is underneath.</summary>
    public Action<PlanLine>? AskSpot;
    public static readonly Color Tint = new("f2c14e"), NoCost = new("6fc7d6");
    static bool Owned(BuildPlan p) => Profile.Plans.Contains(p);

    public override void _Ready()
    {
        this.AddThemeConstantOverride("separation", 10); AddChild(_head); _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = SizeFlags.ExpandFill }; AddChild(_scroll.Fill());
        var pad = new MarginContainer().Fill(); pad.AddThemeConstantOverride("margin_right", 12); AddChild(_add); _scroll.AddChild(pad.With(_lines.Fill())); _lines.AddThemeConstantOverride("separation", 6); Rebuild();
    }
    IconBtn? _undoBtn;
    public void Show(BuildPlan? p) { P = p; _undo.Clear(); _last = p?.ToJson() ?? ""; if (IsInsideTree()) { Rebuild(); _scroll.ScrollVertical = 0; } }

    void Edit(Action<BuildPlan> change, bool done = true, bool rebuild = true)
    {
        if (P == null) return; if (!Owned(P)) { P = Copy(P); _last = P.ToJson(); change(P); Copied?.Invoke(P); rebuild = true; } else change(P);
        if (done) { string now = P.ToJson(); if (now != _last) { _undo.Add(_last); _last = now; if (IsInstanceValid(_undoBtn)) _undoBtn!.Disabled = false; Profile.Save(); Changed?.Invoke(); } } if (rebuild) Rebuild();
    }
    /// <summary>A copy the player owns.</summary>
    public static BuildPlan Copy(BuildPlan p) { var c = p.Clone(); c.Lines.RemoveAll(l => PlanText.IsArmyOrder(l.Do)); c.Name = FreeName(p.Name.StartsWith("My ") ? p.Name : "My " + char.ToLowerInvariant(p.Name[0]) + p.Name[1..]); c.Note = $"Made from {p.Name}."; Profile.Plans.Add(c); Profile.Save(); return c; }
    public static string FreeName(string want, BuildPlan? self = null) { bool Taken(string n) => Profile.Plans.Any(m => m != self && m.Name == n) || Profile.ShippedPlans.Any(m => m.Name == n); if (!Taken(want)) return want; for (int i = 2; ; i++) if (!Taken($"{want} {i}")) return $"{want} {i}"; }
    void Undo() { if (P == null || _undo.Count == 0) return; var was = BuildPlan.FromJson(_undo[^1]); _undo.RemoveAt(_undo.Count - 1); string old = P.Name; if (was.Name != old) P.Name = FreeName(was.Name, P); /* Another plan may have taken the old name since. */ P.Lines = was.Lines; _last = P.ToJson(); if (old != P.Name) Profile.PlanRenamed(old, P.Name); Profile.Save(); Changed?.Invoke(); Rebuild(); }

    void Rebuild()
    {
        _head.Clear(); _lines.Clear(); _add.Clear(); _cards.Clear(); if (P == null) return; bool mine = Owned(P); var row = new HBoxContainer(); _head.AddChild(row);
        if (mine)
        {
            var name = new LineEdit { Text = P.Name, MaxLength = 24, TooltipText = "Rename" }.Fill(); name.AddThemeFontSizeOverride("font_size", 26);
            // The name belongs to the plan it was typed for, even if another one was clicked before pressing Enter.
            var whose = P; void Rename() { string n = name.Text.Trim(); if (n == whose.Name) return; if (n == "") { name.Text = whose.Name; return; } string old = whose.Name; n = FreeName(n, whose); if (ReferenceEquals(whose, P)) Edit(p => p.Name = n, true, false); else whose.Name = n; Profile.PlanRenamed(old, n); name.Text = n; Changed?.Invoke(); }
            name.TextSubmitted += _ => { Rename(); name.ReleaseFocus(); }; name.FocusExited += Rename; row.AddChild(name);
        }
        else row.AddChild(Ui.Label(P.Name, 36).Fill());
        row.AddChild(_undoBtn = new IconBtn(Glyph.Undo, "Undo", Undo, 38) { Disabled = _undo.Count == 0 }); row.AddChild(new IconBtn(Glyph.Copy, "Make a copy of this plan", () => { P = Copy(P!); _last = P.ToJson(); _undo.Clear(); Copied?.Invoke(P); Rebuild(); }, 38)); if (mine) row.AddChild(new IconBtn(Glyph.Trash, "Delete this plan", () => { var p = P!; Modal.Ask(this, $"Delete {p.Name}?", "This cannot be undone.", "Delete it", "Keep it", () => { Profile.Plans.Remove(p); Profile.Save(); Deleted?.Invoke(p); }); }, 38));
        bool red = P.Lines.Any(l => PlanText.IsArmyOrder(l.Do)); _head.AddChild(Ui.Label(mine ? P.Note != "" ? P.Note : "Yours. Changes are saved as you make them." : P.Note + " Change anything and you get your own copy." + (red ? " What the red lines do is up to you, so your copy goes without them." : ""), 17, Ui.Dim, true));
        _lines.AddChild(Ui.Label("Read from the top, twice a second. The first line that is due gets the money. If there isn't enough yet, everything below it waits.", 17, Ui.Dim, true));
        // A change to somebody else's plan is made in the copy, where every line has the place it has here without the red ones.
        int at = 0, last = P.Lines.Count(l => !PlanText.IsArmyOrder(l.Do)) - 1; for (int i = 0; i < P.Lines.Count; i++) { var l = P.Lines[i]; var c = PlanText.IsArmyOrder(l.Do) ? Army(i + 1, l) : Card(mine ? i : at++, l, i + 1, mine ? P.Lines.Count - 1 : last); _cards.Add(c); _lines.AddChild(c); }
        _add.AddChild(Word("Add a line:")); foreach (var a in Enum.GetValues<PlanAct>()) if (!PlanText.IsArmyOrder(a)) { var act = a; var b = Ui.Btn("+ " + a switch { PlanAct.Train => "Train", PlanAct.Build => "Build", PlanAct.Learn => "Learn", PlanAct.SendNew => "Sort new units into squads", PlanAct.Scout => "Send a scout", _ => "Save the workers" }, () => { Edit(p => p.Lines.Add(New(act))); ShowEnd(); }, 17, PlanText.Acts[a].Help); b.AddThemeColorOverride("font_color", Bought(a) ? Tint : NoCost); _add.AddChild(b); }
    }
    /// <summary>New lines go to the end of the plan, which may be out of sight.</summary>
    async void ShowEnd() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); if (IsInsideTree()) _scroll.ScrollVertical = (int)_scroll.GetVScrollBar().MaxValue; }
    static bool Bought(PlanAct a) => a is PlanAct.Train or PlanAct.Build or PlanAct.Learn;
    static PlanLine New(PlanAct a) => new(a) { Make = a == PlanAct.Build ? UnitKind.Barracks : UnitKind.Rifle, UpTo = a == PlanAct.Build ? 1 : 10 };
    static PlanWhen New(PlanCond c) => new(c, PlanText.Conds[c].Default);

    /// <summary>A line that does for an enemy what a player does by hand. There is nothing to change, since only enemies have those.</summary>
    static Control Army(int number, PlanLine l)
    {
        var box = new PanelContainer { MouseFilter = MouseFilterEnum.Pass, TooltipText = "Only an enemy's plan does this. In your own games it is up to you." }; var st = Ui.Box(Ui.Raised, 8, 5, Ui.Theirs with { A = .8f }, 0); st.BorderWidthLeft = 5; box.AddThemeStyleboxOverride("panel", st);
        var row = new HBoxContainer(); box.AddChild(row); var num = Ui.Label($"{number}", 17, Ui.Theirs); num.CustomMinimumSize = new(26, 0); string s = PlanText.Describe(l); row.With(num, Ui.Label(s, 18, new("ffab8f"), true).Fill()); return box;
    }

    /// <summary>A line whose words can be changed.</summary>
    /// <param name="i">Its place in the plan that will hold the change.</param>
    Control Card(int i, PlanLine l, int number, int last)
    {
        var box = new PanelContainer { MouseFilter = MouseFilterEnum.Pass }; var tint = Bought(l.Do) ? Tint : NoCost; var st = Ui.Box(Ui.Raised, 8, 5, tint with { A = l.On ? .8f : .25f }, 0); st.BorderWidthLeft = 5; box.AddThemeStyleboxOverride("panel", st);
        var row = new HBoxContainer(); box.AddChild(row); var num = Ui.Label($"{number}", 17, tint); num.CustomMinimumSize = new(26, 0); row.AddChild(num); var f = new HFlowContainer().Fill(); f.AddThemeConstantOverride("h_separation", 5); f.AddThemeConstantOverride("v_separation", 4); if (!l.On) f.Modulate = new(1, 1, 1, .4f); row.AddChild(f);
        for (int n = 0; n < l.When.Count; n++)
        {
            int k = n; var w = l.When[k]; f.AddChild(Word(k == 0 ? "When" : "and")); Sentence(f, PlanText.Conds[w.Kind].Text, Ui.Text, () => PickCond(w.Kind, c => Edit(p => p.Lines[i].When[k] = New(c)), () => Edit(p => p.Lines[i].When.RemoveAt(k))), tag => tag switch
            {
                "v" or "time" => Chip(w.Value, PlanText.Conds[w.Kind], tag == "time" ? "s" : "", (v, done) => Edit(p => p.Lines[i].When[k].Value = v, done, false)),
                _ => Pill(PlanText.Kinds(w.Type), () => PickKind(w.Type, w.Kind == PlanCond.Seen ? RuleGuide.Kinds.Append(UnitKind.Workshop).Append(UnitKind.Tower) : Enum.GetValues<UnitKind>(), true, t => Edit(p => p.Lines[i].When[k].Type = t))),
            });
        }
        var more = Link(l.When.Count == 0 ? "+ when" : "+ and", Ui.Dim, "Add a condition", () => PickCond(null, c => Edit(p => p.Lines[i].When.Add(New(c))), null)); more.AddThemeFontSizeOverride("font_size", 16); f.AddChild(more);
        Sentence(f, PlanText.Acts[l.Do].Text, tint, null, tag => tag switch
        {
            "t" or "ts" => Pill(tag == "t" ? RuleText.TypeName(l.Make) : PlanText.Kinds(l.Make), () => PickKind(l.Make, l.Do == PlanAct.Build ? World.Buildings : l.Do == PlanAct.SendNew ? World.Trainable.Where(k => k != UnitKind.Worker) : World.Trainable, false, t => Edit(p => p.Lines[i].Make = t!.Value))),
            "n" => Chip(l.UpTo, PlanText.Acts[l.Do], "", (v, done) => Edit(p => p.Lines[i].UpTo = v, done, false)), "s" => Chip(l.Squad, new("", "", 1, 9), "", (v, done) => Edit(p => p.Lines[i].Squad = (int)v, done, false)),
            "d" => Pill(PlanText.Name(l.Doctrine), () => { var m = new Modal("Which improvement?", "You can only ever learn one.", 560); foreach (var d in Enum.GetValues<Doctrine>()) m.Body.AddChild(Modal.Choice(PlanText.Name(d), PlanText.Help(d, Profile.Tuning), () => { m.Close(); Edit(p => p.Lines[i].Doctrine = d); }, d == l.Doctrine)); m.On(this); }),
            "w" => Pill(PlanText.Name(l.Where), () => PickPlace(l, i)), _ => Pill(l.Package == "" ? "their building's package" : l.Package, () => PackagePicker.Open(this, $"Package for new {PlanText.Kinds(l.Make)}", null, null, x => Edit(p => { p.Lines[i].Package = x?.Name ?? ""; p.Lines[i].Pack = x; }), Profile.InPlans())),
        });
        var tools = new HBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkBegin }; tools.AddThemeConstantOverride("separation", 0); row.AddChild(tools);
        tools.With(new IconBtn(l.On ? Glyph.On : Glyph.Off, l.On ? "Turn this line off" : "Turn this line on", () => Edit(p => p.Lines[i].On = !p.Lines[i].On), 34), new IconBtn(Glyph.Up, "Move up", () => Edit(p => (p.Lines[i - 1], p.Lines[i]) = (p.Lines[i], p.Lines[i - 1])), 28) { Disabled = i == 0 }, new IconBtn(Glyph.Down, "Move down", () => Edit(p => (p.Lines[i + 1], p.Lines[i]) = (p.Lines[i], p.Lines[i + 1])), 28) { Disabled = i == last }, new IconBtn(Glyph.Copy, "Copy this line", () => Edit(p => p.Lines.Insert(i + 1, p.Lines[i].Clone())), 28), new IconBtn(Glyph.Trash, "Delete this line", () => Edit(p => p.Lines.RemoveAt(i)), 28)); return box;
    }

    // ------------------------------------------------------------------ choices

    void PickCond(PlanCond? now, Action<PlanCond> got, Action? remove)
    {
        var m = new Modal("Only when...", "Numbers and kinds can be changed afterwards.", 720); if (remove != null) m.Body.AddChild(new HBoxContainer().With(Ui.Btn("Remove this condition", () => { m.Close(); remove(); })));
        foreach (var (c, info) in PlanText.Conds) if (c is not (PlanCond.Waiting or PlanCond.FewLeft)) { string s = PlanText.Describe(New(c)); m.Body.AddChild(Modal.Choice(char.ToUpperInvariant(s[0]) + s[1..], info.Help, () => { m.Close(); got(c); }, c == now)); } m.On(this);
    }
    void PickKind(UnitKind? now, IEnumerable<UnitKind> from, bool any, Action<UnitKind?> got)
    {
        var m = new Modal("Which kind?", null, 520); var g = new GridContainer { Columns = 2 }; m.Body.AddChild(g); void One(string s, UnitKind? k) { var b = Modal.Choice(s, "", () => { m.Close(); got(k); }, now == k); g.AddChild(b.Fill()); b.CustomMinimumSize = new(240, 0); } if (any) One("Any soldier", null); foreach (var k in from) One(k.ToString(), k); m.On(this);
    }
    void PickPlace(PlanLine l, int i)
    {
        var m = new Modal("Where should it go?", l.Make == UnitKind.Depot ? "Depots go to the nearest free minerals unless you point at a spot." : null, 520);
        foreach (var w in new[] { Place.NearHome, Place.Front, Place.AtMinerals }) { string s = PlanText.Name(w); m.Body.AddChild(Modal.Choice(char.ToUpperInvariant(s[0]) + s[1..], w switch { Place.NearHome => "Tucked in beside your first depot.", Place.Front => "On the side the enemy comes from.", _ => "Beside the workers, to guard them." }, () => { m.Close(); Edit(p => p.Lines[i].Where = w); }, l.Where == w)); }
        if (AskSpot != null) m.Body.AddChild(Modal.Choice("Show me where...", "Click a place on the table.", () => { m.Close(); Edit(p => { }, false, false); if (!Owned(P!)) Edit(p => p.Lines[i].Where = Place.NearHome); AskSpot(P!.Lines[i]); }, l.Where == Place.Spot)); else m.Body.AddChild(Ui.Label("To point at a spot, open your plans during a skirmish.", 17, Ui.Dim, true)); m.On(this);
    }

    // ------------------------------------------------------------------ words

    static void Sentence(HFlowContainer f, string s, Color c, Action? pick, Func<string, Control> part)
    {
        while (s.Length > 0)
        {
            int at = s.IndexOf('{'); string words = (at < 0 ? s : s[..at]).Trim(); if (words != "") f.AddChild(pick != null ? Link(words, c, "Click to change", pick) : Word(words, c)); if (at < 0) return; int end = s.IndexOf('}', at); f.AddChild(part(s[(at + 1)..end])); s = s[(end + 1)..];
        }
    }
    static NumberChip Chip(float v, PlanText.Info info, string unit, Action<float, bool> set) { var c = new NumberChip(v, info.Min, info.Max, info.Step, unit); c.Moved += set; return c; }
    static Button Pill(string s, Action a) { var b = new Button { Text = s, FocusMode = FocusModeEnum.None, TooltipText = "Click to change" }; b.AddThemeStyleboxOverride("normal", Ui.Box(Ui.Ink, 4, 5, Ui.Line)); b.AddThemeStyleboxOverride("hover", Ui.Box(Ui.Ink, 4, 5, Ui.Accent)); b.AddThemeStyleboxOverride("pressed", Ui.Box(Ui.Ink, 4, 5, Ui.Accent)); b.CustomMinimumSize = new(0, 32); b.Pressed += () => { Sfx.Play("click"); a(); }; return b; }
    static Label Word(string s, Color? c = null) { var l = Ui.Label(s, 18, c ?? Ui.Dim); l.CustomMinimumSize = new(0, 32); l.VerticalAlignment = VerticalAlignment.Center; return l; }
    static Button Link(string s, Color c, string tip, Action a)
    {
        var b = new Button { Text = s, FocusMode = FocusModeEnum.None, TooltipText = tip }; StyleBoxFlat Line(Color bg, Color under) { var x = Ui.Box(bg, 2, 3); x.ContentMarginLeft = x.ContentMarginRight = 3; x.BorderWidthBottom = 1; x.BorderColor = under; return x; }
        b.AddThemeStyleboxOverride("normal", Line(Colors.Transparent, c with { A = .35f })); b.AddThemeStyleboxOverride("hover", Line(Ui.Raised, Ui.Accent)); b.AddThemeStyleboxOverride("pressed", Line(Ui.Ink, Ui.Accent)); b.AddThemeColorOverride("font_color", c); b.CustomMinimumSize = new(0, 32); b.Pressed += () => { Sfx.Play("click"); a(); }; return b;
    }
}

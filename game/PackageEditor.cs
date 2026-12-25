using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Shows a package as sentences whose words are the controls. The lab and the packages screen both use it.</summary>
public partial class PackageEditor : VBoxContainer
{
    public static readonly Color AimTint = new("6fc7d6"), DoTint = Ui.Text;
    public Package? P { get; private set; }
    /// <summary>The rules changed for good (a slider was let go, a rule was added).</summary>
    public event Action? Changed;
    /// <summary>A slider is still moving.</summary>
    public event Action? Moving;
    /// <summary>A package that is not the player's was edited, so a copy took its place.</summary>
    public event Action<Package, Package>? Copied;
    public event Action<Package>? Deleted; public event Action<Package>? Duplicated;
    /// <summary>Set where there is a fight to test in: tries every value of a number.</summary>
    public Action<SweepAsk>? Sweeps;
    public string Empty = "Nothing chosen.";
    /// <summary>The kind of unit the package is for, where that is known.</summary>
    public UnitKind? For;
    /// <summary>Leaves a line under every rule for how much it was used, so cards keep their height while a slider moves.</summary>
    public bool ShowsUse;

    readonly List<string> _undo = new(), _redo = new(); string _last = ""; readonly VBoxContainer _head = new(); readonly VBoxContainer _rules = new(); ScrollContainer _scroll = null!; Label _status = null!; IconBtn _undoBtn = null!, _redoBtn = null!;
    readonly Dictionary<(Part, int), Card> _cards = new();
    public static bool Owned(Package p) => Profile.Mine.Contains(p);

    public PackageEditor() { this.AddThemeConstantOverride("separation", 10); }

    public override void _Ready()
    {
        AddChild(_head); _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = SizeFlags.ExpandFill }; AddChild(_scroll.Fill());
        var pad = new MarginContainer().Fill(); pad.AddThemeConstantOverride("margin_right", 12); _scroll.AddChild(pad); pad.AddChild(_rules.Fill()); _rules.AddThemeConstantOverride("separation", 6); Rebuild();
    }

    public void Show(Package? p)
    {
        if (ReferenceEquals(p, P)) return; P = p; _undo.Clear(); _redo.Clear(); _last = p?.ToJson() ?? ""; if (IsInsideTree()) { Rebuild(); _scroll.ScrollVertical = 0; }
    }

    /// <summary>Draws the package again if it was changed somewhere else, so no card is left pointing at a rule that has moved or gone.</summary>
    public bool Reread() { if (P is not { } p || p.ToJson() == _last) return false; P = null; Show(p); return true; }

    // ------------------------------------------------------------------ changes

    /// <summary>Every change goes through here, so a shipped package is copied before its first change and undo always works.</summary>
    void Edit(Action<Package> change, bool done = true, bool rebuild = true)
    {
        if (P == null) return; bool copied = false;
        if (!Owned(P)) { var old = P; P = old.Clone(); P.Name = Mine(old.Name); P.Note = $"Made from {old.Name}."; Profile.Mine.Add(P); _last = P.ToJson(); copied = true; change(P); Copied?.Invoke(old, P); }
        else change(P);
        if (done) Commit(); else Moving?.Invoke();
        if (rebuild) Rebuild(); else if (copied) Head(); if (copied) Say($"The original is untouched. This is your copy, {P.Name}.");
    }
    void Commit() { string now = P!.ToJson(); if (now != _last) { _undo.Add(_last); _redo.Clear(); _last = now; Profile.Save(); Changed?.Invoke(); } Buttons(); }
    public void Undo() => Step(_undo, _redo); public void Redo() => Step(_redo, _undo);
    void Step(List<string> from, List<string> to)
    {
        if (P == null || from.Count == 0) return; to.Add(_last); _last = from[^1]; from.RemoveAt(from.Count - 1); string was = P.Name; Overwrite(P, Package.FromJson(_last)); if (P.Name != was) Profile.Renamed(was, P.Name); Profile.Save(); Rebuild(); Changed?.Invoke();
    }
    /// <summary>Replaces the rules, as one step that can be undone.</summary>
    public void Restore(Package other) => Edit(p => { string n = p.Name; Overwrite(p, other); p.Name = n; });
    static void Overwrite(Package p, Package from) { p.Name = from.Name; p.Note = from.Note; foreach (var part in Enum.GetValues<Part>()) { p[part].Clear(); p[part].AddRange(from[part].Select(r => r.Clone())); } }
    static string Mine(string n) => FreeName(n.StartsWith("My ") ? n : "My " + char.ToLowerInvariant(n[0]) + n[1..]);
    public static string FreeName(string want, Package? self = null)
    {
        bool Taken(string n) => Profile.Mine.Any(m => m != self && m.Name == n) || Packages.Starter().Any(m => m.Name == n) || Campaign.All.Any(s => s.Given.Any(g => g.Name == n)) || Drills.All.Any(d => d.Starter.Name == n || d.Answer.Name == n); if (!Taken(want)) return want; for (int i = 2; ; i++) if (!Taken($"{want} {i}")) return $"{want} {i}";
    }
    public void Say(string s) { if (_status != null && IsInstanceValid(_status)) _status.Text = s; }

    // ------------------------------------------------------------------ header

    void Buttons() { if (_undoBtn == null || !IsInstanceValid(_undoBtn)) return; _undoBtn.Disabled = _undo.Count == 0; _redoBtn.Disabled = _redo.Count == 0; _undoBtn.QueueRedraw(); _redoBtn.QueueRedraw(); }
    void Head()
    {
        _head.Clear(); if (P == null) return; bool mine = Owned(P); var row = new HBoxContainer(); _head.AddChild(row);
        if (mine)
        {
            var name = new LineEdit { Text = P.Name, MaxLength = ShareText.NameLength, TooltipText = "Rename" }.Fill(); name.AddThemeFontSizeOverride("font_size", 22);
            // Clicking another package takes the box away, and only then is the name read. It still belongs to the package it was typed for.
            var whose = P; void Rename()
            {
                string n = name.Text.Trim(), old = whose.Name; if (n == old || !Owned(whose)) return; if (n == "") { name.Text = old; return; } n = FreeName(n, whose);
                if (ReferenceEquals(whose, P)) Edit(p => { p.Name = n; Profile.Renamed(old, n); }, true, false); else { whose.Name = n; Profile.Renamed(old, n); } name.Text = n;
            }
            name.TextSubmitted += _ => { Rename(); name.ReleaseFocus(); }; name.FocusExited += Rename; row.AddChild(name);
        }
        else row.AddChild(Ui.Label(P.Name, 24).Fill());
        _undoBtn = new IconBtn(Glyph.Undo, "Undo (Ctrl+Z)", Undo, 38); _redoBtn = new IconBtn(Glyph.Redo, "Redo (Ctrl+Y)", Redo, 38); row.With(_undoBtn, _redoBtn, new IconBtn(Glyph.Copy, "Make a copy of this package", () => { var c = P!.Clone(); c.Name = Owned(P) ? FreeName(P.Name) : Mine(P.Name); if (!Owned(P)) c.Note = $"Made from {P.Name}."; Profile.Mine.Add(c); Profile.Save(); Duplicated?.Invoke(c); }, 38), new IconBtn(Glyph.Share, "Copy this package as text, to share it", () => { ShareCard.Copy(P!); Say("Copied as one line of text. Paste it anywhere to share this package."); }, 38));
        if (mine) row.AddChild(new IconBtn(Glyph.Trash, "Delete this package", AskDelete, 38)); Buttons();
        _status = Ui.Label(mine ? P.Note != "" ? P.Note : "Yours. Changes are saved as you make them." : (PackagePicker.Enemies().Any(e => e.Item1.Name == P.Name) ? "Learned from an enemy." : "Comes with the game.") + " Change anything and you get your own copy.", 17, Ui.Dim, true); _head.AddChild(_status);
    }
    void AskDelete()
    {
        if (P == null) return; var p = P; var m = new Modal($"Delete {p.Name}?", "This cannot be undone.", 460); m.Body.AddChild(new HBoxContainer().With(Ui.Btn("Delete it", () => { m.Close(); Profile.Mine.Remove(p); Profile.Save(); Deleted?.Invoke(p); }, 20), Ui.Btn("Keep it", m.Close, 20))); m.On(this);
    }

    // ------------------------------------------------------------------ rules

    public void Rebuild()
    {
        Head(); _rules.Clear(); _cards.Clear(); if (P == null) { _rules.AddChild(Ui.Label(Empty, 19, Ui.Dim, true)); return; }
        var key = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore, Text = $"[color=#{AimTint.ToHtml(false)}]Aim[/color] rules pick a target. [color=#{DoTint.ToHtml(false)}][b]Do[/b][/color] rules act. Rules are read from the top, over and over, and the first Do rule that fits is the one the unit follows.{(Sweeps == null ? "" : " Right-click a number to try every value.")}" }; key.AddThemeFontSizeOverride("normal_font_size", 17); key.AddThemeFontSizeOverride("bold_font_size", 17); key.AddThemeColorOverride("default_color", Ui.Dim); _rules.AddChild(key.Fill());
        foreach (var part in Enum.GetValues<Part>()) Section(part);
    }

    void Section(Part part)
    {
        var list = P![part]; var top = new VBoxContainer(); top.AddThemeConstantOverride("separation", 0); _rules.AddChild(new Control { CustomMinimumSize = new(0, 6) }); _rules.AddChild(new HSeparator()); _rules.AddChild(top.With(Ui.Label(RuleGuide.PartTitle(part), 23), Ui.Label(RuleGuide.PartHelp(part), 17, Ui.Dim, true)));
        bool closed = false, anyDo = false, aimed = false;
        for (int i = 0; i < list.Count; i++)
        {
            var c = new Card(this, part, i, list[i], anyDo, closed ? "Never reached: the rule above always applies." : aimed && list[i].IsAim ? "Never used: the Aim rule above always finds a target." : ""); _rules.AddChild(c); _cards[(part, i)] = c;
            if (!list[i].On) continue; if (list[i].IsAim) { aimed |= list[i].When.All(w => w.Kind == Cond.Always) && list[i].Do is Act.AimNearest or Act.AimWeakest or Act.AimMostDangerous; continue; } anyDo = true;
            // Shooting and holding still always succeed, so nothing below an unconditional one is ever read.
            if (list[i].When.All(w => w.Kind == Cond.Always) && list[i].Do is Act.Shoot or Act.ShootAhead or Act.ShootStraight or Act.HoldStill) closed = true;
        }
        var add = new HBoxContainer(); if (part != Part.Reflexes) add.AddChild(Add("+ Aim rule", AimTint, () => Pick(RuleGuide.Aims, "Which target?", null, a => Insert(part, a)))); add.AddChild(Add("+ Do rule", DoTint, () => Pick(RuleGuide.Actions, "What should the unit do?", null, a => Insert(part, a))));
        if (part == Part.LeftAlone && P.Attack.Count > 0 && !Same(list, P.Attack)) add.AddChild(Add("Same as Attack", Ui.Text, () => Edit(p => { p.LeftAlone.Clear(); p.LeftAlone.AddRange(p.Attack.Select(r => r.Clone())); }))); _rules.AddChild(add);
        if (list.Count == 0) add.AddChild(Ui.Label(part == Part.Attack ? "Empty: it just walks up and fights." : part == Part.LeftAlone ? "Empty: it fights whoever comes close." : "Empty.", 17, Ui.Dim, true).Fill());
    }
    static bool Same(List<Rule> a, List<Rule> b) => a.Select(RuleText.Describe).SequenceEqual(b.Select(RuleText.Describe));
    static Button Add(string s, Color c, Action a) { var b = Ui.Btn(s, a, 17); b.AddThemeColorOverride("font_color", c); return b; }

    void Insert(Part part, Act a) => Edit(p =>
    {
        // An aim rule goes with the other aim rules. A Do rule goes above the catch-all at the bottom, where it can be reached.
        var l = p[part]; var r = RuleGuide.New(a); int at = r.IsAim ? l.FindLastIndex(x => x.IsAim) + 1 : l.Count > 0 && !l[^1].IsAim && l[^1].When.Count == 0 ? l.Count - 1 : l.Count; if (part == Part.Reflexes && a == Act.Dodge) r.When.Add(new(Cond.ShellComing)); l.Insert(at, r);
    });

    void Pick(RuleGuide.Group<Act>[] groups, string title, Act? now, Action<Act> got) => Browse(title, null, 1180, 3, groups, x => RuleText.DescribeAct(RuleGuide.New(x)), (k, x) => RuleGuide.Suits(k, x) && RuleGuide.Usual(x), x => x == now, got, null);
    void PickCond(Cond? now, Action<Cond> got, Action? remove) => Browse("Only when...", "Numbers and unit types can be changed afterwards.", 1640, 4, RuleGuide.Conditions, x => RuleText.Describe(RuleGuide.New(x)), (k, x) => RuleGuide.Suits(k, x) && RuleGuide.Usual(x), x => x == now, got, remove);

    /// <summary>A card with every piece of one sort, grouped. Pieces for special plans, and those that do nothing for the unit at hand, wait behind a button.</summary>
    void Browse<T>(string title, string? sub, float width, int n, RuleGuide.Group<T>[] groups, Func<T, string> says, Func<UnitKind?, T, bool> suits, Func<T, bool> isNow, Action<T> got, Action? remove)
    {
        var m = new Modal(title, sub, width); if (remove != null) m.Body.AddChild(new HBoxContainer().With(Ui.Btn("Remove this condition", () => { m.Close(); remove(); })));
        var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 18); m.Tall(row); var foot = new HBoxContainer(); m.Body.AddChild(foot); bool all = false; Fill(); m.On(this);
        void Fill()
        {
            row.Clear(); foot.Clear(); var cols = new VBoxContainer[n]; var tall = new float[n]; for (int i = 0; i < n; i++) { cols[i] = new VBoxContainer().Fill(); cols[i].AddThemeConstantOverride("separation", 6); row.AddChild(cols[i]); } int hidden = 0;
            foreach (var g in groups)
            {
                var show = g.Pieces.Where(x => all || suits(For, x.Kind) || isNow(x.Kind)).ToArray(); hidden += g.Pieces.Length - show.Length; if (show.Length == 0) continue; int c = Array.IndexOf(tall, tall.Min()); var cap = Skin.Cap(g.Name); if (tall[c] > 0) { cap.CustomMinimumSize = new(0, 34); cap.VerticalAlignment = VerticalAlignment.Bottom; } cols[c].AddChild(cap); tall[c] += 1.4f;
                foreach (var x in show) { string t = says(x.Kind); var k = x.Kind; cols[c].AddChild(Modal.Choice(char.ToUpperInvariant(t[0]) + t[1..], x.Help, () => { m.Close(); got(k); }, isNow(k))); tall[c] += MathF.Ceiling(t.Length * 34f * n / width / 3.4f) + MathF.Ceiling(x.Help.Length * 30f * n / width / 3.4f) + .7f; }
            }
            foot.Visible = hidden > 0; if (hidden > 0) foot.AddChild(Ui.Btn($"Show everything ({hidden} more)", () => { all = true; Fill(); }, 16));
        }
    }

    /// <summary>Marks how many units are following each rule at this instant, and how much each was used over the whole fight.</summary>
    public void Light(Dictionary<(Part, int), int>? now, Dictionary<(Part Part, int Rule), float>? use)
    {
        foreach (var (k, c) in _cards) c.Light(now?.GetValueOrDefault(k) ?? 0, use == null ? null : use.GetValueOrDefault(k));
    }

    /// <summary>Shows, under each rule, whether its conditions held for one unit at one moment. Null goes back to normal.</summary>
    public void Explain(Thinking? t) { foreach (var ((part, i), c) in _cards) c.Explain(t != null && i < t[part].Length ? t[part][i] : null); }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (!IsVisibleInTree() || Modal.Top != null || e is not InputEventKey { Pressed: true, CtrlPressed: true } k) return;
        if (k.Keycode == Key.Z && !k.ShiftPressed) Undo(); else if (k.Keycode == Key.Y || k.Keycode == Key.Z) Redo(); else return; GetViewport().SetInputAsHandled();
    }

    // ------------------------------------------------------------------ one rule

    sealed partial class Card : PanelContainer
    {
        readonly PackageEditor _e; readonly Part _part; readonly int _i; readonly Color _tint, _edge; readonly Label _use = Ui.Label("", 16, Ui.Dim); readonly bool _on; RuleTruth? _truth; readonly VBoxContainer _conds = new(); int _lit = -1; float? _share = -1; bool _drag; float _dragY;
        Rule R => _e.P![_part][_i];
        public Card(PackageEditor e, Part part, int i, Rule r, bool otherwise, string unused)
        {
            _e = e; _part = part; _i = i; _on = r.On; _tint = r.IsAim ? AimTint : DoTint; _edge = r.IsAim ? AimTint : Ui.Quiet; Style(false); MouseFilter = MouseFilterEnum.Pass; int last = e.P![part].Count - 1;
            var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 8); AddChild(row);
            var grip = new Control { CustomMinimumSize = new(16, 32), MouseDefaultCursorShape = CursorShape.Drag, TooltipText = "Drag to reorder", SizeFlagsVertical = SizeFlags.ShrinkCenter }; grip.Draw += () => IconBtn.Paint(grip, Glyph.Grip, grip.Size / 2, 9, Ui.Dim); grip.GuiInput += Grab; row.AddChild(grip);
            var kind = Ui.Label(r.IsAim ? "Aim" : "Do", 17, _tint); kind.CustomMinimumSize = new(34, 0); row.AddChild(kind);
            var mid = new VBoxContainer().Fill(); mid.AddThemeConstantOverride("separation", 2); row.AddChild(mid); var flow = new HFlowContainer().Fill(); flow.AddThemeConstantOverride("h_separation", 5); flow.AddThemeConstantOverride("v_separation", 4); mid.AddChild(flow); if (!_on) flow.Modulate = new(1, 1, 1, .4f);
            Words(flow, r, otherwise); if (unused != "" && _on) mid.AddChild(Ui.Label(unused, 16, Ui.Bad)); _conds.AddThemeConstantOverride("separation", 1); _conds.Visible = false; mid.AddChild(_conds); _use.Visible = e.ShowsUse; _use.Text = " "; _use.AutowrapMode = TextServer.AutowrapMode.WordSmart; _use.CustomMinimumSize = new(300, 0); mid.AddChild(_use); MinimumSizeChanged += Settle;
            var tools = new HBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkBegin }; tools.AddThemeConstantOverride("separation", 0); row.AddChild(tools); var up = new IconBtn(Glyph.Up, "Move up", () => Move(_i - 1), 28) { Disabled = i == 0 }; var down = new IconBtn(Glyph.Down, "Move down", () => Move(_i + 1), 28) { Disabled = i == last };
            tools.With(new IconBtn(_on ? Glyph.On : Glyph.Off, _on ? "Turn this rule off" : "Turn this rule on", () => _e.Edit(p => p[_part][_i].On = !p[_part][_i].On), 34), up, down, new IconBtn(Glyph.Copy, "Copy this rule", () => _e.Edit(p => p[_part].Insert(_i + 1, p[_part][_i].Clone())), 28), new IconBtn(Glyph.Trash, "Delete this rule", () => _e.Edit(p => p[_part].RemoveAt(_i)), 28));
        }
        /// <summary>Wrapped text only knows its height once it has a width, so the list is laid out once more after a card changes.</summary>
        void Settle() { if (_drag || !IsInsideTree()) return; Callable.From(() => { if (IsInstanceValid(this) && !_drag) (GetParent() as Container)?.QueueSort(); }).CallDeferred(); }
        void Style(bool lit) { var b = Ui.Box(lit ? Ui.Lit : Ui.Raised, 8, 5, lit ? Ui.Accent : Ui.Line); b.BorderWidthLeft = 5; b.BorderColor = lit ? Ui.Accent : _edge with { A = _on ? .8f : .25f }; b.ContentMarginLeft = 8; b.BorderWidthTop = b.BorderWidthRight = b.BorderWidthBottom = lit ? 1 : 0; AddThemeStyleboxOverride("panel", b); }

        public void Explain(RuleTruth? t)
        {
            if (ReferenceEquals(t, _truth)) return; _truth = t; _conds.Clear(); _conds.Visible = false; _lit = -1; if (t == null) { _use.Text = " "; return; }
            if (t.Conds.Length > 0 && t.Conds.Length == R.When.Count) foreach (var row in WhyPanel.Rows(R, t)) { _conds.AddChild(row); _conds.Visible = true; }
            Style(t.Verdict is Verdict.Followed or Verdict.Picked); _use.Text = t.Why == "" ? " " : t.Why; _use.AddThemeColorOverride("font_color", WhyPanel.Tint(t.Verdict));
        }
        public void Light(int units, float? share)
        {
            if (_truth != null) return;
            if (units == _lit && share == _share) return; if ((units > 0) != (_lit > 0)) Style(units > 0); _lit = units; _share = share; 
            string much = share is not { } s || !_on ? " " : s <= 0 ? "Not used in this fight" : s < .01f ? "Hardly used" : $"In use {s * 100:0}% of the time"; _use.Text = units > 0 ? $"{much}   Now: {units} unit{(units == 1 ? "" : "s")}" : much; _use.AddThemeColorOverride("font_color", units > 0 ? Ui.Accent : Ui.Dim);
        }

        void Words(HFlowContainer f, Rule r, bool otherwise)
        {
            var when = r.When.Select((c, k) => (c, k)).Where(x => x.c.Kind != Cond.Always).ToList();
            for (int n = 0; n < when.Count; n++)
            {
                var (c, k) = when[n]; f.AddChild(Word(n == 0 ? "If" : "and"));
                Sentence(f, RuleText.Conds[c.Kind], Ui.Text, () => _e.PickCond(c.Kind, x => _e.Edit(p => { var fresh = RuleGuide.New(x); p[_part][_i].When[k] = fresh; }), () => _e.Edit(p => p[_part][_i].When.RemoveAt(k))), c.Value, c.Within, c.Type, true,
                    (v, done) => _e.Edit(p => p[_part][_i].When[k].Value = v, done, false), (v, done) => _e.Edit(p => p[_part][_i].When[k].Within = v, done, false), t => _e.Edit(p => p[_part][_i].When[k].Type = t), "", k);
            }
            var more = new Button { Text = when.Count == 0 ? "+ if" : "+ and", FocusMode = FocusModeEnum.None, TooltipText = "Add a condition" }; Link(more, Ui.Dim); more.AddThemeFontSizeOverride("font_size", 16); more.Pressed += () => { Sfx.Play("click"); _e.PickCond(null, x => _e.Edit(p => p[_part][_i].When.Add(RuleGuide.New(x))), null); };
            string lead = when.Count > 0 ? "then" : r.IsAim ? "" : otherwise ? "Otherwise" : "Always"; if (when.Count > 0) f.AddChild(more); if (lead != "") f.AddChild(Word(lead));
            // Following a rule for a while is for later: a quiet link after the action, and only once the rule has a condition.
            var stay = !RuleText.CanKeep(r.Do) || (r.For <= 0 && when.Count == 0) ? null : new HBoxContainer(); stay?.AddThemeConstantOverride("separation", 5);
            void Keep(float v) => _e.Edit(p => p[_part][_i].For = v);
            if (stay != null && r.For <= 0) { var b = new Button { Text = "+ keep at it", FocusMode = FocusModeEnum.None, TooltipText = "Go on doing this for a few seconds, even if the conditions stop being true" }; Link(b, Ui.Dim); b.AddThemeFontSizeOverride("font_size", 16); b.Pressed += () => { Sfx.Play("click"); Keep(RuleText.Keep.Default); }; stay.AddChild(b); }
            else if (stay != null)
            {
                var k = RuleText.Keep; var chip = new NumberChip(r.For, k.Min, k.Max, k.Step, ""); chip.Moved += (v, done) => _e.Edit(p => p[_part][_i].For = v, done, false);
                stay.With(Word("and keep at it for"), chip, Word("seconds"), new IconBtn(Glyph.Trash, "Weigh the rule again every moment", () => Keep(0), 24));
            }
            Sentence(f, RuleText.Acts[r.Do], _tint, () => _e.Pick(r.IsAim ? RuleGuide.Aims : RuleGuide.Actions, r.IsAim ? "Which target?" : "What should the unit do?", r.Do, a => _e.Edit(p => { var x = p[_part][_i]; var fresh = RuleGuide.New(a); x.Do = a; x.Value = fresh.Value; x.Type = fresh.Type; if (!RuleText.CanKeep(a)) x.For = 0; })), r.Value, 0, r.Type, false,
                (v, done) => _e.Edit(p => p[_part][_i].Value = v, done, false), (_, _) => { }, t => _e.Edit(p => p[_part][_i].Type = t), r.IsAim && when.Count == 0 ? "cap" : "", -1); if (stay != null) f.AddChild(stay); if (when.Count == 0) f.AddChild(more);
        }

        /// <summary>Lays out a phrase: its words open the list of choices, numbers are sliders, unit types open a list of kinds.</summary>
        void Sentence(HFlowContainer f, RuleText.Info info, Color color, Action pick, float value, float within, UnitKind? type, bool any, Action<float, bool> setV, Action<float, bool> setW, Action<UnitKind?> setT, string how, int cond)
        {
            void Ask(bool wide, float min, float max, float step, string unit)
            {
                var spot = new Sweep.Spot(_part, _i, cond, wide); _e.Sweeps!(new(spot, RuleText.Kinds(char.ToUpperInvariant(info.Text[0]) + info.Text[1..].Replace(wide ? "{w}" : "{v}", "___").Replace("{v}", NumberChip.Text(R.When.Count > cond && cond >= 0 ? R.When[cond].Value : R.Value)).Replace("{w}", NumberChip.Text(cond >= 0 ? R.When[cond].Within : 0)), type), min, max, step, unit, spot.Get(_e.P!), v => _e.Edit(p => spot.Set(p, v))));
            }
            string s = info.Text; if (how == "cap") s = char.ToUpperInvariant(s[0]) + s[1..];
            while (s.Length > 0)
            {
                int at = s.IndexOf('{'); string words = (at < 0 ? s : s[..at]).Trim(); if (words != "") { var b = new Button { Text = words, FocusMode = FocusModeEnum.None, TooltipText = "Click to change" }; Link(b, color, cond < 0); b.Pressed += () => { Sfx.Play("click"); pick(); }; f.AddChild(b); } if (at < 0) break;
                int end = s.IndexOf('}', at); string tag = s[(at + 1)..end]; s = s[(end + 1)..]; string unit = ""; if (s.StartsWith('%')) { unit = "%"; s = s[1..]; }
                if (tag == "v") { var c = new NumberChip(value, info.Min, info.Max, info.Step, unit); c.Moved += setV; if (_e.Sweeps != null) c.Sweep = () => Ask(false, info.Min, info.Max, info.Step, unit); f.AddChild(c); }
                else if (tag == "w") { var c = new NumberChip(within, 1, 14, .5f); c.Moved += setW; if (_e.Sweeps != null) c.Sweep = () => Ask(true, 1, 14, .5f, ""); f.AddChild(c); }
                else { var b = new Button { Text = RuleText.KindWord(tag, type), FocusMode = FocusModeEnum.None, TooltipText = "Choose a kind of unit" }; b.AddThemeStyleboxOverride("normal", Ui.Box(Ui.Ink, 4, 5, Ui.Line)); b.AddThemeStyleboxOverride("hover", Ui.Box(Ui.Ink, 4, 5, Ui.Accent)); b.Pressed += () => { Sfx.Play("click"); Kinds(type, any, setT, RuleText.AboutFriends(info) ? "Any friend" : "Any enemy"); }; f.AddChild(b); }
            }
        }
        void Kinds(UnitKind? now, bool any, Action<UnitKind?> got, string anybody = "Any enemy")
        {
            var m = new Modal("Which kind of unit?", null, 520); var g = new GridContainer { Columns = 2 }; m.Body.AddChild(g); void One(string s, UnitKind? k) { var b = Modal.Choice(s, "", () => { m.Close(); got(k); }, now == k); g.AddChild(b.Fill()); b.CustomMinimumSize = new(240, 0); } if (any) One(anybody, null); foreach (var k in RuleGuide.Kinds) One(k.ToString(), k); m.On(this);
        }
        static Label Word(string s) { var l = Ui.Label(s, 18, Ui.Dim); l.CustomMinimumSize = new(0, 32); l.VerticalAlignment = VerticalAlignment.Center; return l; }
        static void Link(Button b, Color c, bool strong = false)
        {
            if (strong) b.AddThemeFontOverride("font", Skin.Strong);
            StyleBoxFlat Line(Color bg, Color under) { var x = Ui.Box(bg, 2, 3); x.ContentMarginLeft = x.ContentMarginRight = 3; x.BorderWidthBottom = 1; x.BorderColor = under; return x; }
            b.AddThemeStyleboxOverride("normal", Line(Colors.Transparent, c with { A = .35f })); b.AddThemeStyleboxOverride("hover", Line(Ui.Hover, Ui.Accent)); b.AddThemeStyleboxOverride("pressed", Line(Ui.Ink, Ui.Accent)); b.AddThemeColorOverride("font_color", c); b.CustomMinimumSize = new(0, 32);
        }

        void Move(int to) { int n = _e.P![_part].Count; to = Math.Clamp(to, 0, n - 1); if (to == _i) return; _e.Edit(p => { var r = p[_part][_i]; p[_part].RemoveAt(_i); p[_part].Insert(to, r); }); }
        void Grab(InputEvent ev)
        {
            if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left } b)
            {
                if (b.Pressed) { _drag = true; _dragY = b.GlobalPosition.Y; ZIndex = 5; Modulate = new(1, 1, 1, .85f); return; }
                if (!_drag) return; _drag = false; float y = GetGlobalMousePosition().Y; int to = 0; for (int k = 0; k < _e.P![_part].Count; k++) if (k != _i && _e._cards[(_part, k)].GetGlobalRect().GetCenter().Y < y) to++; ZIndex = 0; Modulate = Colors.White; if (to != _i) Move(to); else (GetParent() as Container)?.QueueSort();
            }
            else if (_drag && ev is InputEventMouseMotion m) Position += new Vector2(0, m.Relative.Y);
        }
    }
}

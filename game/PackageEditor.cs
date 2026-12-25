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
    /// <summary>Offered while there is no package to show.</summary>
    public Action? Choose;
    /// <summary>The kind of unit the package is for, where that is known.</summary>
    public UnitKind? For;
    /// <summary>The enemies it will meet, where those are known. Pieces that cannot matter against them wait behind a button.</summary>
    public IReadOnlyCollection<UnitKind>? Against;
    /// <summary>Leaves a line under every rule for how much it was used, so cards keep their height while a slider moves.</summary>
    public bool ShowsUse;
    /// <summary>Shows only this rule, in large words, and its number as the one thing to change. Null shows the whole package.</summary>
    public (Part Part, int Rule)? Lone;
    /// <summary>Offers to try the package against a range of enemies.</summary>
    public bool Tests;
    /// <summary>An enemy runs the package on show. Changing it makes a copy for that enemy, and what is on the player's keys stays there.</summary>
    public bool Theirs;

    /// <summary>A step that can be taken back: the package as it was before, or something else on the page, which knows itself how to go back and on again.</summary>
    readonly record struct Past(string Was, Action? Back = null, Action? Again = null);
    readonly List<Past> _undo = new(), _redo = new(); string _last = ""; readonly VBoxContainer _head = new(); readonly VBoxContainer _rules = new(); ScrollContainer _scroll = null!; Label _status = null!; IconBtn _undoBtn = null!, _redoBtn = null!;
    readonly Dictionary<(Part, int), Card> _cards = new(); FlagView _flag = null!;
    public static bool Owned(Package p) => Profile.Mine.Contains(p);

    public PackageEditor() { this.AddThemeConstantOverride("separation", 10); }

    public override void _Ready()
    {
        // The flag stays while the header is made anew, so that whoever changes a rule sees it change.
        _flag = new FlagView(() => P, 48, null, FlagLook.Ours, true) { SizeFlagsVertical = SizeFlags.ShrinkBegin }; _flag.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Calls.Show(P); }; var top = new HBoxContainer(); top.AddThemeConstantOverride("separation", 14); AddChild(top.With(_flag, _head.Fill())); _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = SizeFlags.ExpandFill }; AddChild(_scroll.Fill());
        var pad = new MarginContainer().Fill(); pad.AddThemeConstantOverride("margin_right", 12); _scroll.AddChild(pad); pad.AddChild(_rules.Fill()); _rules.AddThemeConstantOverride("separation", 6); Rebuild();
    }

    public void Show(Package? p)
    {
        if (ReferenceEquals(p, P) && p != null) return; P = p; _undo.Clear(); _redo.Clear(); _last = p?.ToJson() ?? ""; if (IsInsideTree()) { Rebuild(); _scroll.ScrollVertical = 0; }
    }

    // The line that a squad was following when a fight went wrong. It stands out for as long as this page is open, also after it was changed or moved.
    FollowedLine? _mark; Package? _markOn; Rule? _marked;
    /// <summary>Goes to a line of the package on show and marks it.</summary>
    public void Mark(FollowedLine l) { if (P == null || l.In(P) is not { } at) return; (_mark, _markOn, _marked) = (l, P, P[at.Part][at.Rule]); Rebuild(); Bring(at); }
    (Part Part, int Rule)? Marked()
    {
        if (_mark == null || !ReferenceEquals(_markOn, P)) return null; foreach (var part in Enum.GetValues<Part>()) if (P![part].FindIndex(r => ReferenceEquals(r, _marked)) is var i and >= 0) return (part, i); if (_mark.In(P!) is not { } at) return null; _marked = P![at.Part][at.Rule]; return at;
    }
    /// <summary>Scrolls to a line once the page has been laid out, and lets it light up.</summary>
    async void Bring((Part, int) at)
    {
        for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); if (!IsInstanceValid(this) || !IsInsideTree() || !_cards.TryGetValue(at, out var c)) return; _scroll.ScrollVertical = (int)Math.Max(0, c.Position.Y - 120); c.Modulate = new(1.7f, 1.6f, 1.4f); c.CreateTween().TweenProperty(c, "modulate", Colors.White, .7f);
    }

    /// <summary>Draws the package again if it was changed somewhere else, so no card is left pointing at a rule that has moved or gone.</summary>
    public bool Reread() { if (P is not { } p || p.ToJson() == _last) return false; P = null; Show(p); return true; }

    // ------------------------------------------------------------------ changes

    /// <summary>Every change goes through here, so a shipped package is copied before its first change and undo always works.</summary>
    void Edit(Action<Package> change, bool done = true, bool rebuild = true)
    {
        if (P == null) return; bool copied = false;
        if (!Owned(P))
        {
            // Keys and plans go by names. Where the player has a package of this name, they mean that one and not the copy in this fight, and nobody who changes an enemy's package wants it for themselves.
            var old = P; bool uses = !Theirs && Profile.Mine.All(m => m.Name != old.Name); var mark = Marked(); P = old.Clone(); if (mark is { } at) (_markOn, _marked) = (P, P[at.Part][at.Rule]); P.Name = Mine(old.Name); P.Note = $"Made from {old.Name}."; Profile.Mine.Add(P); _last = P.ToJson(); copied = true; if (uses) Profile.Replaced(old, P); change(P); Copied?.Invoke(old, P);
        }
        else change(P);
        if (done) Commit(); else Moving?.Invoke();
        if (rebuild) Rebuild(); else { foreach (var c in _cards.Values) c.Check(); if (copied && Lone == null) Head(); } if (copied && Lone == null) Say(Theirs ? $"The original is untouched. This is a copy, {P.Name}, for the enemy." : $"The original is untouched. This is your copy, {P.Name}.{Profile.Seated(P)}");
    }
    void Commit() { string now = P!.ToJson(); if (now != _last) { Did(new(_last)); _last = now; Profile.Save(); Changed?.Invoke(); } Buttons(); }
    void Did(Past step) { _undo.Add(step); _redo.Clear(); }
    /// <summary>Something else on the page was changed, such as the moment of an order. There is one undo for all of it, and it takes back whatever was done last.</summary>
    public void Did(Action back, Action again) { Did(new Past("", back, again)); Buttons(); }
    public void Undo() => Step(_undo, _redo); public void Redo() => Step(_redo, _undo);
    void Step(List<Past> from, List<Past> to)
    {
        if (from.Count == 0) return; var step = from[^1]; if (step.Back == null && P == null) return; from.RemoveAt(from.Count - 1); if (step.Back != null) { to.Add(step); (from == _undo ? step.Back : step.Again!)(); Buttons(); return; }
        to.Add(new(_last)); string was = P!.Name; Overwrite(P, Package.FromJson(step.Was));
        // Another package may have taken the old name since, and two of one name can't be told apart.
        if (P.Name != was) { P.Name = FreeName(P.Name, P); Profile.Renamed(was, P.Name); } _last = P.ToJson(); Profile.Save(); Rebuild(); Changed?.Invoke();
    }
    /// <summary>Replaces the rules, as one step that can be undone.</summary>
    public void Restore(Package other) => Edit(p => Rewrite(p, other));
    /// <summary>Gives a package the rules of another, under its own name.</summary>
    public static void Rewrite(Package p, Package from) { string n = p.Name; Overwrite(p, from); p.Name = n; }
    static void Overwrite(Package p, Package from) { p.Name = from.Name; p.Note = from.Note; foreach (var part in Enum.GetValues<Part>()) { p[part].Clear(); p[part].AddRange(from[part].Select(r => r.Clone())); } p.AloneWithin = from.AloneWithin; }
    static string Mine(string n) => FreeName(n.StartsWith("My ") ? n : "My " + char.ToLowerInvariant(n[0]) + n[1..]);
    public static string FreeName(string want, Package? self = null)
    {
        var all = Shelf.Everything().Concat(Drills.All.Select(d => d.Starter)).Select(p => p.Name).ToHashSet(); bool Taken(string n) => all.Contains(n) || Profile.Mine.Any(m => m != self && m.Name == n); if (!Taken(want)) return want; for (int i = 2; ; i++) if (!Taken($"{want} {i}")) return $"{want} {i}";
    }
    public void Say(string s) { if (_status != null && IsInstanceValid(_status)) _status.Text = s; }

    // ------------------------------------------------------------------ header

    void Buttons() { if (_undoBtn == null || !IsInstanceValid(_undoBtn)) return; _undoBtn.Disabled = _undo.Count == 0; _redoBtn.Disabled = _redo.Count == 0; _undoBtn.QueueRedraw(); _redoBtn.QueueRedraw(); }
    void Head()
    {
        _head.Clear(); _flag.Visible = P != null; if (P == null) return; bool mine = Owned(P); var row = new HBoxContainer(); _head.AddChild(row);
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
        if (Tests) row.AddChild(Ui.Btn("Against everyone", () => AllRoundCard.Open(this, P!, For), 17, "Shows which enemies this package is good and bad against"));
        _undoBtn = new IconBtn(Glyph.Undo, "Undo (Ctrl+Z)", Undo, 38); _redoBtn = new IconBtn(Glyph.Redo, "Redo (Ctrl+Y)", Redo, 38); row.With(_undoBtn, _redoBtn, new IconBtn(Glyph.Copy, "Make a copy of this package", () => { var c = P!.Clone(); c.Name = Owned(P) ? FreeName(P.Name) : Mine(P.Name); if (!Owned(P)) c.Note = $"Made from {P.Name}."; Profile.Mine.Add(c); Profile.Save(); Duplicated?.Invoke(c); }, 38), new IconBtn(Glyph.Share, "Copy this package as text, to share it", () => { ShareCard.Copy(P!); Say("Copied as one line of text. Paste it anywhere to share this package."); }, 38));
        if (mine) row.AddChild(new IconBtn(Glyph.Trash, "Delete this package", AskDelete, 38)); Buttons();
        _status = Ui.Label(mine ? P.Note != "" ? P.Note : "Yours. Changes are saved as you make them." : $"{From(P)} Change anything and you get {(Theirs ? "a copy for this enemy" : "your own copy")}.", 17, Ui.Dim, true); _head.AddChild(_status);
    }
    /// <summary>Where a package comes from that is not the player's own. A fight of the player's, or a friend's, can bring one that nobody else has.</summary>
    static string From(Package p) => PackagePicker.Enemies().Any(e => e.Item1.Name == p.Name) ? "Learned from an enemy." : Shelf.Everything().Concat(Drills.All.Select(d => d.Starter)).Any(x => ShareText.Same(x, p)) ? "Comes with the game." : "Came with this fight.";
    void AskDelete()
    {
        if (P == null) return; var p = P; Modal.Ask(this, $"Delete {p.Name}?", "This cannot be undone.", "Delete it", "Keep it", () => { Profile.Mine.Remove(p); Profile.Save(); Deleted?.Invoke(p); });
    }

    // ------------------------------------------------------------------ rules

    public void Rebuild()
    {
        if (Lone is { } one && P != null && one.Rule < P[one.Part].Count) { _head.Clear(); _rules.Clear(); _cards.Clear(); Alone(one.Part, one.Rule); return; }
        Head(); _rules.Clear(); _cards.Clear(); if (P == null) { _rules.AddChild(Ui.Label(Empty, 19, Ui.Dim, true)); if (Choose != null) _rules.AddChild(new HBoxContainer().With(Ui.Btn("Choose a package", Choose, 20))); return; }
        var key = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore, Text = $"[color=#{AimTint.ToHtml(false)}]Aim[/color] rules pick a target. [color=#{DoTint.ToHtml(false)}][b]Do[/b][/color] rules act. Rules are read from the top, over and over, and the first Do rule that fits is the one the unit follows.{(Sweeps == null ? "" : " Right-click a number to try every value.")}" }; key.AddThemeFontSizeOverride("normal_font_size", 17); key.AddThemeFontSizeOverride("bold_font_size", 17); key.AddThemeColorOverride("default_color", Ui.Dim); _rules.AddChild(key.Fill());
        foreach (var part in Enum.GetValues<Part>()) Section(part);
    }

    /// <summary>One rule as a sentence that can be read from across the room, with its number to drag.</summary>
    void Alone(Part part, int i)
    {
        // The sentence is written round a number that no rule has, and cut there.
        const float mark = 777; var list = P![part].Select(x => x.Clone()).ToList(); var r = P[part][i]; var info = RuleText.Acts[r.Do]; list[i].Value = mark; string[] says = RuleText.Describe(list, i).Split(NumberChip.Text(mark), 2);
        var f = new HFlowContainer().Fill(); f.AddThemeConstantOverride("h_separation", 9); f.AddThemeConstantOverride("v_separation", 6); _rules.AddChild(f);
        void Words(string s) { foreach (string w in s.Split(' ', StringSplitOptions.RemoveEmptyEntries)) { if (w is "," or "." && f.GetChildCount() > 0) continue; var l = Ui.Label(w, 26); l.CustomMinimumSize = new(0, 52); l.VerticalAlignment = VerticalAlignment.Center; f.AddChild(l); } }
        Words(says[0]); var chip = new NumberChip(r.Value, info.Min, info.Max, info.Step, "", 190) { Distance = info.Far }; chip.CustomMinimumSize = new(190, 52); chip.TooltipText = "Drag it"; chip.Moved += (v, done) => Edit(p => p[part][i].Value = v, done, false); f.AddChild(chip); if (says.Length > 1) Words(says[1]);
    }

    void Section(Part part)
    {
        var list = P![part]; var mark = Marked(); var top = new VBoxContainer(); top.AddThemeConstantOverride("separation", 0); _rules.AddChild(new Control { CustomMinimumSize = new(0, 6) }); _rules.AddChild(new HSeparator()); _rules.AddChild(top.With(Ui.Label(RuleGuide.PartTitle(part), 23), Ui.Label(RuleGuide.PartHelp(part), 17, Ui.Dim, true)));
        if (part == Part.LeftAlone && P.AloneLikeAttack) { AloneLine(); return; }
        for (int i = 0; i < list.Count; i++)
        {
            var c = new Card(this, part, i, list[i], RuleText.Lead(list, i), RuleText.Reached(list, i) ? "" : list[i].IsAim ? "Never used: an Aim rule above always finds a target." : "Never reached: a rule above always goes ahead.", Slips.Of(P!, part, i, For, Profile.Tuning)); _rules.AddChild(c); _cards[(part, i)] = c; if (mark == (part, i)) c.Mark($"{_mark!.Who} following this at {Hud.Clock(_mark.At * World.Dt)}.");
        }
        bool full = list.Count >= ShareText.Most; var add = new HBoxContainer(); if (part != Part.Reflexes) add.AddChild(Add("+ Aim rule", AimTint, () => Pick(RuleGuide.Aims, "Which target?", null, a => Kind(a, (asked, t) => Insert(part, a, asked, t))), full)); add.AddChild(Add("+ Do rule", DoTint, () => Pick(RuleGuide.Actions, "What should the unit do?", null, a => Kind(a, (asked, t) => Insert(part, a, asked, t))), full));
        if (part == Part.LeftAlone) add.AddChild(Add("Same as Attack", Ui.Text, () => Edit(p => p.Alone()))); _rules.AddChild(add);
        if (list.Count == 0) add.AddChild(Ui.Label(part == Part.Attack ? "Empty: it just walks up and fights." : part == Part.LeftAlone ? "Empty: it fights whoever comes close." : "Empty.", 17, Ui.Dim, true).Fill());
    }
    static Button Add(string s, Color c, Action a, bool full = false) { var b = Ui.Btn(s, a, 17); b.AddThemeColorOverride("font_color", c); if (full) { b.Disabled = true; b.TooltipText = $"{ShareText.Most} rules are as many as fit."; } return b; }

    void Insert(Part part, Act a, bool asked, UnitKind? kind) => Edit(p =>
    {
        // An aim rule goes with the other aim rules. Either sort goes above the rule that takes every case, where it can still be reached.
        var l = p[part]; var r = RuleGuide.New(a); if (asked) r.Type = kind; int stop = l.FindIndex(x => x.IsAim == r.IsAim && RuleText.Closes(x)); l.Insert(stop >= 0 ? stop : r.IsAim ? l.FindLastIndex(x => x.IsAim) + 1 : l.Count, r);
    });

    void Pick(RuleGuide.Group<Act>[] groups, string title, Act? now, Action<Act> got) => Browse(title, null, 1180, 3, groups, x => RuleText.DescribeAct(RuleGuide.New(x)), x => RuleGuide.Suits(For, x) && RuleGuide.Matters(Against, x) && RuleGuide.Usual(x), x => x == now, got, null);
    void PickCond(Cond? now, Action<Cond> got, Action? remove) => Browse("Only when...", "Numbers and unit types can be changed afterwards.", 1640, 4, RuleGuide.Conditions, x => RuleText.Describe(RuleGuide.New(x)), x => RuleGuide.Suits(For, x) && RuleGuide.Matters(Against, x) && RuleGuide.Usual(x), x => x == now, got, remove);

    /// <summary>Pieces that name a kind of unit ask for it right away, so nobody has to find out that the word can be clicked.</summary>
    void Kind(Act a, Action<bool, UnitKind?> got) { if (a is Act.AimType or Act.MendType) Kinds(null, false, k => got(true, k)); else if (a == Act.AimAttackers) Kinds(null, true, k => got(true, k), "Any friend", true); else got(false, null); }
    void Kind(Cond c, Action<bool, UnitKind?> got) { if (c == Cond.TargetIs) Kinds(null, false, k => got(true, k)); else if (c is Cond.FriendWithin or Cond.FriendAttacked) Kinds(null, true, k => got(true, k), "Any friend", true); else got(false, null); }
    void Kinds(UnitKind? now, bool any, Action<UnitKind?> got, string anybody = "Any enemy", bool fresh = false)
    {
        bool ours = anybody != "Any enemy"; var m = new Modal("Which kind of unit?", null, 520); var g = new GridContainer { Columns = 2 }; m.Body.AddChild(g); void One(string s, UnitKind? k, bool on) { var b = Modal.Choice(s, "", () => { m.Close(); got(k); }, on, null, k, ours ? 0 : 1); b.CustomMinimumSize = new(240, 0); g.AddChild(b.Fill()); } if (any) One(anybody, null, !fresh && now == null); foreach (var k in ours ? RuleGuide.Kinds.Append(UnitKind.Decoy) : RuleGuide.Kinds) One(k.ToString(), k, !fresh && now == k); m.On(this);
    }

    /// <summary>A card with every piece of one sort, grouped. Pieces for special plans, and those that do nothing for the unit or the fight at hand, wait behind a button.</summary>
    void Browse<T>(string title, string? sub, float width, int n, RuleGuide.Group<T>[] groups, Func<T, string> says, Func<T, bool> suits, Func<T, bool> isNow, Action<T> got, Action? remove)
    {
        var m = new Modal(title, sub, width); if (remove != null) m.Body.AddChild(new HBoxContainer().With(Ui.Btn("Remove this condition", () => { m.Close(); remove(); })));
        var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 18); m.Tall(row); var foot = new HBoxContainer(); m.Body.AddChild(foot); bool all = false; Fill(); m.On(this);
        void Fill()
        {
            row.Clear(); foot.Clear(); var cols = new VBoxContainer[n]; var tall = new float[n]; for (int i = 0; i < n; i++) { cols[i] = new VBoxContainer().Fill(); cols[i].AddThemeConstantOverride("separation", 6); row.AddChild(cols[i]); } int hidden = 0;
            foreach (var g in groups)
            {
                var show = g.Pieces.Where(x => all || suits(x.Kind) || isNow(x.Kind)).ToArray(); hidden += g.Pieces.Length - show.Length; if (show.Length == 0) continue; int c = Array.IndexOf(tall, tall.Min()); var cap = Skin.Cap(g.Name); if (tall[c] > 0) { cap.CustomMinimumSize = new(0, 34); cap.VerticalAlignment = VerticalAlignment.Bottom; } cols[c].AddChild(cap); tall[c] += 1.4f;
                foreach (var x in show) { string t = x.Title != "" ? x.Title : says(x.Kind); var k = x.Kind; cols[c].AddChild(Modal.Choice(char.ToUpperInvariant(t[0]) + t[1..], x.Help, () => { m.Close(); got(k); }, isNow(k))); tall[c] += MathF.Ceiling(t.Length * 34f * n / width / 3.4f) + MathF.Ceiling(x.Help.Length * 30f * n / width / 3.4f) + .7f; }
            }
            foot.Visible = hidden > 0; if (hidden > 0) foot.AddChild(Ui.Btn($"Show everything ({hidden} more)", () => { all = true; Fill(); }, 16));
        }
    }

    /// <summary>Marks how many units are following each rule at this instant, and how much each was used over the whole fight.</summary>
    public void Light(Dictionary<(Part, int), int>? now, Dictionary<(Part Part, int Rule), float>? use)
    {
        foreach (var (k, c) in _cards) c.Light(now?.GetValueOrDefault(k) ?? 0, use == null ? null : use.GetValueOrDefault(k));
    }

    /// <summary>What each rule turned out to be worth, as far as it has been measured. Null while that is not known.</summary>
    public void Show(Worth? w, bool goal) { foreach (var ((part, i), c) in _cards) c.Show(w?.Known.FirstOrDefault(x => x.Part == part && x.Rule == i), goal); }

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
        readonly PackageEditor _e; readonly Part _part; readonly int _i; readonly Color _tint, _edge; readonly Label _use = Ui.Label("", 16, Ui.Dim); readonly Label _worth = Ui.Label("", 16, Ui.Dim), _slip = Ui.Label("", 16, Ui.Accent, true); Worth.Of? _of; readonly bool _on; bool _near; static Vector2 _pointer = new(-1, -1); readonly List<Control> _offs = new(); RuleTruth? _truth; readonly VBoxContainer _conds = new(); int _lit = -1; float? _share = -1; bool _drag; float _dragY;
        Rule R => _e.P![_part][_i];
        public Card(PackageEditor e, Part part, int i, Rule r, string lead, string unused, string slip)
        {
            _e = e; _part = part; _i = i; _on = r.On; _tint = r.IsAim ? AimTint : DoTint; _edge = r.IsAim ? AimTint : Ui.Quiet; Style(false); MouseFilter = MouseFilterEnum.Pass; int last = e.P![part].Count - 1;
            var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 8); AddChild(row);
            var grip = new Control { CustomMinimumSize = new(16, 32), MouseDefaultCursorShape = CursorShape.Drag, TooltipText = "Drag to reorder", SizeFlagsVertical = SizeFlags.ShrinkCenter }; grip.Draw += () => IconBtn.Paint(grip, Glyph.Grip, grip.Size / 2, 9, Ui.Dim); grip.GuiInput += Grab; row.AddChild(grip);
            var kind = Ui.Label(r.IsAim ? "Aim" : "Do", 17, _tint); kind.CustomMinimumSize = new(34, 0); row.AddChild(kind);
            var mid = new VBoxContainer().Fill(); mid.AddThemeConstantOverride("separation", 2); row.AddChild(mid); var flow = new HFlowContainer().Fill(); flow.AddThemeConstantOverride("h_separation", 5); flow.AddThemeConstantOverride("v_separation", 4); mid.AddChild(flow); if (!_on) flow.Modulate = new(1, 1, 1, .4f);
            Words(flow, r, lead); if (unused != "" && _on) mid.AddChild(Ui.Label(unused, 16, Ui.Bad)); _slip.CustomMinimumSize = new(300, 0); _slip.Visible = slip != ""; _slip.Text = slip; mid.AddChild(_slip); _conds.AddThemeConstantOverride("separation", 1); _conds.Visible = false; mid.AddChild(_conds); _use.Visible = e.ShowsUse; _use.Text = " "; _use.AutowrapMode = TextServer.AutowrapMode.WordSmart; _use.CustomMinimumSize = new(300, 0); mid.AddChild(_use); MinimumSizeChanged += Settle;
            var tools = new HBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkBegin }; tools.AddThemeConstantOverride("separation", 0); var side = new VBoxContainer(); side.AddThemeConstantOverride("separation", 0); row.AddChild(side.With(tools, _worth)); _worth.SizeFlagsVertical = SizeFlags.Expand | SizeFlags.ShrinkEnd; tools.SizeFlagsHorizontal = SizeFlags.ShrinkEnd; _worth.HorizontalAlignment = HorizontalAlignment.Right; _worth.MouseFilter = MouseFilterEnum.Pass; _worth.Visible = e.ShowsUse; _worth.Text = " "; var up = new IconBtn(Glyph.Up, "Move up", () => Move(_i - 1), 28) { Disabled = i == 0 }; var down = new IconBtn(Glyph.Down, "Move down", () => Move(_i + 1), 28) { Disabled = i == last };
            tools.With(new IconBtn(_on ? Glyph.On : Glyph.Off, _on ? "Turn this rule off" : "Turn this rule on", () => _e.Edit(p => p[_part][_i].On = !p[_part][_i].On), 34), up, down, new IconBtn(Glyph.Copy, "Copy this rule", () => _e.Edit(p => p[_part].Insert(_i + 1, p[_part][_i].Clone())), 28) { Disabled = last + 1 >= ShareText.Most }, new IconBtn(Glyph.Trash, "Delete this rule", () => _e.Edit(p => p[_part].RemoveAt(_i)), 28));
        }
        /// <summary>Wrapped text only knows its height once it has a width, so the list is laid out once more after a card changes.</summary>
        void Settle() { if (_drag || !IsInsideTree()) return; Callable.From(() => { if (IsInstanceValid(this) && !_drag) (GetParent() as Container)?.QueueSort(); }).CallDeferred(); }
        // The crosses for removing a condition only show while the pointer is on this rule.
        public override void _Input(InputEvent e) { if (e is InputEventMouse m) _pointer = m.Position; }
        public override void _Process(double dt) { bool near = _offs.Count > 0 && Modal.Top == null && GetGlobalRect().HasPoint(_pointer); if (near == _near) return; _near = near; foreach (var x in _offs) x.Visible = near; }
        void Style(bool lit) { var b = Ui.Box(lit ? Ui.Lit : Ui.Raised, 8, 5, lit ? Ui.Accent : Ui.Line); b.BorderWidthLeft = 5; b.BorderColor = lit ? Ui.Accent : _edge with { A = _on ? .8f : .25f }; b.ContentMarginLeft = 8; b.BorderWidthTop = b.BorderWidthRight = b.BorderWidthBottom = lit ? 1 : 0; AddThemeStyleboxOverride("panel", b); }

        public void Explain(RuleTruth? t)
        {
            if (ReferenceEquals(t, _truth)) return; _truth = t; _conds.Clear(); _conds.Visible = false; _lit = -1; if (t == null) { _use.Text = " "; return; }
            if (t.Conds.Length > 0) foreach (var row in WhyPanel.Rows(R, t)) { _conds.AddChild(row); _conds.Visible = true; }
            Style(t.Verdict is Verdict.Followed or Verdict.Picked); _use.Text = t.Why == "" ? " " : t.Why; _use.AddThemeColorOverride("font_color", WhyPanel.Tint(t.Verdict));
        }
        /// <summary>Shows that this is the line a squad was following when it went wrong.</summary>
        public void Mark(string said) { Style(true); _use.Visible = true; _use.Text = said; _use.AddThemeColorOverride("font_color", Ui.Accent); }
        /// <summary>A number was changed without building the list again, so what was said about it may be old.</summary>
        public void Check() { string s = Slips.Of(_e.P!, _part, _i, _e.For, Profile.Tuning); if (s == _slip.Text) return; _slip.Text = s; _slip.Visible = s != ""; }
        /// <summary>What the fight looks like without this rule.</summary>
        public void Show(Worth.Of? x, bool goal)
        {
            if (x is { Verdict: Worth.Side.Nothing, On: true } && _share is <= 0) x = null; // "Not used in this fight" already says it.
            if (ReferenceEquals(x, _of)) return; _of = x; _worth.Text = x?.Label ?? " "; _worth.TooltipText = x?.Tip(goal) ?? ""; _worth.AddThemeColorOverride("font_color", x == null || x.Verdict == Worth.Side.Nothing || x.Verdict == Worth.Side.Hurts && !x.Clear ? Ui.Quiet.Lightened(.25f) : x.Verdict == Worth.Side.Helps ? Ui.Good : x.On ? Ui.Bad : Ui.Dim);
        }
        public void Light(int units, float? share)
        {
            if (_truth != null) return;
            if (units == _lit && share == _share) return; if ((units > 0) != (_lit > 0)) Style(units > 0); _lit = units; _share = share; 
            string much = share is not { } s || !_on ? " " : s <= 0 ? "Not used in this fight" : s < .01f ? "Hardly used" : $"In use {s * 100:0}% of the time"; _use.Text = units > 0 ? $"{much}   Now: {units} unit{(units == 1 ? "" : "s")}" : much; _use.AddThemeColorOverride("font_color", units > 0 ? Ui.Accent : Ui.Dim);
        }

        void Words(HFlowContainer f, Rule r, string lead)
        {
            int said = 0; for (int k = 0; k < r.When.Count; k++)
            {
                var c = r.When[k]; if (c.Kind == Cond.Always) continue; int at = k; f.AddChild(Word(said++ == 0 ? "If" : "and"));
                Sentence(f, RuleText.Conds[c.Kind].Text, RuleText.Conds[c.Kind], Ui.Text, () => _e.PickCond(c.Kind, x => _e.Kind(x, (asked, t) => _e.Edit(p => { var fresh = RuleGuide.New(x); if (asked) fresh.Type = t; p[_part][_i].When[at] = fresh; })), () => _e.Edit(p => p[_part][_i].When.RemoveAt(at))), c.Value, c.Within, c.Type, true,
                    (v, done) => _e.Edit(p => p[_part][_i].When[at].Value = v, done, false), (v, done) => _e.Edit(p => p[_part][_i].When[at].Within = v, done, false), t => _e.Edit(p => p[_part][_i].When[at].Type = t), at); // It hangs on the corner of the condition's last word, so it takes no room in the sentence.
                var off = new IconBtn(Glyph.Close, "Remove this condition", () => _e.Edit(p => p[_part][_i].When.RemoveAt(at)), 20) { Visible = false, ZIndex = 2 }; off.AddThemeStyleboxOverride("normal", Ui.Box(Ui.Ink, 2, 10, Ui.Line)); off.AddThemeStyleboxOverride("hover", Ui.Box(Ui.Hover, 2, 10, Ui.Accent)); _offs.Add(off); f.GetChild(f.GetChildCount() - 1).AddChild(off); off.SetAnchorsPreset(LayoutPreset.TopRight); (off.OffsetLeft, off.OffsetTop, off.OffsetRight, off.OffsetBottom) = (-8, -9, 12, 11);
            }
            // What the action itself needs is written out like a condition, but it comes and goes with the action.
            var act = RuleText.Acts[r.Do]; void ToAct(string s, Action? pick) => Sentence(f, s, act, pick == null ? Ui.Text : _tint, pick, r.Value, 0, r.Type, r.Do == Act.AimAttackers, (v, done) => _e.Edit(p => p[_part][_i].Value = v, done, false), (_, _) => { }, t => _e.Edit(p => p[_part][_i].Type = t), -1);
            foreach (var n in RuleText.Needs(r)) { f.AddChild(Word(said++ == 0 ? "If" : "and")); ToAct(n.Text, null); }
            var more = new Button { Text = said == 0 ? "+ if" : "+ and if", FocusMode = FocusModeEnum.None, TooltipText = "Add a condition", Visible = r.When.Count < ShareText.Most }; Link(more, Ui.Dim); more.AddThemeFontSizeOverride("font_size", 16); more.Pressed += () => { Sfx.Play("click"); _e.PickCond(null, x => _e.Kind(x, (asked, t) => _e.Edit(p => { var fresh = RuleGuide.New(x); if (asked) fresh.Type = t; p[_part][_i].When.Add(fresh); })), null); };
            if (said > 0) f.AddChild(Word("then")); else if (lead is "Always" or "Otherwise") f.AddChild(Word(lead));
            string does = RuleText.ActText(r); ToAct(said == 0 && lead is "" or "Never" ? Up(does) : does, () => _e.Pick(r.IsAim ? RuleGuide.Aims : RuleGuide.Actions, r.IsAim ? "Which target?" : "What should the unit do?", r.Do, a => _e.Kind(a, (asked, t) => _e.Edit(p => { var x = p[_part][_i]; var fresh = RuleGuide.New(a); x.Do = a; x.Value = fresh.Value; x.Type = asked ? t : fresh.Type; if (!RuleText.CanKeep(a)) x.For = 0; }))));
            // Following a rule for a while is for later: a quiet link after the action, and only once the rule has a condition.
            var stay = !RuleText.CanKeep(r.Do) || (r.For <= 0 && r.When.All(c => c.Kind == Cond.Always)) ? null : new HBoxContainer(); stay?.AddThemeConstantOverride("separation", 5);
            void Keep(float v) => _e.Edit(p => p[_part][_i].For = v);
            if (stay != null && r.For <= 0) { var b = new Button { Text = "+ keep at it", FocusMode = FocusModeEnum.None, TooltipText = "Go on doing this for a few seconds, even if the conditions stop being true" }; Link(b, Ui.Dim); b.AddThemeFontSizeOverride("font_size", 16); b.Pressed += () => { Sfx.Play("click"); Keep(RuleText.Keep.Default); }; stay.AddChild(b); }
            else if (stay != null)
            {
                var k = RuleText.Keep; var chip = new NumberChip(r.For, k.Min, k.Max, k.Step, ""); chip.Moved += (v, done) => _e.Edit(p => p[_part][_i].For = v, done, false);
                stay.With(Word("and keep at it for"), chip, Word("seconds"), new IconBtn(Glyph.Trash, "Weigh the rule again every moment", () => Keep(0), 24));
            }
            f.AddChild(more); if (stay != null) f.AddChild(stay);
        }
        static string Up(string s) => char.ToUpperInvariant(s[0]) + s[1..];

        /// <summary>Lays out a phrase: its words open the list of choices, numbers are sliders, unit types open a list of kinds. Without a list to open, the words are plain.</summary>
        void Sentence(HFlowContainer f, string text, RuleText.Info info, Color color, Action? pick, float value, float within, UnitKind? type, bool any, Action<float, bool> setV, Action<float, bool> setW, Action<UnitKind?> setT, int cond)
        {
            void Ask(bool wide, float min, float max, float step, string unit)
            {
                var spot = new Sweep.Spot(_part, _i, cond, wide); _e.Sweeps!(new(spot, RuleText.Kinds(Up(text).Replace(wide ? "{w}" : "{v}", "___").Replace("{v}", NumberChip.Text(R.When.Count > cond && cond >= 0 ? R.When[cond].Value : R.Value)).Replace("{w}", NumberChip.Text(cond >= 0 ? R.When[cond].Within : 0)), type), min, max, step, unit, spot.Get(_e.P!), v => _e.Edit(p => spot.Set(p, v))));
            }
            string s = text;
            while (s.Length > 0)
            {
                int at = s.IndexOf('{'); string words = (at < 0 ? s : s[..at]).Trim();
                if (words != "" && pick == null) f.AddChild(Word(words, color)); else if (words != "") { var b = new Button { Text = words, FocusMode = FocusModeEnum.None, TooltipText = "Click to change" }; Link(b, color, cond < 0); b.Pressed += () => { Sfx.Play("click"); pick!(); }; f.AddChild(b); } if (at < 0) break;
                int end = s.IndexOf('}', at); string tag = s[(at + 1)..end]; s = s[(end + 1)..]; string unit = ""; if (s.StartsWith('%')) { unit = "%"; s = s[1..]; }
                if (tag == "v") { var c = new NumberChip(value, info.Min, info.Max, info.Step, unit) { Distance = info.Far }; c.Moved += setV; if (_e.Sweeps != null) c.Sweep = () => Ask(false, info.Min, info.Max, info.Step, unit); f.AddChild(c); }
                else if (tag == "w") { var c = new NumberChip(within, 1, 14, .5f) { Distance = true }; c.Moved += setW; if (_e.Sweeps != null) c.Sweep = () => Ask(true, 1, 14, .5f, ""); f.AddChild(c); }
                else { var b = new Button { Text = RuleText.KindWord(tag, type), FocusMode = FocusModeEnum.None, TooltipText = "Choose a kind of unit" }; b.AddThemeStyleboxOverride("normal", Ui.Box(Ui.Ink, 4, 5, Ui.Line)); b.AddThemeStyleboxOverride("hover", Ui.Box(Ui.Ink, 4, 5, Ui.Accent)); b.Pressed += () => { Sfx.Play("click"); _e.Kinds(type, any, setT, tag[0] is 'f' or 'k' ? "Any friend" : "Any enemy"); }; f.AddChild(b); }
            }
        }
        static Label Word(string s, Color? c = null) { var l = Ui.Label(s, 18, c ?? Ui.Dim); l.CustomMinimumSize = new(0, 32); l.VerticalAlignment = VerticalAlignment.Center; return l; }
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

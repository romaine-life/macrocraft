using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>All packages in one place, over whatever is on screen. In a fight that allows it, also what is on the four keys.</summary>
public partial class PackagesScreen : CanvasLayer
{
    static PackagesScreen? _open; readonly PackageEditor _edit = new(); readonly VBoxContainer _list = new(); HBoxContainer _keys = null!; Label _note = null!; Button? _restart; bool _was, _changed; BattleScreen? _battle; Package? _now;
    /// <summary>Puts it away if it is open.</summary>
    public static new void Hide() { if (_open != null) _open.Shut(); }
    public static void Toggle() { if (_open != null) _open.Shut(); else Main.I.AddChild(_open = new PackagesScreen()); }

    public override void _Ready()
    {
        Layer = 40; ProcessMode = ProcessModeEnum.Always; _was = GetTree().Paused; GetTree().Paused = true; _battle = Main.I.Current as BattleScreen; var back = new ColorRect { Color = Ui.Ink, Theme = Ui.Theme }; AddChild(back.Full()); var pad = new MarginContainer(); foreach (var s in new[] { "left", "right" }) pad.AddThemeConstantOverride("margin_" + s, 60); pad.AddThemeConstantOverride("margin_top", 30); pad.AddThemeConstantOverride("margin_bottom", 30); back.AddChild(pad.Full()); var page = new VBoxContainer(); page.AddThemeConstantOverride("separation", 14); pad.AddChild(page);
        var words = new VBoxContainer().Fill(); words.AddThemeConstantOverride("separation", 0); page.AddChild(new HBoxContainer().With(words.With(Ui.Label("Packages", 40), Ui.Label("A package is what your units do without being told: when they attack, when they're left alone, and by reflex.", 19, Ui.Dim, true)), new IconBtn(Glyph.Close, "Close (F4)", Shut, 46)));
        if (_battle != null) { var p = new PanelContainer(); p.AddThemeStyleboxOverride("panel", Skin.Plate(12)); page.AddChild(p.With(_keys = new HBoxContainer())); _keys.AddThemeConstantOverride("separation", 12); }
        var body = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill }; body.AddThemeConstantOverride("separation", 24); page.AddChild(body); var pad2 = new MarginContainer().Fill(); pad2.AddThemeConstantOverride("margin_right", 14); _list.AddThemeConstantOverride("separation", 6); body.AddChild(new ScrollContainer { CustomMinimumSize = new(520, 0), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }.With(pad2.With(_list.Fill())));
        var right = new PanelContainer().Fill(); right.AddThemeStyleboxOverride("panel", Skin.Plate(18)); body.AddChild(right.With(_edit)); _edit.Empty = "Choose a package on the left to read or change it."; _edit.Tests = true; if (_battle is { } fight) { var ours = fight.Sc.Squads.Where(s => s.Team == 0 && s.Kind.IsSoldier()).Select(s => s.Kind).Distinct().ToList(); _edit.For = ours.Count == 1 && !fight.Sc.Economy ? ours[0] : null; _edit.Against = fight.Sc.Economy ? null : fight.Sc.Squads.Where(s => s.Team == 1).Select(s => s.Kind).ToHashSet(); }
        _edit.Changed += () => { _changed = true; Names(); Note(); }; _edit.Copied += (old, now) => { _now = now; if (_battle is { Sc.CanEdit: true } b) { var slots = Profile.SlotsFor(b.Sc); for (int i = 0; i < 4; i++) if (slots[i]?.Name == old.Name) Profile.SetSlot(b.Sc, i, now); } List(); Keys(); }; _edit.Duplicated += p => { Choose(p); }; _edit.Deleted += _ => { _changed = true; Choose(Profile.Mine.FirstOrDefault()); };
        Choose(_battle != null ? Profile.SlotsFor(_battle.Sc).FirstOrDefault(p => p != null) : Profile.Mine.FirstOrDefault() ?? PackagePicker.Shipped()[0]);
    }
    void Choose(Package? p) { _now = p; _edit.Show(p); List(); Keys(); }
    void Names() { List(); Keys(); }

    void List()
    {
        _list.Clear(); void Group(string s) => _list.AddChild(Skin.Cap(s)); void One(Package p, string help) => _list.AddChild(Modal.Choice(p.Name, help, () => Choose(p), ReferenceEquals(p, _now) || p.Name == _now?.Name));
        // What this fight uses comes first, so the package the player came to change is never out of sight.
        var here = _battle == null ? new List<Package>() : Profile.SlotsFor(_battle.Sc).Concat(_battle.Sc.Given).Where(p => p != null).Select(p => p!).DistinctBy(p => p.Name).ToList(); bool Rest(Package p) => here.All(h => h.Name != p.Name); if (here.Count > 0) { Group("In this fight"); foreach (var p in here) One(p, p.Note); }
        Group("Yours"); _list.AddChild(Modal.Choice("+ New package", "", () => { var p = new Package { Name = PackageEditor.FreeName("New package"), Attack = { new(Act.AimNearest), new(Act.Shoot) } }; Profile.Mine.Add(p); Profile.Save(); Choose(p); }, false, Ui.Good)); _list.AddChild(Modal.Choice("+ Paste a package", "", () => ShareCard.Paste(this, p => Choose(p)), false, Ui.Good)); foreach (var p in Profile.Mine.Where(Rest)) One(p, p.Note);
        Group("From the game"); foreach (var p in PackagePicker.Shipped().Where(Rest)) One(p, p.Note); var foes = PackagePicker.Enemies(); if (foes.Count > 0) { Group("Learned from enemies"); foreach (var (p, from) in foes) One(p, $"{p.Note} From {from}."); }
    }

    void Keys()
    {
        if (_battle == null) return; _keys.Clear(); var sc = _battle.Sc; if (!sc.CanEdit) { _keys.AddChild(Ui.Label($"{sc.Title} hands you its packages. From fight 5 on you can bring your own.", 19, Ui.Accent)); return; }
        _keys.AddChild(Ui.Label($"Your keys in {sc.Title}", 19)); var slots = Profile.SlotsFor(sc); for (int i = 0; i < 4; i++) { int k = i; var b = Ui.Btn($"{Game.Keys.Map.Cap("package" + (i + 1))}   {slots[i]?.Name ?? "empty"}", () => PackagePicker.Open(this, $"Package on {Game.Keys.Map.Cap("package" + (k + 1))}", null, slots[k], p => { Profile.SetSlot(sc, k, p); _changed = true; Choose(p ?? _now); Note(); }), 18); b.CustomMinimumSize = new(210, 0); b.ClipText = true; _keys.AddChild(b); }
        _keys.AddChild(_note = Ui.Label("", 18, Ui.Accent, true).Fill()); _restart = null; Note();
    }
    void Note() { if (_battle is not { Sc.CanEdit: true }) return; _note.Text = !_changed ? "" : _battle.Started ? "Takes effect when you start the fight over." : "Ready when you close this."; if (_changed && _battle.Started && (_restart == null || !IsInstanceValid(_restart))) _keys.AddChild(_restart = Ui.Btn("Start over now", () => { var s = _battle.Sc; Shut(); Main.I.Fight(s, true); })); }

    void Shut() { _open = null; GetTree().Paused = _was; Profile.Save(); if (_battle is { Started: false } b && _changed && IsInstanceValid(b)) Main.I.Fight(b.Sc); (Main.I.Current as LabScreen)?.Reread(); QueueFree(); }
    public override void _Input(InputEvent e) { if (Modal.Top == null && !TuningPanel.Showing && e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape or Key.F4 }) { GetViewport().SetInputAsHandled(); Shut(); } }
}

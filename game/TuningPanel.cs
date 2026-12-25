using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Every tunable number in the game, in one place. F10 opens it from anywhere.</summary>
public partial class TuningPanel : CanvasLayer
{
    static TuningPanel? _open; readonly VBoxContainer _rows = new(); readonly VBoxContainer _groups = new(); readonly Label _count = Ui.Label("", 18, Ui.Dim); string _find = "", _group = "Battle"; bool _onlyChanged, _was; string _before = ""; readonly List<(TuningEntry E, Action Refresh)> _live = new(); LineEdit _search = null!; Button _reset = null!;
    public static bool Showing => _open != null;
    public static void Toggle() { if (_open != null) _open.Shut(); else Main.I.AddChild(_open = new TuningPanel()); }

    public override void _Ready()
    {
        Layer = 90; ProcessMode = ProcessModeEnum.Always; _was = GetTree().Paused; GetTree().Paused = true; _before = Profile.Tuning.ToJson(); var back = new ColorRect { Color = new(.03f, .04f, .05f, .8f), Theme = Ui.Theme }; AddChild(new Page(back)); var card = new PanelContainer(); card.AddThemeStyleboxOverride("panel", Skin.Plate(24)); back.AddChild(card.Full()); card.OffsetTop = 28; card.OffsetBottom = -28; back.Resized += Sides; Sides();
        // A narrow window gives up its margins first, or nothing would be left for the sliders.
        void Sides() { float side = Math.Clamp((back.Size.X - 1420) / 2, 28, 250); card.OffsetLeft = side; card.OffsetRight = -side; }
        var page = new VBoxContainer(); page.AddThemeConstantOverride("separation", 14); card.AddChild(page); page.AddChild(Modal.Head("Tuning", "Every number in the game. Changes apply to the next fight or lab run, for both sides.", Shut, "F10"));
        _search = new LineEdit { PlaceholderText = "Search, for example: rifle reload", ClearButtonEnabled = true }.Fill(); _search.TextChanged += s => { _find = s.Trim(); Fill(); }; var only = new CheckButton { Text = "Only changed", FocusMode = Control.FocusModeEnum.None }; only.Toggled += on => { _onlyChanged = on; Fill(); }; page.AddChild(new HBoxContainer().With(_search, only, _count, _reset = Ui.Btn("Reset all", ResetAll)));
        var body = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill }; body.AddThemeConstantOverride("separation", 22); page.AddChild(body); _groups.AddThemeConstantOverride("separation", 6); var side = new MarginContainer().Fill(); side.AddThemeConstantOverride("margin_right", 12); body.AddChild(new ScrollContainer { CustomMinimumSize = new(226, 0), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }.With(side.With(_groups.Fill()))); var pad = new MarginContainer().Fill(); pad.AddThemeConstantOverride("margin_right", 16); _rows.AddThemeConstantOverride("separation", 4); body.AddChild(new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }.Fill().With(pad.With(_rows.Fill()))); Fill(); _search.GrabFocus();
    }
    static bool IsChanged(TuningEntry e) => MathF.Abs(e.Get() - e.Default) > e.Step * .01f;
    static string Num(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    float _wide; // As wide as the longest name, so that every slider starts at the same place.
    void ResetAll() { int n = Profile.Tuning.Entries().Count(IsChanged); if (n == 0) return; Modal.Ask(this, "Reset every number?", $"{n} {(n == 1 ? "number goes" : "numbers go")} back to normal.", "Reset all", "Keep them", () => { foreach (var e in Profile.Tuning.Entries()) e.Set(e.Default); Fill(); }); }

    void Fill()
    {
        var all = Profile.Tuning.Entries(); _wide = MathF.Ceiling(all.Max(e => MenuParts.Width(ThemeDB.FallbackFont, e.Label, 18))) + 10; _live.Clear(); _groups.Clear(); _rows.Clear();
        foreach (var g in all.GroupBy(e => e.Group)) { int n = g.Count(IsChanged); bool on = _find == "" && !_onlyChanged && g.Key == _group; var b = Ui.Btn(g.Key + (n > 0 ? $"  ({n})" : ""), () => { _group = g.Key; if (_find != "") { _find = ""; _search.Text = ""; } Fill(); }, 18); b.Alignment = HorizontalAlignment.Left; if (on || n > 0) b.AddThemeColorOverride("font_color", Ui.Accent); if (on) Skin.On(b); _groups.AddChild(b); }
        var words = _find.Split(' ', StringSplitOptions.RemoveEmptyEntries); var show = all.Where(e => (!_onlyChanged || IsChanged(e)) && (words.Length > 0 ? words.All(w => (e.Group + " " + e.Label).Contains(w, StringComparison.OrdinalIgnoreCase)) : _onlyChanged || e.Group == _group)).ToList(); string last = "";
        foreach (var e in show) { if (e.Group != last) { last = e.Group; _rows.AddChild(Ui.Label(e.Group, 23)); } Row(e); } if (show.Count == 0) _rows.AddChild(Ui.Label(_onlyChanged ? "Nothing has been changed." : "Nothing matches that search.", 19, Ui.Dim)); Count();
    }
    void Count() { int n = Profile.Tuning.Entries().Count(IsChanged); _count.Text = n == 0 ? "" : $"{n} changed"; _count.Visible = n > 0; _count.AddThemeColorOverride("font_color", n == 0 ? Ui.Dim : Ui.Accent); _reset.Disabled = n == 0; }

    void Row(TuningEntry e)
    {
        var name = Ui.Label(e.Label, 18); name.CustomMinimumSize = new(_wide, 36); name.VerticalAlignment = VerticalAlignment.Center; var s = new HSlider { MinValue = e.Min, MaxValue = e.Max, Step = e.Step, Value = e.Get(), FocusMode = Control.FocusModeEnum.None, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, Scrollable = false, CustomMinimumSize = new(160, 0) }.Fill();
        var v = Ui.Label("", 19); v.CustomMinimumSize = new(76, 0); v.HorizontalAlignment = HorizontalAlignment.Right; var d = Ui.Label($"normally {Num(e.Default)}", 16, Ui.Dim); d.CustomMinimumSize = new(140, 0); IconBtn r = null!; r = new IconBtn(Glyph.Undo, "Back to normal", () => { e.Set(e.Default); s.SetValueNoSignal(e.Default); Now(); Heads(); }, 34); _rows.AddChild(new HBoxContainer().With(name, s, v, d, r));
        void Now() { bool c = IsChanged(e); v.Text = Num(e.Get()); v.AddThemeColorOverride("font_color", c ? Ui.Accent : Ui.Text); name.AddThemeColorOverride("font_color", c ? Ui.Accent : Ui.Text); d.Modulate = new(1, 1, 1, c ? 1 : 0); r.Disabled = !c; r.Modulate = new(1, 1, 1, c ? 1 : 0); Count(); }
        s.ValueChanged += x => { e.Set((float)x); Now(); }; s.DragEnded += _ => Heads(); Now();
    }
    // Refreshing the group list alone keeps the slider under the mouse alive.
    void Heads() { var all = Profile.Tuning.Entries().GroupBy(e => e.Group).ToList(); for (int i = 0; i < all.Count && i < _groups.GetChildCount(); i++) { int n = all[i].Count(IsChanged); var b = (Button)_groups.GetChild(i); b.Text = all[i].Key + (n > 0 ? $"  ({n})" : ""); if (n > 0) b.AddThemeColorOverride("font_color", Ui.Accent); else if (all[i].Key != _group) b.RemoveThemeColorOverride("font_color"); } }

    /// <summary>Whatever behind this panel shows a fight or a number shows it as it is now.</summary>
    void Shut() { _open = null; GetTree().Paused = _was; Profile.Save(); QueueFree(); if (Profile.Tuning.ToJson() == _before) return; (Main.I.Current as LabScreen)?.Retuned(); (Main.I.Current as MakerScreen)?.Retuned(); PackagesScreen.Retuned(); GuideScreen.Retuned(); }
    public override void _Input(InputEvent e) { if (Modal.Top == null && e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape or Key.F10 }) { GetViewport().SetInputAsHandled(); Shut(); } }
}

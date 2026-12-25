using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Everything a player may want different on this PC, on one page. A change works at once, is saved, and has a way back to normal.</summary>
public partial class SettingsPage : Sheet
{
    const float Column = 700, Knob = 336; static readonly Options Usual = new() { Desk = .7f, Cover = Cover.Window, Letters = Options.Fitting };
    readonly List<Action> _show = new(); readonly List<(Func<bool> Off, Action Back)> _rows = new(); Label? _speed; double _next; Button _reset = null!; List<Action>? _undo;
    static Options S => Profile.I.Set;
    public SettingsPage() : base("Settings", null!) { }

    public override void _Ready()
    {
        var root = new Control { Theme = Ui.Theme }; AddChild(root.Full()); root.AddChild(Ui.Dimmed(Close).Full());
        var mid = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; root.AddChild(new Page(mid)); var card = new PanelContainer(); card.AddThemeStyleboxOverride("panel", Skin.Plate(24)); mid.AddChild(card);
        var page = new VBoxContainer(); page.AddThemeConstantOverride("separation", 18); card.AddChild(page); page.AddChild(Modal.Head("Settings", null, Close));
        var cols = new HBoxContainer(); cols.AddThemeConstantOverride("separation", 56); page.AddChild(cols); VBoxContainer Col() { var v = new VBoxContainer { CustomMinimumSize = new(Column, 0) }; v.AddThemeConstantOverride("separation", 9); cols.AddChild(v); return v; }

        var a = Col(); Part(a, "Picture");
        a.AddChild(Pick("Window", () => "Alt+Enter switches from anywhere.", [("Window", Cover.Window), ("Borderless", Cover.Borderless), ("Full screen", Cover.Full)], () => Options.Shown, TryCover, Cover.Window));
        a.AddChild(Pick("Picture quality", Speed, [("Low", Detail.Low), ("Medium", Detail.Medium), ("High", Detail.High)], () => S.Detail, x => S.Detail = x, Usual.Detail, l => _speed = l));
        var test = Ui.Btn("Test this PC", () => { Visible = false; AddChild(new SpeedTest(() => { Visible = true; Did(); })); }, 17); test.CustomMinimumSize = new(Knob, 0); a.AddChild(Row("Find the best quality", () => SpeedTest.Found is { } r ? $"Low {r[0].Frames:0}, medium {r[1].Frames:0}, high {r[2].Frames:0} a second." : "Plays a big fight for 12 seconds.", test, null, null));
        a.AddChild(Pick("Most frames a second", () => "Fewer keeps a laptop cool and quiet.", [("30", 30), ("60", 60), ("120", 120), ("144", 144), ("No limit", 0)], () => S.Cap, x => S.Cap = x, Usual.Cap));
        a.AddChild(Flip("Wait for the screen", () => "No torn pictures. Also called VSync.", () => S.Sync, x => S.Sync = x, Usual.Sync));
        Part(a, "Easier on the eyes");
        a.AddChild(Pick("Words and buttons", () => "Large helps on a small screen.", [("Small", Letters.Small), ("Normal", Letters.Normal), ("Large", Letters.Large)], () => S.Letters ?? Letters.Normal, x => S.Letters = x, Usual.Letters ?? Letters.Normal));
        a.AddChild(Pick("Colours", () => S.Eyes switch { Eyes.RedGreen => "If red and green look alike to you.", Eyes.BlueYellow => "If blue and green look alike to you.", _ => "Pick what you tell apart best." }, [("Usual", Eyes.Usual), ("Red-green", Eyes.RedGreen), ("Blue-yellow", Eyes.BlueYellow)], () => S.Eyes, x => S.Eyes = x, Usual.Eyes)); a.AddChild(new Swatches());
        a.AddChild(Pick("Shaking and flashing", () => S.Calm ? "Nothing shakes or blinks." : "Blasts are bright and shake the view.", [("Full", false), ("Less", true)], () => S.Calm, x => S.Calm = x, Usual.Calm));

        var b = Col(); Part(b, "Sound");
        b.AddChild(Slide("All sound", () => "", () => S.Loud, x => S.Loud = x, Usual.Loud, 0, 1)); b.AddChild(Slide("Music", () => "", () => Music.Volume, x => Music.Volume = x, .5f, 0, 1));
        b.AddChild(Slide("Battle", () => "Shots, blasts and horns.", () => Sfx.Volume, x => Sfx.Volume = x, .7f, 0, 1)); b.AddChild(Slide("Buttons and warnings", () => "Clicks, orders, and squads being hit.", () => S.Desk, x => S.Desk = x, Usual.Desk, 0, 1));
        b.AddChild(Slide("Package calls", () => S.Calls > 0 ? "Every package has a call of its own." : "Off. A package key only makes its thud.", () => S.Calls, x => S.Calls = x, Usual.Calls, 0, 1, () => Calls.Blow(Macrocraft.Sim.Packages.Kite())));
        var listen = Ui.Btn("Listen", () => Main.I.OpenSheet(ListenSheet.Open()), 17); listen.CustomMinimumSize = new(Knob, 0); b.AddChild(Row("Every sound by itself", () => "Hear them all and mark the good and the bad.", listen, null, null));
        Part(b, "Playing");
        b.AddChild(Slide("Scroll speed", () => "How fast the view moves.", () => S.Scroll, x => S.Scroll = x, Usual.Scroll, .4f, 2)); b.AddChild(Flip("Scroll at the edge", () => "When the mouse touches the side.", () => Profile.I.EdgeScroll, x => Profile.I.EdgeScroll = x, true));
        b.AddChild(Flip("Pause when you leave", () => "A fight waits until you are back.", () => S.PauseAway, x => S.PauseAway = x, Usual.PauseAway));
        b.AddChild(Flip("Hold a number to borrow a squad", () => S.Visits ? "Let go, and your old squad is back." : "Off. A number picks for good.", () => S.Visits, x => S.Visits = x, Usual.Visits));
        b.AddChild(Flip("Rivals at the table", () => "They come to the table before and after a fight.", () => S.Guest, x => S.Guest = x, Usual.Guest));
        var keys = Ui.Btn("Change keys", () => Main.I.OpenSheet(KeysSheet.Open()), 17); keys.CustomMinimumSize = new(Knob, 0); b.AddChild(Row("Keys", () => "Every key can be a different one.", keys, null, null));

        _reset = Ui.Btn("Put everything back to normal", Reset, 17); _reset.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; page.AddChild(new HBoxContainer().With(_reset, new Control().Fill(), MenuParts.Go(Close, 230, 54, () => ("Done", "Esc", true, 0)).Also(b => b.SetMeta("says", "Done")))); Show_(); PageTurn.In(root);
    }

    // ------------------------------------------------------------------ the parts of a row

    static void Part(VBoxContainer v, string name) { if (v.GetChildCount() > 0) v.AddChild(new Control { CustomMinimumSize = new(0, 6) }); v.AddChild(MenuParts.Small(name, MenuParts.Steel, 17)); v.AddChild(new ColorRect { Color = Ui.Line, CustomMinimumSize = new(0, 1) }); }

    /// <summary>Its name, a line about it, a way back that shows only when there is something to go back from, and what changes it.</summary>
    Control Row(string name, Func<string> says, Control knob, Func<bool>? off, Action? back, Action<Label>? line = null)
    {
        var words = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }.Fill(); words.AddThemeConstantOverride("separation", -1); words.AddChild(Ui.Label(name, 18)); var sub = Ui.Label(says(), 17, Ui.Dim); if (says() != "") words.AddChild(sub); else sub.Free(); if (IsInstanceValid(sub)) { line?.Invoke(sub); _show.Add(() => sub.Text = says()); }
        var undo = new IconBtn(Glyph.Undo, "Back to normal", () => { back?.Invoke(); Did(); }, 32); if (off != null) { _rows.Add((off, back!)); _show.Add(() => { undo.Disabled = !off(); undo.Modulate = new(1, 1, 1, off() ? 1 : 0); undo.MouseFilter = off() ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore; }); } else undo.Modulate = new(1, 1, 1, 0);
        knob.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; var row = new HBoxContainer { CustomMinimumSize = new(0, 50) }; row.AddThemeConstantOverride("separation", 10); return row.With(words, undo, knob);
    }
    Control Pick<T>(string name, Func<string> says, (string Word, T Is)[] all, Func<T> now, Action<T> set, T usual, Action<Label>? line = null)
    {
        var keys = new HBoxContainer { CustomMinimumSize = new(Knob, 0) }; keys.AddThemeConstantOverride("separation", 3); var same = EqualityComparer<T>.Default;
        foreach (var (word, value) in all) { var b = Ui.Btn(word, () => { set(value); Did(); }, 17).Fill(); keys.AddChild(b); _show.Add(() => { bool on = same.Equals(now(), value); MenuParts.Stand(b, on, false); foreach (var c in new[] { "font_color", "font_hover_color" }) b.AddThemeColorOverride(c, on ? Ui.Accent : c == "font_color" ? Ui.Text : Colors.White); }); }
        return Row(name, says, keys, () => !same.Equals(now(), usual), () => set(usual), line);
    }
    Control Flip(string name, Func<string> says, Func<bool> now, Action<bool> set, bool usual) => Pick(name, says, [("Off", false), ("On", true)], now, set, usual);
    Control Slide(string name, Func<string> says, Func<float> now, Action<float> set, float usual, float lo, float hi, Action? heard = null)
    {
        var h = new HSlider { MinValue = lo, MaxValue = hi, Step = .05, Value = now(), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, FocusMode = Control.FocusModeEnum.None }.Fill(); var n = Ui.Label("", 17); n.CustomMinimumSize = new(58, 0); n.HorizontalAlignment = HorizontalAlignment.Right; bool quiet = false;
        h.ValueChanged += x => { if (quiet) return; set((float)x); Options.Apply(); if (heard != null) heard(); else Sfx.Play("click"); Show_(); }; h.DragEnded += _ => Did(); _show.Add(() => { quiet = true; h.Value = now(); quiet = false; n.Text = $"{now() * 100:0}%"; });
        var both = new HBoxContainer { CustomMinimumSize = new(Knob, 0) }; both.AddThemeConstantOverride("separation", 10); return Row(name, says, both.With(h, n), () => MathF.Abs(now() - usual) > .01f, () => set(usual));
    }

    // ------------------------------------------------------------------ what happens

    void Show_() { foreach (var s in _show) s(); bool any = _rows.Any(r => r.Off()); _reset.Text = any || _undo == null ? "Put everything back to normal" : "Undo: bring my settings back"; _reset.Disabled = !any && _undo == null; }
    void Did() { _undo = null; Options.Apply(); Profile.Save(); Show_(); }
    void Reset()
    {
        if (_undo is { } mine) { foreach (var u in mine) u(); Did(); return; }
        float music = Music.Volume, battle = Sfx.Volume; bool edge = Profile.I.EdgeScroll; var was = System.Text.Json.JsonSerializer.Serialize(S); var cover = Options.Shown; foreach (var (off, back) in _rows) if (off()) back(); Did();
        _undo = [() => { Music.Volume = music; Sfx.Volume = battle; Profile.I.EdgeScroll = edge; Profile.I.Set = System.Text.Json.JsonSerializer.Deserialize<Options>(was)!; if (cover != Options.Shown) TryCover(cover); }]; Show_();
    }
    /// <summary>A window mode can leave a screen black. So the new one has to be kept by hand, or it goes away by itself.</summary>
    void TryCover(Cover to)
    {
        var was = Options.Shown; if (to == was) return; if (to == Cover.Window) { Options.Keep(to); return; } Options.Put(to); var m = new Modal("Keep this?", null, 440); bool keep = false; var left = new Countdown(10, n => $"It goes back by itself in {n} second{(n == 1 ? "" : "s")}.", m.Close);
        m.Body.With(left, new HBoxContainer().With(Ui.Btn("Keep it (Enter)", () => { keep = true; m.Close(); }).Fill(), Ui.Btn("Go back (Esc)", m.Close).Fill())); m.Closed += () => { if (keep) Options.Keep(to); else Options.Put(was); if (IsInstanceValid(this) && IsInsideTree()) Show_(); }; m.On(this);
    }
    static string Speed() => $"{Engine.GetFramesPerSecond():0} frames a second right now.";
    public override void _Process(double dt) { if ((_next -= dt) > 0) return; _next = .5; if (_speed != null) _speed.Text = Speed(); Show_(); }
}

/// <summary>A line that counts the seconds down and then does something.</summary>
public partial class Countdown : Label
{
    readonly Func<int, string> _says; readonly Action _end; double _left;
    public Countdown(double seconds, Func<int, string> says, Action end) { _left = seconds; _says = says; _end = end; ProcessMode = ProcessModeEnum.Always; Text = says((int)seconds); AddThemeColorOverride("font_color", Ui.Dim); }
    public override void _Process(double dt) { _left -= dt; Text = _says(Math.Max(1, (int)Math.Ceiling(_left))); if (_left <= 0) { SetProcess(false); _end(); } }
}

/// <summary>What the chosen colours are for: both sides as they stand on the table and on a map, health, and the four package keys.</summary>
public partial class Swatches : HBoxContainer
{
    public Swatches()
    {
        AddThemeConstantOverride("separation", 12); foreach (int team in new[] { 0, 1 }) { AddChild(Ui.Portrait(UnitKind.Rifle, team, 46)); AddChild(Ui.Portrait(UnitKind.Brawler, team, 46)); }
        var c = new Control { CustomMinimumSize = new(0, 46) }.Fill(); AddChild(c); c.Draw += () =>
        {
            var f = ThemeDB.FallbackFont; var r = new System.Random(4); var map = new Rect2(0, 0, 92, 46); c.DrawRect(map, new("10150f")); c.DrawRect(map, Ui.Line, false); for (int i = 0; i < 9; i++) { c.DrawRect(new(8 + r.Next(24), 6 + r.Next(30), 5, 5), Ui.MineMap); c.DrawRect(new(54 + r.Next(26), 6 + r.Next(30), 5, 5), Ui.TheirsMap); }
            float x = 108; foreach (var (share, k) in new[] { (1f, Ui.Good), (.55f, Ui.Fair), (.25f, Ui.Bad) }) { c.DrawRect(new(x, 8, 58, 8), Colors.Black); c.DrawRect(new(x + 1, 9, 56 * share, 6), k); x += 66; }
            x = 108; for (int i = 0; i < 4; i++) { c.DrawString(f, new(x + 6, 42), "QWER"[i].ToString(), HorizontalAlignment.Left, -1, 19, Ui.Slots[i]); x += 49; }
        };
    }
}

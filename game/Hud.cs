using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Puts the pieces of the battle display together. Each piece draws itself.</summary>
public partial class Hud : Control
{
    readonly BattleScreen _b; readonly CenterContainer _center = new(); BriefPanel _brief = null!; Control? _end; readonly Portraits _faces = new(); Label _say = null!; float _sayFor;
    TopBar _top = null!; SelectionPanel _sel = null!; CommandCard _card = null!; SquadTabs _tabs = null!; RulePanel _rules = null!; TipPanel _tip = null!; ReplayBar _replay = null!; ReplayActions _act = null!;
    public Hud(BattleScreen b) { _b = b; }
    public static string Clock(float t) => $"{(int)t / 60}:{(int)t % 60:00}";

    public override void _Ready()
    {
        this.Full(); MouseFilter = MouseFilterEnum.Ignore; Theme = Ui.Theme; AddChild(_faces);
        this.With(_top = new(_b), _tabs = new(_b), _sel = new(_b, _faces), _card = new(_b), _rules = new(_b), new Minimap(_b), _replay = new(_b), _act = new(_b), _tip = new(_b, _tabs, _sel, _card));
        _say = Ui.Label("", 20); AddChild(_say); /* Over the squads, and never under the rules beside them. */ _say.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide); _say.OffsetLeft = Grid.MidLeft; _say.OffsetRight = -Grid.Edge - Grid.CardWide - Grid.Gap; _say.OffsetTop = -330; _say.OffsetBottom = -300; _say.HorizontalAlignment = HorizontalAlignment.Center; _say.AddThemeColorOverride("font_shadow_color", new(0, 0, 0, .9f)); _say.AddThemeConstantOverride("shadow_outline_size", 6); _say.Modulate = Colors.Transparent;
        _center.MouseFilter = MouseFilterEnum.Ignore; AddChild(_center.Full()); AddChild(_brief = new(_b)); AddChild(new CastPlate(_b)); Refresh();
    }

    public void Refresh()
    {
        _brief.Tick(0); _replay.Visible = _act.Visible = _b.Replaying; _card.Visible = _sel.Visible = !_b.Replaying && !_b.Over; _tabs.Visible = _b.Replaying || !_b.Over;
        if (_end != null && (_b.Replaying || !_b.Over)) { _end.QueueFree(); _end = null; }
    }

    /// <summary>A short line over the squads, for things that need saying once.</summary>
    public void Say(string s, float secs = 2.2f) { _say.Text = s; _sayFor = secs; }
    /// <summary>A line worth reading that can wait until nothing more urgent is being said.</summary>
    public void Hint(string? s) { if (s != null) { _hint = s; _hintFor = 7; } }
    string _hint = ""; float _hintFor;
    /// <summary>Nothing is being said, so there is room for something that can wait for another day.</summary>
    public bool Quiet => _sayFor <= 0 && _hintFor <= 0;
    /// <summary>Somebody tried to give an order on pause. The first time in a pause it is said in words, and after that the line at the top lights up.</summary>
    public void OrdersWait() { if (_top.Nudge()) Say($"Orders wait until you go on: {Keys.Map.Cap("pause")}", 3); Sfx.Play("manual", .6f); }

    public void Tick(float dt)
    {
        _sayFor -= dt; if (_b.Over || _b.Replaying) _hintFor = 0; bool hint = _sayFor <= 0 && _hintFor > 0; if (hint) { _hintFor -= dt; _say.Text = _hint; } _say.Modulate = new(1, 1, 1, Math.Clamp((hint ? _hintFor : _sayFor) / .4f, 0, 1)); if (_b.Replaying) _replay.Tick(); _b.Rulers.Clear(); _tip.Tick(dt); _rules.Tick(dt, _tip); _brief.Tick(dt); if (BasePanel.Now is { } bp && !_b.Replaying && !_b.Over) { _card.Visible = !bp.CardUp; _sel.Visible = !bp.InfoUp; }
        // Messages step up above a tip that is in their place.
        float low = _tip.Visible && _tip.OffsetLeft < Size.X / 2 + 300 ? Math.Max(300, Size.Y - _tip.GlobalPosition.Y + 10) : 300; _say.OffsetBottom = -low; _say.OffsetTop = -low - 30;
    }

    public void ShowEnd(bool won)
    {
        Refresh(); if (_b.Sc.FullBase) { _center.AddChild(_end = SkirmishScreen.End(_b, won)); return; }
        // In place of the squads and orders, so the last clash stays in view above it.
        var m = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore }; m.AddThemeConstantOverride("margin_bottom", (int)Grid.Edge); void Clear() { bool tight = Size.X < 1000 + 2 * Grid.MidLeft; m.AddThemeConstantOverride("margin_left", tight ? (int)Grid.MidLeft : 0); m.AddThemeConstantOverride("margin_right", tight ? (int)Grid.Edge : 0); } Clear(); m.Resized += Clear; /* Beside the small map when there is no room in the middle. */ AddChild(new Page(m)); m.AddChild(new EndPanel(_b, won) { SizeFlagsHorizontal = SizeFlags.ShrinkCenter, SizeFlagsVertical = SizeFlags.ShrinkEnd }); _end = m;
    }

    /// <summary>Where the result starts, or the squads if there is none.</summary>
    public float EndTop => _end is MarginContainer m && m.GetChildCount() > 0 && m.GetChild(0) is Control { Size.Y: > 0 } p ? p.GetGlobalRect().Position.Y : Size.Y - Grid.Edge - Grid.Tall - Grid.TabTall;

    /// <summary>Where whatever stands on the right starts: the rules, one unit's reasons, a tip, or the orders if there is none of those.</summary>
    public float CardTop => _rules.Visible ? _rules.GlobalPosition.Y : WhyPanel.Showing ? WhyPanel.Top : _tip.Visible && _tip.GetGlobalRect().End.X > Size.X - Grid.Edge - Grid.CardWide ? _tip.GlobalPosition.Y : Size.Y - Grid.Edge - Grid.Tall;

    public void OpenMenu() { if (_b.Over && !_b.Replaying) _b.Back(); else _b.AddChild(new PausePanel(_b)); }
}

/// <summary>Along the top: which fight and how long, the balance of strength, and money if there is a base.</summary>
public partial class TopBar : Drawn
{
    public TopBar(BattleScreen b) : base(b) { SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide); OffsetBottom = 80; MouseFilter = MouseFilterEnum.Ignore; }
    string? _wave; float _fresh, _lit; bool _nudged;
    public override void _Process(double d) { base._Process(d); if (!B.Paused) { _fresh -= (float)d / 4; _nudged = false; } _lit = Math.Max(0, _lit - (float)d * 2); }
    /// <summary>Lights up what it says about the pause. True the first time in each pause.</summary>
    public bool Nudge() { _lit = 1; bool first = !_nudged; _nudged = true; return first; }
    /// <summary>Not here yet: their colour, but only in slanted lines.</summary>
    void Stripes(Rect2 r)
    {
        DrawRect(r, Ui.Theirs.Darkened(.72f)); const float gap = 8; float h = r.Size.Y;
        for (float x = r.Position.X - h; x < r.End.X; x += gap) { float a = Math.Max(x, r.Position.X), b = Math.Min(x + h, r.End.X); if (b > a) DrawLine(new(a, r.End.Y - (a - x)), new(b, r.End.Y - (b - x)), Ui.Theirs, 2, true); }
    }
    public override void _Draw()
    {
        var f = B.Counted; float t = B.ClockTick * World.Dt, e = Grid.Edge; string go = $"{Keys.Map.Cap("pause")} to go on", sub = B.Replaying ? "Replay" : B.Planning ? $"Give your orders. {go}" : B.Paused ? $"Paused. {go}" : B.TookOverAt != null ? "Practice" : "";
        float a = Wide(B.Sc.Title, 20), s = sub == "" ? 0 : Wide(sub, 16) + 22; Back(new(e, 10, a + 96 + s, 38)); Text(new(e + 14, 36), Clock(t), 20, Colors.White); Text(new(e + 76, 36), B.Sc.Title, 20, Ui.Text); if (sub != "") { if (_lit > 0) DrawRect(new(e + 88 + a, 14, s, 30), Ui.Accent with { A = .4f * _lit * Options.Flash }); Text(new(e + 98 + a, 35), sub, 16, B.Paused && !B.Replaying ? Ui.Accent.Lerp(Colors.White, _lit) : Ui.Dim); }
        static string Clock(float t) => Hud.Clock(t);
        // In a whole game the enemy's strength is something to find out, so what has been seen of them stands here instead.
        if (B.World.FullBase && !B.Replaying) { Money(e); return; }
        // The tug of war: how much fighting strength is left on each side, with heads counted at the ends. Waves still to come hold the far end, striped, so the bar is only ever all yours once it is over.
        B.Waves.At(f.Tick); float w = 420, x = Size.X / 2 - w / 2, more = B.Waves.Strength(B.World.T), sum = f.Strength0 + f.Strength1 + more, k = sum <= 0 ? .5f : f.Strength0 / sum, late = sum <= 0 ? 0 : more / sum; string wave = B.Waves.Say(); Back(new(x - 48, 10, w + 96, wave == "" ? 38 : 61)); DrawRect(new(x, 24, w * k, 10), Ui.Mine); DrawRect(new(x + w * k, 24, w * (1 - k), 10), Ui.Theirs);
        if (late > 0) Stripes(new(x + w * (1 - late), 24, w * late, 10)); DrawRect(new(x + w / 2 - .5f, 19, 1.5f, 20), Colors.White); if (wave != "") { if (wave != _wave) { _fresh = _wave == null ? 0 : 1; _wave = wave; } Text(new(Size.X / 2, 61), wave, 18, Ui.Text.Lerp(Ui.Accent, Math.Clamp(_fresh * 3, 0, 1)), -1, HorizontalAlignment.Center); }
        int us = 0, them = 0; for (int i = 0; i < f.Units.Length; i++) if (f.Units[i].Kind.IsSoldier()) { if (f.Units[i].Team == 0) us++; else them++; } Text(new(x - 12, 36), us.ToString(), 19, Ui.MinePale, -1, HorizontalAlignment.Right); Text(new(x + w + 12, 36), them.ToString(), 19, Ui.TheirsPale);
        Money(e);
    }
    void Money(float e)
    {
        if (B.Sc.Economy) { string m = BasePanel.Summary(B); float mw = Wide(m, 20); Back(new(Size.X - e - mw - 28, 10, mw + 28, 38)); Text(new(Size.X - e - 14, 36), m, 20, Ui.Accent, -1, HorizontalAlignment.Right); if (BasePanel.MoneyTint(B) is var c && c != Ui.Accent) Text(new(Size.X - e - 14 - mw, 36), m.Split("    ")[0], 20, c); }
    }
}

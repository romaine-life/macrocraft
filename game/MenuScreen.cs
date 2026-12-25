using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Main menu: the campaign down the left, with a battle playing itself out on the table behind it.</summary>
public partial class MenuScreen : Control
{
    World _w = null!; BattleView _view = null!; Frame _a = null!, _b = null!; double _acc; float _over; int _demo; Label _title = null!, _text = null!, _record = null!; Button _go = null!; Scenario _pick = null!; readonly List<(Button B, Scenario S)> _rows = new(); Node3D? _stage;

    /// <summary>A fight opens once the one before it has been won, or straight away if everything is unlocked.</summary>
    public static bool Open(int i) => i == 0 || Profile.I.UnlockAll || Profile.I.Won.Contains(Campaign.All[i].Id) || Profile.I.Won.Contains(Campaign.All[i - 1].Id);

    public override void _Ready()
    {
        this.Full(); Theme = Ui.Theme; Demo();
        var shade = new TextureRect { Texture = new GradientTexture2D { Width = 256, Height = 4, Gradient = new Gradient { Colors = [Ui.Ink with { A = .97f }, Ui.Ink with { A = .9f }, Ui.Ink with { A = .12f }], Offsets = [0, .42f, .8f] } }, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = MouseFilterEnum.Ignore }; AddChild(shade.Full());
        var margin = new MarginContainer(); foreach (var m in new[] { "margin_left", "margin_top", "margin_bottom" }) margin.AddThemeConstantOverride(m, 56); AddChild(margin.Full());
        var cols = new HBoxContainer(); cols.AddThemeConstantOverride("separation", 36); margin.AddChild(cols);
        var left = new VBoxContainer { CustomMinimumSize = new(430, 0) }; left.AddThemeConstantOverride("separation", 5); cols.AddChild(left);
        left.AddChild(Ui.Label("Macrocraft", 62)); left.AddChild(Ui.Label("Write how your army fights. Then be somewhere else.", 18, Ui.Dim)); left.AddChild(new Control { CustomMinimumSize = new(0, 14) });
        int next = 0; for (int i = 0; i < Campaign.All.Count; i++) if (Open(i)) next = i;
        for (int i = 0; i < Campaign.All.Count; i++)
        {
            var s = Campaign.All[i]; bool open = Open(i), won = Profile.I.Won.Contains(s.Id);
            var b = Ui.Btn($"{i + 1}   {s.Title}", () => Pick(s), 20); b.Alignment = HorizontalAlignment.Left; b.Disabled = !open; b.CustomMinimumSize = new(0, 46);
            if (won) { var tick = Ui.Label("Won", 15, Ui.Good); b.AddChild(tick); tick.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterRight); tick.GrowHorizontal = GrowDirection.Begin; tick.OffsetRight = -14; tick.OffsetLeft = -14; }
            left.AddChild(b); _rows.Add((b, s));
        }
        left.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill }); var tools = new HBoxContainer(); left.AddChild(tools); foreach (var t in Tools()) tools.AddChild(t);
        var right = new VBoxContainer { CustomMinimumSize = new(400, 0), SizeFlagsVertical = SizeFlags.ShrinkCenter }; right.AddThemeConstantOverride("separation", 14); cols.AddChild(right);
        right.With(_title = Ui.Label("", 38), _text = Ui.Label("", 20, null, true), _record = Ui.Label("", 17, Ui.Dim, true), _go = Ui.Btn("Fight", () => Main.I.Fight(_pick), 26)); _go.CustomMinimumSize = new(200, 58); _go.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        Pick(Campaign.All[next]);
    }

    IEnumerable<Button> Tools()
    {
        if (!Profile.I.UnlockAll && Campaign.All.Count(s => Profile.I.Won.Contains(s.Id)) < Campaign.All.Count - 1) yield return Ui.Btn("Unlock every fight", () => { Profile.I.UnlockAll = true; Profile.Save(); Main.I.ShowMenu(); }, 18, "Open the whole campaign without winning in order.");
        foreach (var m in Mode.All) yield return Ui.Btn(m.Name, () => Main.I.Show(m.Open()), 18, m.Help);
        yield return Ui.Btn("Packages", PackagesScreen.Toggle, 18, "Read and edit your packages (F4)."); yield return Ui.Btn("Tuning", TuningPanel.Toggle, 18, "Every number in the game (F10).");
        yield return Ui.Btn("Controls", () => Main.I.OpenSheet(Sheet.Controls())); yield return Ui.Btn("Settings", () => Main.I.OpenSheet(Sheet.Settings()));
        yield return Ui.Btn("Quit", () => { Profile.Save(); GetTree().Quit(); });
    }

    void Pick(Scenario s)
    {
        _pick = s; _title.Text = s.Title; _text.Text = s.Brief;
        _record.Text = Profile.I.Best.TryGetValue(s.Id, out var t) ? $"Won. Fastest: {t:0} seconds." : Profile.I.LostTo.Contains(s.Id) ? "Lost so far. The enemy will be exactly the same." : s.CanEdit ? "You can use any of your own packages here." : "You'll be given what you need.";
        foreach (var (b, x) in _rows) if (x == s) b.AddThemeColorOverride("font_color", Ui.Accent); else b.RemoveThemeColorOverride("font_color");
    }

    void Demo()
    {
        if (_stage != null) { RemoveChild(_stage); _stage.QueueFree(); } AddChild(_stage = new Node3D()); MoveChild(_stage, 0);
        // Fights that show off a package at work, one after another.
        var shows = new (string Id, Package P)[] { ("overrun", Packages.Kite()), ("ring", Packages.Encircle()), ("the-bet", Packages.Sidestep()), ("short-leash", Packages.Kite()) }; var (id, p) = shows[_demo++ % shows.Length];
        var s = Campaign.All.First(x => x.Id == id); _w = s.Build(Profile.Tuning.Clone(), 1, 0, q => q.Team == 0 ? p : q.Package); _w.NoFog = true;
        _w.Issue(new(0, OrderKind.Attack, _w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray(), new(s.Width * .7f, s.Height / 2))); _stage.AddChild(_view = new BattleView()); _view.SetUp(s); _view.Zoom = 23; _view.Focus = new(s.Width * .3f - 5.5f, s.Height / 2); _a = _b = Frame.Of(_w); _over = 0;
    }

    public override void _Process(double d)
    {
        float dt = (float)Math.Min(d, .1); _acc += dt * .8f; while (_acc >= World.Dt) { _acc -= World.Dt; _w.Step(); _a = _b; _b = Frame.Of(_w); _view.Play(_b, false); }
        // Frame the action to the right of the menu.
        var c = _b.Units.Length > 0 ? _b.Units.Aggregate(System.Numerics.Vector2.Zero, (x, u) => x + u.Pos) / _b.Units.Length : default; _view.Focus = _view.Focus.Lerp(new(c.X - 5.5f, c.Y), Math.Min(1, dt * 1.5f)); _view.Draw(_a, _b, (float)(_acc / World.Dt), dt, true);
        if (_w.Winner >= 0 && (_over += dt) > 3) Demo();
    }
}

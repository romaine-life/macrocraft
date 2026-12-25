using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>The fights for after the campaign: the list on the left, the chosen one with its map on the right.</summary>
public partial class ChallengesScreen : Control
{
    static string? _last; Scenario _pick = null!; readonly List<(Button B, Scenario S)> _rows = new(); MapPicture _map = null!; readonly HBoxContainer _faces = new(); Label _title = null!, _text = null!, _army = null!, _record = null!;
    public static bool Has(Scenario? s) => s != null && Challenges.All.Any(x => x.Id == s.Id);
    /// <summary>The list as it should look on the way out of a fight: that fight picked, or the next one to win if it is beaten. Nothing for fights from elsewhere.</summary>
    public static ChallengesScreen? After(Scenario? s) { if (!Has(s)) return null; _last = Profile.I.Won.Contains(s!.Id) ? null : s.Id; return new(); }

    public override void _Ready()
    {
        this.Full(); Theme = Ui.Theme; AddChild(new ColorRect { Color = Ui.Ink }.Full()); var pad = new MarginContainer(); foreach (var s in new[] { "left", "right" }) pad.AddThemeConstantOverride("margin_" + s, 60); foreach (var s in new[] { "top", "bottom" }) pad.AddThemeConstantOverride("margin_" + s, 40); AddChild(pad.Full());
        var page = new VBoxContainer(); page.AddThemeConstantOverride("separation", 26); pad.AddChild(page); int won = Challenges.All.Count(s => Profile.I.Won.Contains(s.Id));
        page.AddChild(new HBoxContainer().With(Head("Harder fights", $"For after the campaign. Every one has a catch, and no single package gets you through them all. {won} of {Challenges.All.Count} won."), Top("Packages (F4)", PackagesScreen.Toggle), Top("Main menu", Main.I.ShowMenu)));
        var cols = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill }; cols.AddThemeConstantOverride("separation", 40); page.AddChild(cols);
        var list = new VBoxContainer { CustomMinimumSize = new(630, 0) }; list.AddThemeConstantOverride("separation", 5); cols.AddChild(list); var abouts = new List<Label>();
        for (int i = 0; i < Challenges.All.Count; i++)
        {
            var s = Challenges.All[i]; var b = Ui.Btn($"{i + 1}   {s.Title}", () => Pick(s), 21); b.Alignment = HorizontalAlignment.Left; b.CustomMinimumSize = new(0, 44); b.SizeFlagsVertical = SizeFlags.ExpandFill; list.AddChild(b); _rows.Add((b, s));
            // Every fight says what it is about, so the list reads as so many different things to do.
            var about = Ui.Label(s.GoalName, 16, Ui.Dim); b.AddChild(about); about.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterLeft); about.GrowHorizontal = GrowDirection.End; abouts.Add(about);
            bool done = Profile.I.Won.Contains(s.Id); if (!done && !Profile.I.LostTo.Contains(s.Id)) continue; var tick = Ui.Label(done ? "Won" : "Lost so far", 16, done ? Ui.Good : Ui.Dim); b.AddChild(tick); tick.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterRight); tick.GrowHorizontal = GrowDirection.Begin; tick.OffsetRight = tick.OffsetLeft = -16;
        }
        // They all start in one column, just past the longest title.
        float past = _rows.Max(r => r.B.GetCombinedMinimumSize().X) + 10; foreach (var a in abouts) a.OffsetLeft = a.OffsetRight = past;
        var card = new PanelContainer().Fill(); card.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel, 28, 2, Ui.Line)); cols.AddChild(card); var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 16); card.AddChild(v);
        var go = Ui.Btn("Fight", () => Main.I.Fight(_pick), 28); go.CustomMinimumSize = new(240, 62); go.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        v.With(_title = Ui.Label("", 40), _text = Ui.Label("", 22, null, true), _army = Ui.Label("", 19, Ui.Dim, true), _faces, _map = new MapPicture(Challenges.All[0]) { SizeFlagsVertical = SizeFlags.ExpandFill }, new HBoxContainer().With(go, new Control { CustomMinimumSize = new(12, 0) }, _record = Ui.Label("", 19, Ui.Dim, true).Fill())); _record.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        Pick(Challenges.All.FirstOrDefault(s => s.Id == _last) ?? Challenges.All.FirstOrDefault(s => !Profile.I.Won.Contains(s.Id)) ?? Challenges.All[0]);
    }
    public static Control Head(string t, string sub) { var v = new VBoxContainer().Fill(); v.AddThemeConstantOverride("separation", 0); return v.With(Ui.Label(t, 46), Ui.Label(sub, 20, Ui.Dim, true)); }
    public static Button Top(string s, Action a) { var b = Ui.Btn(s, a, 18); b.SizeFlagsVertical = SizeFlags.ShrinkCenter; return b; }

    void Pick(Scenario s)
    {
        _pick = s; _last = s.Id; _title.Text = s.Title; _text.Text = s.Brief; _map.Show(s); _faces.Clear(); _faces.AddChild(Ui.Army(s.Squads.Where(q => q.Team == 0 && (q.Kind.IsSoldier() || q.Porter)).GroupBy(q => q.Kind).Select(g => (g.Key, g.Sum(q => q.Count))), 0, 56)); _army.Text = "You have " + MapPicture.Army(s.Squads.Where(q => q.Team == 0 && q.Kind.IsSoldier() || q.Porter)) + ".";
        _record.Text = Profile.I.Best.TryGetValue(s.Id, out var t) ? $"Won. Fastest: {t:0} seconds." : Profile.I.LostTo.Contains(s.Id) ? "Lost so far. The enemy will do exactly the same again." : "You can bring any package you like.";
        foreach (var (b, x) in _rows) if (x == s) b.AddThemeColorOverride("font_color", Ui.Accent); else b.RemoveThemeColorOverride("font_color");
    }
    public override void _UnhandledKeyInput(InputEvent e) { if (Modal.Top == null && e is InputEventKey { Pressed: true, Echo: false } k && k.Keycode is Key.Enter or Key.Escape) { GetViewport().SetInputAsHandled(); if (k.Keycode == Key.Enter) Main.I.Fight(_pick); else Main.I.ShowMenu(); } }
}

using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Everybody against everybody, for the same money: yours down the side, theirs along the top. Any square can be taken to the lab.</summary>
public partial class GuideTable : GuidePage
{
    static UnitKind _us = UnitKind.Rifle, _them = UnitKind.Brawler; readonly HBoxContainer _armies = new(); readonly Control _sum = new() { MouseFilter = MouseFilterEnum.Ignore }; readonly Label _says = Ui.Label("", 24), _more = Ui.Label("", 17, new("b4bfc7")); Label _under = null!; GuideGrid _grid = null!;
    public override string Keys => "Left and Right pick a square   ·   Enter tries it in the lab   ·   Up and Down turn the page   ·   Esc closes";

    public override void _Ready()
    {
        // This page needs no figure: the table takes the whole width.
        Stand.Doing = null; Stand.Show(); var p = new PanelContainer { MouseFilter = MouseFilterEnum.Stop }; AddChild(p.At(X(2) - 4, GuideScreen.Top - 4, Across(10) + 8, GuideScreen.High + 8)); p.AddChild(_grid = new GuideGrid((a, b) => { (_us, _them) = (a, b); Show_(); }, Say));
        RowName("Everyone with the usual package, on open ground, for the same money. Decoys, medics and jammers bring company." + (Changed ? " Measured before you changed the numbers." : ""), X(0), Across(12)); _sum.TextureFilter = TextureFilterEnum.LinearWithMipmaps; _sum.Draw += Sum; AddChild(_sum.At(X(5), GuideScreen.Base + 50, Across(5) - 20, 78)); _armies.AddThemeConstantOverride("separation", 18); AddChild(_armies.At(X(0), GuideScreen.Base + 54, 10, 72)); AddChild(_says.At(X(0), GuideScreen.Base + 138, Across(9), 32)); AddChild(_more.At(X(0), GuideScreen.Base + 172, Across(9), 26)); _under = Go("Try it in the lab", X(10), Across(2)).Under; Show_();
    }
    Matchup Fight() => Strengths.Setup(_us, _them, Profile.Tuning);
    void Show_()
    {
        var m = Fight(); _grid.Mark(_us, _them); _armies.Clear(); foreach (var (side, team) in new[] { (m.Ours, 0), (m.Theirs, 1) }) { if (team == 1) { var v = Ui.Label("against", 18, MenuParts.Shut); v.SizeFlagsVertical = SizeFlags.ShrinkCenter; _armies.AddChild(v); } _armies.AddChild(Ui.Army(side.Select(e => (e.Kind, e.Count)), team, 68)); }
        string packs = string.Join(", ", m.Ours.Concat(m.Theirs).Select(e => $"{RuleText.TypeNames(e.Kind)} on {e.Package?.Name ?? "no package"}").Distinct()); _more.Text = char.ToUpperInvariant(packs[0]) + packs[1..] + "."; _says.Text = _us == _them ? "The same on both sides, so it comes out even." : Strengths.Of(_us, _them) is { } g ? GuideWords.Result(m, g.All.Wins) : "Not measured yet."; _under.Text = "Change a package there, and see what it does to the odds."; _sum.QueueRedraw();
    }
    /// <summary>The picked unit's row in short: whom it beats and who beats it, by the same limits as the words on its page.</summary>
    void Sum()
    {
        var f = ThemeDB.FallbackFont; string us = RuleText.TypeNames(_us); us = char.ToUpperInvariant(us[0]) + us[1..]; var got = Strengths.Kinds.Where(k => k != _us).Select(k => (Kind: k, Wins: Strengths.Of(_us, k)?.All.Wins ?? 50)).ToList(); int i = 0;
        foreach (var (says, team) in new[] { ($"{us} beat", got.Where(x => x.Wins >= 65).OrderByDescending(x => x.Wins).Select(x => x.Kind).ToList()), ("and lose to", got.Where(x => x.Wins <= 35).OrderBy(x => x.Wins).Select(x => x.Kind).ToList()) })
        {
            float y = i++ * 40; _sum.DrawString(f, new(0, y + 26), says, HorizontalAlignment.Right, 210, 18, new("b4bfc7")); if (team.Count == 0) _sum.DrawString(f, new(226, y + 26), "nobody for certain", HorizontalAlignment.Left, -1, 18, MenuParts.Shut); for (int j = 0; j < team.Count; j++) _sum.DrawTextureRect(UnitPicture.Of(team[j], 1), new(222 + j * 46, y - 2, 42, 42), false);
        }
    }
    public override void Side(int by) { var all = Strengths.Kinds; int i = Array.IndexOf(all, _us) * all.Length + Array.IndexOf(all, _them) + by; i = (i + all.Length * all.Length) % (all.Length * all.Length); (_us, _them) = (all[i / all.Length], all[i % all.Length]); Show_(); }
    public override void Enter() => Lab(Fight());
}

/// <summary>The table itself, drawn in one piece.</summary>
public partial class GuideGrid : Control
{
    const float Names = 196, Heads = 96; readonly Action<UnitKind, UnitKind> _pick; readonly Action<string?> _say; (int A, int B) _on = (-1, -1), _at; static UnitKind[] All => Strengths.Kinds;
    public GuideGrid(Action<UnitKind, UnitKind> pick, Action<string?> say) { _pick = pick; _say = say; MouseFilter = MouseFilterEnum.Stop; TextureFilter = TextureFilterEnum.LinearWithMipmaps; }
    public void Mark(UnitKind a, UnitKind b) { _at = (Array.IndexOf(All, a), Array.IndexOf(All, b)); QueueRedraw(); }
    float Wide => (Size.X - Names) / All.Length; float Tall => (Size.Y - Heads) / All.Length;
    Rect2 Cell(int a, int b) => new Rect2(Names + b * Wide, Heads + a * Tall, Wide, Tall).Grow(-2);
    (int, int) Under(Vector2 p) { int a = (int)MathF.Floor((p.Y - Heads) / Tall), b = (int)MathF.Floor((p.X - Names) / Wide); return a < 0 || b < 0 || a >= All.Length || b >= All.Length ? (-1, -1) : (a, b); }
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion m) { var on = Under(m.Position); if (on == _on) return; _on = on; QueueRedraw(); _say(on.Item1 < 0 ? null : on.Item1 == on.Item2 ? "The same on both sides, so it comes out even." : Strengths.Of(All[on.Item1], All[on.Item2]) is { } g ? GuideWords.Result(Strengths.Setup(All[on.Item1], All[on.Item2], Profile.Tuning), g.All.Wins) : null); }
        else if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } b && Under(b.Position) is var (x, y) && x >= 0) { Sfx.Play("click"); _pick(All[x], All[y]); }
    }
    public override void _Notification(int what) { if (what == NotificationMouseExit) { _on = (-1, -1); _say(null); QueueRedraw(); } }

    public override void _Draw()
    {
        var f = ThemeDB.FallbackFont; DrawString(f, new(4, 30), "Yours down the side,", HorizontalAlignment.Left, -1, 17, new("b4bfc7")); DrawString(f, new(4, 54), "theirs along the top.", HorizontalAlignment.Left, -1, 17, new("b4bfc7")); DrawString(f, new(4, 78), "Wins of 100 fights.", HorizontalAlignment.Left, -1, 17, MenuParts.Shut);
        for (int i = 0; i < All.Length; i++)
        {
            bool row = i == _at.A || i == _on.A, col = i == _at.B || i == _on.B; float y = Heads + i * Tall, x = Names + i * Wide; string name = GuideWords.Name(All[i]);
            DrawTextureRect(UnitPicture.Of(All[i], 0), new(2, y + (Tall - 48) / 2, 48, 48), false); DrawString(f, new(60, y + Tall / 2 + 6), name, HorizontalAlignment.Left, -1, 18, row ? Colors.White : new("c9d2d9")); DrawTextureRect(UnitPicture.Of(All[i], 1), new(x + Wide / 2 - 29, 2, 58, 58), false); DrawString(f, new(x, Heads - 14), name, HorizontalAlignment.Center, Wide, 17, col ? Colors.White : new("c9d2d9"));
        }
        for (int a = 0; a < All.Length; a++) for (int b = 0; b < All.Length; b++)
        {
            var r = Cell(a, b); if (a == b) { DrawRect(r, new("11161a")); DrawLine(new(r.GetCenter().X - 7, r.GetCenter().Y), new(r.GetCenter().X + 7, r.GetCenter().Y), Ui.Quiet, 2); }
            else if (Strengths.Of(All[a], All[b]) is { } g)
            {
                // The further from even, the stronger the colour. The number says the same for anyone who cannot tell the two apart.
                int n = g.All.Wins; float far = MathF.Abs(n - 50) / 50f; var c = new Color("222b33").Lerp((n > 50 ? Ui.Good : Ui.Bad).Darkened(.46f), MathF.Pow(far, .8f)); DrawRect(r, c); DrawRect(new(r.Position.X, r.End.Y - 3, r.Size.X, 3), new(0, 0, 0, .3f)); DrawRect(new(r.Position.X, r.End.Y - 3, r.Size.X * n / 100f, 3), GuideWords.Verdict(n).Tint); string s = $"{n}"; DrawString(Ui.Heading, new(r.Position.X, r.GetCenter().Y + 8), s, HorizontalAlignment.Center, r.Size.X, 23, far > .28f ? Colors.White : new("d5dde2"));
            }
            else { DrawRect(r, new("161c21")); DrawString(f, new(r.Position.X, r.GetCenter().Y + 7), "?", HorizontalAlignment.Center, r.Size.X, 18, Ui.Quiet); }
            if ((a, b) == _at) { DrawRect(r.Grow(1), Ui.Accent, false, 2); } else if ((a, b) == _on) DrawRect(r, Colors.White, false, 1);
        }
    }
}

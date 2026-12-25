using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>The enemy's captains: both flags on their stands, what each waits for, what a charge is made of, and how the two stances fare against each.</summary>
public partial class GuideCaptains : GuidePage
{
    static int _pick; readonly List<(Button B, Control Face)> _tiles = new(); Label _under = null!; float _clock; GuideCharge _bar = null!;
    public override string Keys => "Left and Right pick one   ·   Enter tries it in the lab   ·   Up and Down turn the page   ·   Esc closes";
    static (Flag Flag, Package Pack) Case(int i) => (Strengths.TwoFlags[i / 2], Strengths.TwoStances[i % 2]);

    public override void _Ready()
    {
        var t = Profile.Tuning; Stand.Show((UnitKind.Brawler, 1, Flag.Hound), (UnitKind.Brawler, 1, Flag.Ram)); Stand.Doing = Doing; var p = GuideScreen.Picture; float half = p.Size.X / 2;
        foreach (var (flag, i) in new[] { (Flag.Hound, 0), (Flag.Ram, 1) })
        {
            var name = Ui.Label(Flags.Name(flag), 34); name.HorizontalAlignment = HorizontalAlignment.Center; AddChild(name.At(p.Position.X + half * i, p.End.Y - 102, half, 42)); string s = Flags.Says(flag); s = s[(s.IndexOf(':') + 2)..]; s = char.ToUpperInvariant(s[0]) + s[1..]; var l = Ui.Label(s, 18, new("d5dde2")); l.HorizontalAlignment = HorizontalAlignment.Center; AddChild(l.At(p.Position.X + half * i, p.End.Y - 56, half, 26));
        }
        var v = Words(); Head(v, "The captain"); Body(v, "One man of a squad carries a flag. He watches how you stand. Do what his flag waits for, and he blows his horn: the whole squad charges, and then it is worn out."); Space(v, 14); v.AddChild(new Hairline(Ui.Line)); Space(v, 12);
        Head(v, "One charge, in seconds"); v.AddChild(_bar = new GuideCharge { CustomMinimumSize = new(0, 128) }); Space(v, 12); v.AddChild(new Hairline(Ui.Line)); Space(v, 12);
        Head(v, "What to do"); foreach (var s in new[]
        {
            "Hound: stand your ground. Hold the line does that for you.", "Ram: give ground. Kite does that for you.", $"You have {t.HornRaise:0.#} seconds while the horn is up. Change your stance in time and he calls it off.",
            $"Once they are worn out, strike. They walk at {t.WornSpeed * 100:0}% and reload at {t.WornReload * 100:0}% of their speed.", "Kill the captain, and his horn is gone with him.", "No rule can see a flag or a raised horn. Reading them is your part.",
        }) { Point(v, Game.Keys.Map.InWords(s)); Space(v, 4); }
        Met(v, "Where you meet them", s => s.Squads.Any(q => q.Captain != Flag.None));
        RowName($"{GuideWords.Army(Strengths.Charge(Flag.Hound, Packages.Kite()).Ours)} against {GuideWords.Army(Strengths.Charge(Flag.Hound, Packages.Kite()).Theirs)}, one package from start to finish. Wins of 100 fights{(Changed ? ", from before you changed the numbers" : "")}", X(0), Across(10)); float w = (Across(10) - MenuScreen.Gap * 3) / 4; const float h = 152; var f = ThemeDB.FallbackFont;
        for (int i = 0; i < 4; i++)
        {
            int k = i; var (flag, pack) = Case(i); string name = $"{pack.Name} against a {Flags.Name(flag).ToLowerInvariant()}"; var (b, face) = MenuParts.Plate(name, () => Choose(k), w, h); AddChild(b.At(X(0) + i * (w + MenuScreen.Gap), GuideScreen.Base + 48)); _tiles.Add((b, face)); var got = Strengths.Of(flag, pack.Name); Explain(b, () => pack.Name + ": " + char.ToLowerInvariant(pack.Note[0]) + pack.Note[1..]);
            face.Draw += () =>
            {
                bool on = _pick == k; FlagArt.Small(face, new(24, h - 34), flag, 78); face.DrawString(Ui.Heading, new(150, 40), pack.Name, HorizontalAlignment.Left, w - 162, 23, on ? Colors.White : Ui.Text); face.DrawString(f, new(150, 64), $"against a {Flags.Name(flag).ToLowerInvariant()}", HorizontalAlignment.Left, -1, 17, new("b4bfc7"));
                if (got is { } g) { var (word, tint) = GuideWords.Verdict(g.All.Wins); face.DrawString(f, new(150, 110), word, HorizontalAlignment.Left, -1, 19, tint); string n = $"{g.All.Wins}"; face.DrawString(f, new(w - 14 - MenuParts.Width(f, n, 19), 110), n, HorizontalAlignment.Left, -1, 19, Ui.Text); face.DrawRect(new(150, 120, w - 164, 5), new("4a2a22")); face.DrawRect(new(150, 120, (w - 164) * g.All.Wins / 100f, 5), tint); }
                if (on) face.DrawRect(new(1, -1, w - 2, 4), Ui.Accent);
            };
        }
        _under = Go("Try it in the lab", X(10), Across(2)).Under; Choose(_pick);
    }
    static void Body(Control v, string s) { var l = Ui.Label(s, 18, null, true); l.AddThemeConstantOverride("line_spacing", 0); v.AddChild(l); }
    void Choose(int i) { _pick = i; for (int j = 0; j < 4; j++) { MenuParts.Stand(_tiles[j].B, i == j, false); _tiles[j].Face.QueueRedraw(); } var (flag, pack) = Case(i); _under.Text = $"Your rifles on {pack.Name}, their brawlers under a {Flags.Name(flag).ToLowerInvariant()}"; }
    public override void Side(int by) => Choose(Math.Clamp(_pick + by, 0, 3));
    public override void Enter() { var (flag, pack) = Case(_pick); Lab(Strengths.Charge(flag, pack)); }

    /// <summary>The two take turns: one goes through a whole charge while the other waits.</summary>
    float Whole => Profile.Tuning is var t ? 1.2f + t.HornRaise + t.ChargeTime + t.WornTime : 1;
    public override void _Process(double d) { _clock = (_clock + (float)d) % (Whole * 2); _bar.Now = _clock % Whole - 1.2f; }
    (float, bool, bool) Doing(int who)
    {
        var t = Profile.Tuning; if ((int)(_clock / Whole) != who) return default; float at = _clock % Whole - 1.2f; if (at < 0) return default; if (at < t.HornRaise) return (MathF.Max(.01f, at / t.HornRaise), false, false); at -= t.HornRaise; return at < t.ChargeTime ? (0, true, false) : (0, false, true);
    }
}

/// <summary>A charge from the first look to the last breath, as a strip of time.</summary>
public partial class GuideCharge : Control
{
    /// <summary>Seconds since the horn went up, to follow what the figures are doing. Below zero he is only watching.</summary>
    public float Now; public GuideCharge() { MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Process(double d) => QueueRedraw();
    public override void _Draw()
    {
        var t = Profile.Tuning; var f = ThemeDB.FallbackFont; var parts = new (string Name, string Says, float Long, Color C)[] { ("He watches", "", t.HornPatience, new("566673")), ("Horn up", "act now", t.HornRaise, new("e8b95a")), ("Charge", $"{t.ChargeSpeed:0.#}x as fast, half hurt", t.ChargeTime, Ui.Bad.Darkened(.15f)), ("Worn out", "strike now", t.WornTime, Ui.Good.Darkened(.2f)) };
        if (t.ChargeGuard is < .45f or > .55f) parts[2].Says = $"{t.ChargeSpeed:0.#}x as fast"; float all = parts.Sum(p => p.Long), x = 0, wide = Size.X - 9; const float y = 34, h = 26;
        for (int i = 0; i < parts.Length; i++)
        {
            var (name, says, l, c) = parts[i]; float w = wide * l / all; DrawRect(new(x, y, w - 3, h), c); DrawRect(new(x, y, w - 3, 1), c.Lightened(.35f)); string n = l.ToString("0.#"); DrawString(Ui.Heading, new(x, y + 20), n, HorizontalAlignment.Center, w - 3, 20, i == 1 ? new("1d1508") : Colors.White);
            DrawString(f, new(x, 22), name, HorizontalAlignment.Left, -1, 17, Ui.Text); DrawString(f, new(x, y + h + 22), says, HorizontalAlignment.Left, -1, 17, i == 1 ? Ui.Accent : i == 3 ? Ui.Good : new("b4bfc7")); x += w;
        }
        float at = wide * Math.Clamp((t.HornPatience + Now) / all, 0, 1); DrawRect(new(at - 1, y - 5, 2, h + 10), Colors.White); DrawString(f, new(0, y + h + 56), $"The horn rests {t.HornRest:0.#} seconds before it can sound again.", HorizontalAlignment.Left, -1, 17, new("b4bfc7"));
    }
}

using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>The fights for after the campaign: the chosen one plays itself in the big picture, and all of them stand along the bottom.</summary>
public partial class ChallengesScreen : FightRoom
{
    static string? _last; Scenario _pick = null!; readonly List<(Button B, Control Face, Scenario S)> _tiles = new(); static int Columns => (Challenges.All.Count + 2) / 2; // One place more than there are fights, for the player's own.
    public static bool Has(Scenario? s) => s != null && Challenges.All.Any(x => x.Id == s.Id);
    /// <summary>The page as it should look on the way out of a fight: that fight picked, or the next one to win if it is beaten. Nothing for fights from elsewhere.</summary>
    public static ChallengesScreen? After(Scenario? s) { if (!Has(s)) return null; _last = Won(s!) ? null : s!.Id; return new(); }
    static bool Won(Scenario s) => Profile.I.Won.Contains(s.Id);
    static int Index(Scenario s) { for (int i = 0; i < Challenges.All.Count; i++) if (Challenges.All[i] == s) return i; return 0; }
    static bool Lost(Scenario s) => Profile.I.LostTo.Contains(s.Id);

    protected override Rect2 Picture => new(X(0), Top, Across(9), BodyTall);
    protected override (string, string, string) Heading => ("Harder fights", "Every one has a catch, and no single package gets you through them all.", $"For after the campaign, in any order. {Challenges.All.Count(Won)} of {Challenges.All.Count} won.");
    protected override string Keys => "Arrow keys choose   ·   Enter starts   ·   Esc goes back to the main menu";
    protected override string Verb => Won(_pick) ? "Fight again" : "Fight";
    protected override void Enter() => Main.I.Fight(_pick);

    protected override void Build()
    {
        var all = Challenges.All; float w = (Across(12) - (Columns - 1) * Gap) / Columns, map = Columns > 8 ? 60 : 82; const float h = 88; var f = ThemeDB.FallbackFont; _tiles.Clear();
        for (int i = 0; i < all.Count; i++)
        {
            int n = i + 1; var s = all[i]; var (b, face) = MenuParts.Plate(s.Title, () => Choose(s), w, h); Place(Strip, b, Edge + i % Columns * (w + Gap), Base + 14 + i / Columns * (h + 12)); b.GuiInput += e => { if (e is InputEventMouseButton { DoubleClick: true, ButtonIndex: MouseButton.Left } && _pick == s) Enter(); };
            // A long name takes three short lines.
            Explain(b, () => $"{s.Title}. {s.GoalName}."); var title = Ui.Label(s.Title, 17, null, true); title.AddThemeConstantOverride("line_spacing", -4); face.With(title.At(map + 18, 28, w - map - 21, 58), Ui.Label($"{n}", 20).At(map + 20, 4)); _tiles.Add((b, face, s));
            face.Draw += () =>
            {
                MenuParts.Plan(face, new(10, 11, map, h - 22), s, 1); var r = new Vector2(w - 12, 20);
                if (Won(s)) { MarkArt.Earned(face, s, new(10, 11, map, h - 22)); string t = MenuText.Best(s) is { Length: > 0 } best ? best : "Won"; float wide = MenuParts.Width(f, t, 16); face.DrawString(f, new(r.X - wide, 25), t, HorizontalAlignment.Left, -1, 16, Ui.Text); IconBtn.Paint(face, Glyph.Tick, new(r.X - wide - 12, 19), 5.5f, Ui.Good); }
                else if (Lost(s)) face.DrawString(f, new(r.X - MenuParts.Width(f, "Lost", 16), 25), "Lost", HorizontalAlignment.Left, -1, 16, Ui.Bad);
                if (_pick == s) face.DrawRect(new(1, -1, w - 2, 4), Ui.Accent);
            };
        }
        var (own, sign) = MenuParts.Plate("Your own fights", () => MakerScreen.Open(() => new ChallengesScreen()), w, h); Place(Strip, own, Edge + all.Count % Columns * (w + Gap), Base + 14 + all.Count / Columns * (h + 12)); Explain(own, () => "Your own fights. Draw one, play it, and share it as a line of text."); var mine = Ui.Label("Your own fights", 17, null, true); mine.AddThemeConstantOverride("line_spacing", -2); sign.AddChild(mine.At(map + 20, 20, w - map - 26, 48)); sign.Draw += () => MenuParts.Plan(sign, new(10, 11, map, h - 22), MakerScreen.D.Now, 1);
        Choose(all.FirstOrDefault(s => s.Id == _last) ?? all.FirstOrDefault(s => !Won(s)) ?? all[0]);
    }

    void Choose(Scenario s)
    {
        if (_pick == s) return; _pick = s; _last = s.Id; Show(s); foreach (var (b, face, x) in _tiles) { MenuParts.Stand(b, x == s, false); face.QueueRedraw(); }
        Words.Clear(); var (state, tint) = Won(s) ? ("Won", Ui.Good) : Lost(s) ? ("Not won yet", Ui.Bad) : ("Not fought yet", Ui.Dim); Title(state, tint, $"Fight {Index(s) + 1} of {Challenges.All.Count}", s.Title, s.GoalName + "."); Tell(Profile.Spelled(s, s.Brief)); Rule();
        Row("To win", ToWin(s)); Row("Packages", MenuText.OnKeys(s)); Row("Record", MenuText.Record(s)); if (MasteryRows.Any(s)) { var marks = new MasteryRows(s); Explain(marks, () => MasteryRows.About); Words.AddChild(marks); } Armies(s);
    }

    /// <summary>What wins it, in one sentence.</summary>
    static string ToWin(Scenario s) =>
        s.Gates.Length > 0 ? MenuText.Goal(s)
        : s.Holds ? $"Hold the ring for {s.HoldFor:0} seconds in all{(s.Spots.Length > 1 ? ". It keeps moving" : "")}."
        : s.BringHome > 0 ? $"Get the {s.One} to the marked ring alive."
        : s.Routes.Any(r => r.Team == 1) ? $"Let {Past(s)} of the {s.Many} get away."
        : s.Squads.Any(q => q.Target) ? $"Destroy the {s.One} within {Hud.Clock(s.TimeLimit)}." : MenuText.Goal(s);
    static string Past(Scenario s) => s.LetPast == 0 ? "none" : $"no more than {MenuText.Number(s.LetPast)}";

    protected override bool Pressed(Key k)
    {
        int at = Index(_pick), to = k switch { Key.Left => at - 1, Key.Right => at + 1, Key.Up => at - Columns, Key.Down => at + Columns, _ => -99 }; if (to == -99) return false;
        if (k is Key.Left or Key.Right) to = Math.Clamp(to, 0, Challenges.All.Count - 1); if (k == Key.Down && at < Columns) to = Math.Min(to, Challenges.All.Count - 1); if (to < 0 || to >= Challenges.All.Count || to == at) return true; Sfx.Play("hover"); Choose(Challenges.All[to]); return true;
    }
}

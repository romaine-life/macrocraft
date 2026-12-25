using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>The left column of the main menu: the campaign, and under it every other way to play.</summary>
public partial class MenuScreen
{
    void BuildDoors()
    {
        const float side = 24, name = 38, pad = 6, gap = 8, most = 176; int n = Campaign.All.Count, many = Mode.All.Count; var font = ThemeDB.FallbackFont; float full = Across(3) - side * 2, tall = MathF.Min(most, (BodyTall - many * gap) / (many + 1));
        // The largest words at which every explanation fits its key, in two lines if that can be done. The campaign takes what is left, so the column always ends level with the picture.
        int Lines(string help, int size, float wide) => (int)MathF.Round(font.GetMultilineStringSize(help, HorizontalAlignment.Left, wide, size).Y / font.GetHeight(size)); bool Fits(int size, int rows) => Mode.All.Max(m => Lines(m.Help, size, full)) is var need && need <= rows && name + need * font.GetHeight(size) + pad * 2 <= tall;
        int text = new[] { 2, 3, 9 }.SelectMany(rows => new[] { 18, 17, 16, 15, 14 }.Where(size => (rows > 2 || size > 15) && Fits(size, rows))).Append(14).First();
        float at = Top; Door("Campaign", "", () => { Turn(0); Choose(Campaign.All[_next]); }, BodyTall - many * (tall + gap), true); foreach (var m in Mode.All) Door(m.Name, m.Help, () => Main.I.Show(m.Open()), tall, false);

        void Door(string title, string help, Action go, float high, bool home)
        {
            int i = _doors.Count; var (b, face) = MenuParts.Plate(title, go, Across(3), high); _left.AddChild(b); Crisp(b, X(0), at); at += high + gap; _doors.Add((b, face, go)); float top = MathF.Min(18, (tall - name - Math.Max(home ? 2 : 1, Mode.All.Max(m => Lines(m.Help, text, full))) * font.GetHeight(text)) / 2);
            // Even lines, so no word is left alone on the last one.
            int rows = home ? 1 : Lines(help, text, full), fit = Math.Max(1, (int)((high - top - name - 6) / font.GetHeight(text))); float wide = full; if (!home) while (rows > 1 && wide > 180 && Lines(help, text, wide - 14) == rows) wide -= 6; if (rows > fit) Explain(b, () => help);
            var h = Ui.Label(help, text, Ui.Dim.Lightened(.12f), !home); h.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; h.AddThemeConstantOverride("line_spacing", 0); if (!home) h.MaxLinesVisible = fit; face.With(Ui.Label(title, 27).At(side, top), h.At(side, top + name, wide, home ? 26 : high - top - name));
            face.Draw += () =>
            {
                var z = face.Size; bool here = _door == i && _tool < 0, hot = b.IsHovered(); float y = top + name / 2 + 1;
                if (home)
                {
                    // Not lit like the others when chosen: this is where the menu starts, and Fight has to be the first thing seen.
                    int won = Campaign.All.Count(Won); h.Text = won == n ? $"All {n} fights won. Go back and beat your times." : won == 0 ? $"{n} fights. Each one teaches you something." : $"{won} of {n} won. Next: {Campaign.All[_next].Title}."; face.DrawRect(new(1, 1, 4, z.Y - 2), here ? Ui.Accent : Ui.Line);
                    void Strip(int from, int to, float at) { float w = (z.X - side * 2 - (to - from - 1) * 4) / (to - from); for (int k = from; k < to; k++) face.DrawRect(new(side + (k - from) * (w + 4), at, w, 4), Won(Campaign.All[k]) ? new("aebbc4") : k == _next ? Ui.Accent : new("37434d")); }
                    if (n != 12 || z.Y < 300) { Strip(0, n, z.Y - 22); return; }
                    // With only one or two other ways to play there is room for the three parts of the campaign.
                    for (int p = 0; p < 3; p++) { var (from, part) = MenuText.Parts[p]; float down = z.Y - 22 - (2 - p) * MathF.Min(88, (z.Y - 150) / 3); Strip(from, from + 4, down); string done = $"{Enumerable.Range(from, 4).Count(k => Won(Campaign.All[k]))} of 4"; face.DrawString(font, new(side, down - 14), part, HorizontalAlignment.Left, -1, 17, new("b4bfc7")); face.DrawString(font, new(z.X - side - MenuParts.Width(font, done, 17), down - 14), done, HorizontalAlignment.Left, -1, 17, Ui.Dim); }
                    return;
                }
                if (here) MenuParts.Cap(face, new(z.X - side, y), "Enter", Ui.Accent); else { var o = new Vector2(z.X - side - 6 + (hot ? 4 : 0), y); face.DrawPolyline([o + new Vector2(-4, -8), o + new Vector2(4, 0), o + new Vector2(-4, 8)], hot ? Ui.Accent : Ui.Quiet, 2, true); }
            };
        }
    }
}

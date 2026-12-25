using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// The left column of the main menu: the campaign, and under it every other way to play. One the campaign has not opened yet is a thin dark bar with its name and
/// when it opens. It can be opened early, after a question. When the campaign opens one, its bar grows into a key once, before the player's eyes.
/// </summary>
public partial class MenuScreen
{
    /// <summary>One key of the column. What it shows as a bar and what it shows at full size are two layers, so that it can change from one to the other.</summary>
    sealed class Way { public Button B = null!; public Control Face = null!, Thin = null!, Full = null!; public Mode? M; public bool Open, New, Grows; public string Hint = "", When = ""; public float Name, From, To; public int Key; }
    readonly List<Way> _ways = new(); float _wait, _grown = 1; string? _news; bool _told, _knocks;
    /// <summary>The height of a bar, the space between two keys, the margin inside them, a name, a key with two lines of words, and the least the campaign needs to show its three parts.</summary>
    const float Slim = 36, Between = 8, Side = 24, NameTall = 38, Words2 = 96, Parts = 216;

    void BuildDoors()
    {
        var doors = Profile.DoorsNow(); Add(null); foreach (var m in Mode.All.OrderBy(m => m.After)) Add(m);
        if (Profile.I.DoorsSeen is { } seen) foreach (var w in _ways) w.Grows = w is { Open: true, M: { After: > 0 } m } && seen.Add(m.Name);
        _news = _ways.Find(w => w is { New: true, Grows: true })?.M is { } first ? News(first) : null; Arrange(); if (_ways.Any(w => w.Grows)) Grow(.45f);

        void Add(Mode? m)
        {
            var w = new Way { M = m, Open = m == null || doors.Open(m.Name, m.After), New = m != null && doors.New(m.Name, m.After), When = m == null ? "" : After(m) }; int i = _doors.Count; Action go = m == null ? () => { Turn(0); Choose(Campaign.All[_next]); } : () => { if (w.Open) GoIn(m); else AskDoor(m); };
            (w.B, w.Face) = MenuParts.Plate(m?.Name ?? "Campaign", go, Across(3), Slim); _left.AddChild(w.B); w.Key = _keys.Count; Crisp(w.B, X(0), Top); _doors.Add((w.B, w.Face, go)); _ways.Add(w); w.Face.With(w.Thin = Plain().Full(), w.Full = Plain().Full()); w.Full.ClipContents = true;
            if (m != null) { w.Thin.AddChild(Ui.Label(m.Name, 19, MenuParts.Shut).At(Side, 4, 200, 27)); Explain(w.B, () => !w.Open ? Closed(m) : w.New ? News(m) : w.Hint == "" ? null! : w.Hint); } w.Face.Draw += () => { if (m == null) DrawHome(w, i); else DrawWay(w, i); };
        }
    }
    void GoIn(Mode m) { Profile.I.DoorsUsed.Add(m.Name); Profile.Save(); Main.I.Show(m.Open()); }

    // ------------------------------------------------------------------ how it stands

    /// <summary>
    /// How tall every key is. Closed ones are bars of one line, and the open ones share the rest with the campaign. It keeps room for its three parts as long as the others
    /// can still say what they are in two lines, and once that is no longer possible it stays only a little taller than they are.
    /// </summary>
    float[] Heights(Func<Way, bool> open)
    {
        int many = _ways.Count(w => w.M != null && open(w)), shut = _ways.Count - 1 - many; float room = BodyTall - shut * (Slim + Between) - many * Between, key = many == 0 ? 0 : room - many * Words2 >= Parts ? Math.Clamp((room - 300) / many, Words2, 112) : MathF.Max(MathF.Min(Words2, room / (many + 1)), MathF.Min(112, room / (many + 1.4f)));
        return _ways.Select(w => w.M == null ? room - many * key : open(w) ? key : Slim).ToArray();
    }

    /// <summary>Decides every height and writes the words. Those that have just been opened start as the bars they were.</summary>
    void Arrange()
    {
        var font = ThemeDB.FallbackFont; float[] from = Heights(w => w.Open && !w.Grows), to = Heights(w => w.Open); float full = Across(3) - Side * 2, tall = _ways.Select((w, i) => w.M == null ? 176 : w.Open ? to[i] : 176).Min(); var says = _ways.Where(w => w.Open && w.M != null).Select(w => w.M!.Help).DefaultIfEmpty("").ToList();
        // The largest words at which every explanation fits its key, in two lines if that can be done.
        int Lines(string help, int size, float wide) => (int)MathF.Round(font.GetMultilineStringSize(help, HorizontalAlignment.Left, wide, size).Y / font.GetHeight(size)); bool Fits(int size, int rows) => says.Max(s => Lines(s, size, full)) is var need && need <= rows && NameTall + need * font.GetHeight(size) + 12 <= tall;
        int text = new[] { 2, 3, 9 }.SelectMany(rows => new[] { 18, 17, 16, 15, 14 }.Where(size => (rows > 2 || size > 15) && Fits(size, rows))).Append(14).First();
        for (int i = 0; i < _ways.Count; i++)
        {
            var w = _ways[i]; bool home = w.M == null; string help = w.M?.Help ?? ""; (w.From, w.To) = (from[i], to[i]); w.Full.Clear(); if (!w.Open) continue; float high = to[i];
            w.Name = MathF.Min(18, (tall - NameTall - Math.Max(home ? 2 : 1, says.Max(s => Lines(s, text, full))) * font.GetHeight(text)) / 2);
            // Even lines, so no word is left alone on the last one.
            int rows = home ? 1 : Lines(help, text, full), fit = Math.Max(1, (int)((high - w.Name - NameTall - 6) / font.GetHeight(text))); float wide = full; if (!home) while (rows > 1 && wide > 180 && Lines(help, text, wide - 14) == rows) wide -= 6; w.Hint = rows > fit ? help : "";
            var h = Ui.Label(help, text, Ui.Dim.Lightened(.12f), !home); h.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; h.AddThemeConstantOverride("line_spacing", 0); if (!home) h.MaxLinesVisible = fit; w.Full.With(Ui.Label(w.M?.Name ?? "Campaign", 27).At(Side, w.Name), h.At(Side, w.Name + NameTall, wide, home ? 26 : high - w.Name - NameTall));
        }
        Lay(1);
    }

    /// <summary>Puts every key where it stands, on the way from what it was (0) to what it is (1).</summary>
    void Lay(float k)
    {
        float at = Top; foreach (var w in _ways)
        {
            float high = Mathf.Lerp(w.From, w.To, k); _keys[w.Key] = (w.B, new(X(0), at, Across(3), high)); Fit(w.B, _keys[w.Key].At); at += high + Between;
            float open = !w.Open ? 0 : w.Grows ? Mathf.SmoothStep(.1f, .8f, k) : 1; w.Full.Visible = open > 0; w.Full.Modulate = new(1, 1, 1, open); float thin = !w.Open ? 1 : w.Grows ? 1 - Mathf.SmoothStep(.05f, .5f, k) : 0; w.Thin.Visible = thin > 0; w.Thin.Modulate = new(1, 1, 1, thin); w.Face.QueueRedraw();
        }
    }
    void Grow(float wait) { _wait = wait; _grown = 0; Lay(0); }
    /// <summary>Called every frame. A frame that took long counts as a short one: the first ones after a page has opened do, and then nobody would see anything grow.</summary>
    void Growing(float d)
    {
        if (_grown >= 1) return; d = MathF.Min(d, .035f); if (_wait > 0) { if ((_wait -= d) <= 0) Sfx.Play("package"); return; }
        _grown = MathF.Min(1, _grown + d / .55f); Lay(Mathf.SmoothStep(0, 1, _grown));
    }

    // ------------------------------------------------------------------ what is drawn on it

    void DrawHome(Way w, int i)
    {
        var face = w.Face; var z = face.Size; bool here = _door == i && _tool < 0; var font = ThemeDB.FallbackFont; int n = Campaign.All.Count; var h = w.Full.GetChild<Label>(1);
        // Not lit like the others when chosen: this is where the menu starts, and Fight has to be the first thing seen.
        int won = Campaign.All.Count(Won); h.Text = won == n ? MarkArt.Count(Campaign.All) is { Length: > 0 } marks ? $"All {n} fights won, with {marks}." : $"All {n} fights won. Go back and beat your times." : won == 0 ? $"{n} fights. Each one teaches you something." : $"{won} of {n} won. Next: {Campaign.All[_next].Title}."; face.DrawRect(new(1, 1, 4, z.Y - 2), here ? Ui.Accent : Ui.Line);
        void Strip(int from, int to, float at) { float wide = (z.X - Side * 2 - (to - from - 1) * 4) / (to - from); for (int k = from; k < to; k++) face.DrawRect(new(Side + (k - from) * (wide + 4), at, wide, 4), Won(Campaign.All[k]) ? new("aebbc4") : k == _next ? Ui.Accent : new("37434d")); }
        if (n != 12 || z.Y < Parts) { Strip(0, n, z.Y - 22); return; }
        // With only a few other ways to play open there is room for the three parts of the campaign, spread evenly over the key.
        float step = (z.Y - 104) / 3, over = MathF.Min(14, step * .24f); // Where it is tight, the words stay closer to their own line than to the one above.
        for (int p = 0; p < 3; p++) { var (from, part) = MenuText.Parts[p]; float down = z.Y - 22 - (2 - p) * step; Strip(from, from + 4, down); string done = $"{Enumerable.Range(from, 4).Count(k => Won(Campaign.All[k]))} of 4"; face.DrawString(font, new(Side, down - over), part, HorizontalAlignment.Left, -1, 17, new("b4bfc7")); face.DrawString(font, new(z.X - Side - MenuParts.Width(font, done, 17), down - over), done, HorizontalAlignment.Left, -1, 17, Ui.Dim); }
    }

    void DrawWay(Way w, int i)
    {
        var face = w.Face; var z = face.Size; bool here = _door == i && _tool < 0, hot = w.B.IsHovered(); var font = ThemeDB.FallbackFont; float right = z.X - Side;
        if (w.Thin.Visible)
        {
            float y = Slim / 2, a = w.Thin.Modulate.A; var ink = (here || hot ? Ui.Text : MenuParts.Shut) with { A = a }; w.Thin.GetChild<Label>(0).AddThemeColorOverride("font_color", here || hot ? Ui.Text : MenuParts.Shut);
            if (here) { MenuParts.Cap(face, new(right, y), "Enter", Ui.Accent with { A = a }); right -= MenuParts.Width(font, "Enter", 14) + 26; } else { MenuParts.Padlock(face, new(right - 5, y - 1), ink); right -= 20; }
            face.DrawString(font, new(right - MenuParts.Width(font, w.When, 16), y + 6), w.When, HorizontalAlignment.Left, -1, 16, ink);
        }
        // While a bar grows into a key both are there for a moment, one on its way out and one on its way in.
        if (!w.Full.Visible) return; right = z.X - Side;
        float mid = w.Name + NameTall / 2 + 1, b = w.Full.Modulate.A; if (w.New) face.DrawRect(new(1, 1, z.X - 2, z.Y - 2), Ui.Accent with { A = .8f * b }, false, 2);
        if (here) { MenuParts.Cap(face, new(right, mid), "Enter", Ui.Accent with { A = b }); right -= MenuParts.Width(font, "Enter", 14) + 26; } else { var o = new Vector2(right - 6 + (hot ? 4 : 0), mid); face.DrawPolyline([o + new Vector2(-4, -8), o + new Vector2(4, 0), o + new Vector2(-4, 8)], (hot ? Ui.Accent : Ui.Quiet) with { A = b }, 2, true); right -= 24; }
        if (w.New) { const string fresh = "New"; face.DrawString(font, new(right - MenuParts.Width(font, fresh, 17), mid + 6), fresh, HorizontalAlignment.Left, -1, 17, Ui.Accent with { A = b }); }
    }

    // ------------------------------------------------------------------ what it says

    bool Shut(int door) => !_ways[door].Open;
    static string The(Mode m) => m.Name == Doors.Lab ? "The lab" : m.Name;
    /// <summary>A name in the plural takes other words.</summary>
    static bool Many(Mode m) => m.Name.EndsWith("fights");
    internal static string After(Mode m) => $"after fight {Profile.DoorsNow().After(m.After)}";
    internal static string Opens(Mode m) => $"{The(m)} {(Many(m) ? "open" : "opens")} {After(m)}";
    static string Closed(Mode m) => $"{The(m)}. {m.Help} {(Many(m) ? "They open" : "It opens")} {After(m)}, or right now if you want.";
    /// <summary>What a way to play is for, on the evening it opens.</summary>
    static string News(Mode m) => m.Name == Doors.Lab ? "The lab is open: write your own rules and try them a hundred times." : $"{The(m)} {(Many(m) ? "are" : "is")} open. {m.Help}";
    /// <summary>The line along the bottom, when the keyboard comes to a door that is closed or new, or leaves it.</summary>
    void SayDoor() { if (_tool < 0 && _ways[_door] is { M: { } m } w && (w.New || !w.Open)) { Say(w.New ? News(m) : Closed(m)); _told = true; } else if (_told) { Say(null); _told = false; } }

    // ------------------------------------------------------------------ opening it early

    void AskDoor(Mode m) => AskDoor(this, m, () => GoIn(m), OpenAll);
    internal static void AskDoor(Node on, Mode m, Action open, Action all)
    {
        string it = Many(m) ? "them" : "it"; var card = new Modal($"{Opens(m)}. Open {it} now?", $"{m.Help} The campaign teaches you what you need for {it}.", 560);
        card.Body.AddChild(new HBoxContainer().With(MenuParts.GoSmall($"Open {it} now", () => { card.Close(); open(); }, "Enter", null, 45), Ui.Btn("Open everything", () => { card.Close(); all(); }, 20), Ui.Btn("Not yet (Esc)", card.Close, 20))); card.On(on);
    }
    /// <summary>Somebody wants to fight a fight that is still locked.</summary>
    void AskFight(string opens) => AskFight(this, opens, OpenAll);
    internal static void AskFight(Node on, string opens, Action all) => Modal.Ask(on, "This fight is still locked. Open everything?", $"{opens} In order is easier, because each fight builds on the one before. Everything means every fight and every way to play, and it stays open.", "Open everything", "Not yet", all);
    /// <summary>The big button is out of use while a locked fight is chosen, but a click on it is still a question.</summary>
    void Knock() { if (_knocks) return; _knocks = true; _go.GuiInput += e => { if (_go.Disabled && e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Enter(); }; }

    void OpenAll()
    {
        Profile.I.UnlockAll = true; foreach (var w in _ways) { w.New = false; w.Grows = !w.Open; w.Open = true; if (w.M != null) Profile.I.DoorsSeen?.Add(w.M.Name); } Profile.Save(); _news = null; Say(null); Arrange(); if (_ways.Any(w => w.Grows)) Grow(.1f); Turn(0); var s = _pick; _words.Clear(); Choose(s);
    }
}

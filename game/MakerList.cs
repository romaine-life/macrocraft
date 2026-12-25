using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>The player's own fights and the game's, to open, start from or throw away, and turning a line of text back into a fight.</summary>
public static class MakerList
{
    // Scripted runs keep their own clipboard, so checking the game never replaces what the player had copied.
    static string _own = ""; public static string Clip { get => Main.Auto != null ? _own : DisplayServer.ClipboardGet(); set { if (Main.Auto != null) _own = value; else DisplayServer.ClipboardSet(value); } }

    public static void Open(MakerScreen on)
    {
        MakerScreen.Keep(); var m = new Modal("Your fights", "Open one of yours, or start from one of the game's. The game's own stay as they are.", 1500); var cols = new HBoxContainer(); cols.AddThemeConstantOverride("separation", 26); m.Body.AddChild(cols);
        void Go(Action a) { m.Close(); a(); on.Again(); }
        GridContainer Side(string name, int wide, float share) { var v = new VBoxContainer { SizeFlagsStretchRatio = share }.Fill(); v.AddThemeConstantOverride("separation", 8); v.AddChild(Skin.Cap(name)); var g = new GridContainer { Columns = wide }.Fill(); g.AddThemeConstantOverride("h_separation", 12); g.AddThemeConstantOverride("v_separation", 12); var pad = new MarginContainer().Fill(); pad.AddThemeConstantOverride("margin_right", 12); v.AddChild(new ScrollContainer { CustomMinimumSize = new(0, 640), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }.With(pad.With(g))); cols.AddChild(v); return g; }
        var mine = Side("Yours", 2, 1.02f); mine.AddChild(Card("New fight", "An empty table", null, () => Go(() => MakerScreen.Add(FightMaker.Empty())))); mine.AddChild(Card("Paste a fight", "From a line of text", null, () => { m.Close(); Paste(on); }));
        var shut = new List<string>(); for (int i = 0; i < Profile.I.Fights.Count; i++)
        {
            int n = i; var (f, _) = FightText.Read(Profile.I.Fights[i]); if (f == null) { shut.Add($"\"{MakerScreen.NameOf(Profile.I.Fights[i])}\""); continue; } var c = Card(f.Title, f.GoalName, f, () => { if (n == Profile.I.FightOpen) m.Close(); else Go(() => MakerScreen.Turn(n)); }, n == Profile.I.FightOpen, 40); mine.AddChild(c);
            var bin = new IconBtn(Glyph.Trash, "Throw this fight away", () => Ask(on, m, n, f.Title), 34); bin.SetMeta("says", "Throw away"); c.AddChild(bin); bin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight); bin.OffsetLeft = -44; bin.OffsetTop = -44; bin.OffsetRight = -8; bin.OffsetBottom = -8;
        }
        if (shut.Count > 0) { var note = Ui.Label($"{string.Join(" and ", shut)} can't be opened with this version of the game. {(shut.Count == 1 ? "It stays" : "They stay")} in your save.", 17, Ui.Dim, true).Fill(); note.CustomMinimumSize = new(200, 0); mine.AddChild(note); }
        var game = Side("Start from one of the game's", 3, 1.5f); var all = Campaign.All.Concat(Challenges.All).ToList(); foreach (var s in all.Where(Locks.Open)) game.AddChild(Card(s.Title, s.GoalName, s, () => Go(() => MakerScreen.Add(FightMaker.From(s))))); if (!all.All(Locks.Open)) { var more = Ui.Label("The others are here once the campaign has opened them.", 17, Ui.Dim, true).Fill(); more.CustomMinimumSize = new(200, 0); game.AddChild(more); } m.On(on);
    }

    /// <param name="less">Room kept free at the right of the words.</param>
    static Button Card(string name, string about, Scenario? s, Action go, bool here = false, float less = 0)
    {
        var (b, face) = MenuParts.Plate(name, go, 0, 150); b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; if (here) MenuParts.Stand(b, true, false);
        face.Draw += () =>
        {
            float w = face.Size.X, h = face.Size.Y; var pic = new Rect2(8, 8, w - 16, h - 62); if (s != null) MenuParts.Plan(face, pic, s, b.IsHovered() ? 1 : .85f); else { face.DrawRect(pic, Ui.Inset); var o = pic.GetCenter(); var c = b.IsHovered() ? Colors.White : MenuParts.Steel; face.DrawLine(o - new Vector2(13, 0), o + new Vector2(13, 0), c, 3); face.DrawLine(o - new Vector2(0, 13), o + new Vector2(0, 13), c, 3); }
            var f = ThemeDB.FallbackFont; string Cut(string t, int size) { if (MenuParts.Width(f, t, size) <= w - 24 - less) return t; while (t.Length > 1 && MenuParts.Width(f, t + "…", size) > w - 24 - less) t = t[..^1]; return t.TrimEnd() + "…"; }
            face.DrawString(f, new(12, h - 30), Cut(name, 19), HorizontalAlignment.Left, -1, 19, here ? Ui.Accent : Colors.White); face.DrawString(f, new(12, h - 10), Cut(about, 17), HorizontalAlignment.Left, -1, 17, new("b4c0c9"));
        };
        return b;
    }

    /// <summary>Throwing a fight away is the one thing here that undo cannot bring back, so it asks.</summary>
    static void Ask(MakerScreen on, Modal list, int n, string name) => Modal.Ask(on, $"Throw away \"{name}\"?", "It can't be brought back.", "Throw it away", "Keep it", () =>
    {
        list.Close(); int open = Profile.I.FightOpen; Profile.I.Fights.RemoveAt(n); MakerScreen.Turn(Math.Max(0, open > n ? open - 1 : Math.Min(open, Profile.I.Fights.Count - 1))); on.Again(); Open(on);
    });

    /// <summary>Asks for a fight's text and shows its plan before it is kept.</summary>
    public static void Paste(MakerScreen on)
    {
        var m = new Modal("Paste a fight", "Copy a fight with Share, or get one from a friend, and paste the text here.", 860); Scenario? found = null; string start = Clip; if (FightText.Read(start).Fight == null) start = ""; var line = new LineEdit { PlaceholderText = "My first fight [F1:...]", Text = start, ClearButtonEnabled = true, MaxLength = 60_000 }.Fill(); var body = new VBoxContainer { CustomMinimumSize = new(0, 40) };
        var keep = Ui.Btn("Open it (Enter)", Keep, 19); m.Body.With(line, body, new HBoxContainer().With(keep, Ui.Btn("Cancel (Esc)", m.Close, 19))); line.TextChanged += _ => Look(); line.TextSubmitted += _ => { if (found != null) Keep(); }; m.On(on); Look(); line.GrabFocus(); line.CaretColumn = line.Text.Length;
        void Look()
        {
            body.Clear(); (found, string problem) = FightText.Read(line.Text); keep.Disabled = found == null; if (found is not { } f) { body.AddChild(Ui.Label(problem, 18, null, true)); return; }
            var plan = new Control { CustomMinimumSize = new(0, 300) }; plan.Draw += () => MenuParts.Plan(plan, new(Vector2.Zero, plan.Size), f, 1, 2); body.With(Ui.Label(f.Title, 24), Ui.Label(MakerScreen.Goal(f), 18, Ui.Dim, true), plan);
        }
        void Keep() { if (found is not { } f) return; m.Close(); MakerScreen.Add(f); on.Again(); }
    }
}

using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

public sealed partial class Profile
{
    /// <summary>The last campaign fight won, ready to be played again on the menu, and when the player last went into any fight.</summary>
    public LastWin? LastWin { get; set; } public DateTime LastFight { get; set; }
    /// <summary>The fight chosen to warm up with this evening. Winning it leads straight on to the one that is waiting.</summary>
    public static string? WarmUp;
}

/// <summary>
/// The main menu after a day or more away. The big picture plays the player's own last win, the button offers a short fight to warm up with,
/// and the fight that is waiting is one line below it. Choosing any other fight puts the usual menu back.
/// </summary>
public sealed class Welcome
{
    static readonly TimeSpan Away = TimeSpan.FromDays(1);
    public readonly Scenario Warm; public readonly Scenario? Waiting; /// <summary>What the picture plays.</summary>
    public readonly Scenario Shown; public readonly WelcomeStage Stage; public bool On = true; /// <summary>How long the warm-up takes, in words.</summary>
    public readonly string About;

    Welcome(LastWin win, int at, int warm)
    {
        var all = Campaign.All; Warm = all[warm]; int next = Profile.Road.Next; Waiting = Profile.I.Won.Contains(all[next].Id) ? null : all[next]; Shown = all[at].Copy(); Stage = new(win, all[at], Shown); About = LastWin.About(Long(Warm));
    }
    static float Long(Scenario s) => Profile.I.Best.GetValueOrDefault(s.Id) is > 0 and var t ? t : s.SurviveFor > 0 ? s.SurviveFor : s.TimeLimit;

    /// <summary>Null if the player was here only just now, or has not won anything yet.</summary>
    public static Welcome? Now()
    {
        var p = Profile.I; if (p.LastWin is not { } win || p.LastFight == default || DateTime.UtcNow - p.LastFight < Away) return null; var all = Campaign.All.ToList(); int at = all.FindIndex(s => s.Id == win.Id); if (at < 0) return null;
        return LastWin.WarmUp(Enumerable.Range(0, all.Count).Where(i => p.Won.Contains(all[i].Id)).Select(i => (i, Long(all[i]))).ToList(), Profile.Road.Next, at) is { } warm ? new(win, at, warm) : null;
    }

    /// <summary>The amber button and the quiet line under it. They stand where the usual button does, which comes back once another fight has been chosen.</summary>
    public Control Buttons(Button usual, Action go) => new WelcomeButtons(this, usual, go);
}

/// <summary>The button to warm up with, in two lines, and "or go on with" under it.</summary>
public partial class WelcomeButtons : VBoxContainer
{
    readonly Welcome _w; readonly Button _usual, _go;
    public WelcomeButtons(Welcome w, Button usual, Action go)
    {
        _w = w; _usual = usual; AddThemeConstantOverride("separation", 4); string big = $"Warm up: {w.Warm.Title}"; _go = MenuParts.Go(go, 0, 86, () => ("", "Enter", true, 0)); _go.SetMeta("says", $"{big}, {w.About}"); AddChild(_go);
        _go.Draw += () =>
        {
            float down = _go.GetDrawMode() is Godot.BaseButton.DrawMode.Pressed or Godot.BaseButton.DrawMode.HoverPressed ? 2 : 0, room = _go.Size.X - 24 - 96; int size = MenuParts.Fit(Ui.Heading, big, room, 28); var ink = new Color("1d1508"); var f = ThemeDB.FallbackFont;
            _go.DrawString(Ui.Heading, new(22, 38 + down), big, HorizontalAlignment.Left, -1, size, ink); _go.DrawString(f, new(22, 64 + down), w.About, HorizontalAlignment.Left, -1, 18, ink);
        };
        if (w.Waiting is not { } next) return; string says = $"or go on with {next.Title}"; const int small = 18; var font = ThemeDB.FallbackFont; float wide = MenuParts.Width(font, says, small); var line = Ui.Btn("", () => Main.I.Fight(next), small); line.SetMeta("says", says); line.CustomMinimumSize = new(wide + 34, 32); line.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        foreach (var s in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" }) line.AddThemeStyleboxOverride(s, new StyleBoxEmpty()); AddChild(line);
        line.Draw += () =>
        {
            bool hot = line.IsHovered(); float y = 22 + (line.ButtonPressed ? 1 : 0); line.DrawString(font, new(8, y), says, HorizontalAlignment.Left, -1, small, hot ? Colors.White : new("b4bfc7")); var o = new Vector2(wide + 21 + (hot ? 3 : 0), y - 6); line.DrawPolyline([o + new Vector2(-3, -6), o + new Vector2(3, 0), o + new Vector2(-3, 6)], hot ? Ui.Accent : Ui.Quiet, 2, true);
        };
    }
    public override void _Ready() => _Process(0);
    public override void _Process(double d) { if (Visible != _w.On) Visible = _w.On; if (_usual.Visible == _w.On) _usual.Visible = !_w.On; if (_w.On) _go.QueueRedraw(); }
}

/// <summary>The menu's picture, which can also play the player's own last win from its orders. If it no longer comes out the way it did, the fight is shown as the menu always shows it.</summary>
public partial class WelcomeStage(LastWin win, Scenario real, Scenario shown) : MenuStage
{
    LastWin.Replay? _own; bool _read;
    protected override World Make(Scenario s, int run, Tuning tuning)
    {
        if (s != shown) return base.Make(s, run, tuning); if (!_read) { _own = win.Read(real); _read = true; } return _own?.Build() ?? base.Make(s, run, tuning);
    }
    protected override void Lead(World w, Scenario s, bool due) { if (s == shown && _own != null) _own.Lead(w); else base.Lead(w, s, due); }
    protected override (string, string) Words(Scenario s)
    {
        if (s != shown) return base.Words(s); var at = DateTime.Now; var w = new LastWin { Id = win.Id, At = win.At.ToLocalTime(), Try = win.Try, Again = win.Again, First = win.First, Later = win.Later }; string says = w.Says(s.Title, at); if (MenuParts.Width(ThemeDB.FallbackFont, says, 18) > 840) says = w.Says(s.Title, at, false);
        return (says, _own != null ? "This is that fight, with every order you gave." : "The game has changed since, so this is not your own try. Nobody is steering here.");
    }
}

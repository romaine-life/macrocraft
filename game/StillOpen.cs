using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>A fight that does not click tonight can wait. The result offers the next one, and after a later win the menu brings the one that was left up again.</summary>
public static class StillOpen
{
    static void Bare(Button b) { foreach (var s in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" }) b.AddThemeStyleboxOverride(s, new StyleBoxEmpty()); }

    /// <summary>The quiet last line of the result card after the third loss, or null as long as it is too early for it.</summary>
    public static Control? Line(BattleScreen b)
    {
        int at = Campaign.All.ToList().IndexOf(b.Sc); if (at < 0 || Profile.Road.Instead(at) is not { } to) return null; var next = Campaign.All[to];
        string says = to > at ? $"Leave it for now and try {next.Title}." : $"Leave it for now and go back to {next.Title}."; var f = ThemeDB.FallbackFont; int size = 18; while (size > 15 && MenuParts.Width(f, says, size) > 420) size--; float w = MenuParts.Width(f, says, size);
        var line = Ui.Btn("", () => Main.I.Fight(next), size); line.SetMeta("says", says); line.CustomMinimumSize = new(w + 30, 30); line.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin; Bare(line);
        line.Draw += () =>
        {
            bool hot = line.IsHovered(); float y = 21 + (line.ButtonPressed ? 1 : 0); var c = hot ? Colors.White : Ui.Dim; line.DrawString(f, new(0, y), says, HorizontalAlignment.Left, -1, size, c);
            var o = new Vector2(w + 15 + (hot ? 3 : 0), y - 6); line.DrawPolyline([o + new Vector2(-3, -6), o + new Vector2(3, 0), o + new Vector2(-3, 6)], hot ? Ui.Accent : Ui.Quiet, 2, true);
        };
        return line;
    }

    /// <summary>The note in the menu's picture: one sentence, and a click picks that fight. Null when nothing is waiting, or nothing has been won since.</summary>
    /// <param name="show">Whether to say it now. Once that fight has been picked, the note has done its work and steps aside.</param>
    public static Button? Note(Action<Scenario> pick, Func<Scenario, bool> show)
    {
        if (Profile.Road.Waiting is not { } i) return null; var s = Campaign.All[i]; string says = Progress.StillOpen(s.Title, Profile.RulesSince(s)); const int size = 19; var f = ThemeDB.FallbackFont;
        Button b = null!; Control face; (b, face) = MenuParts.Plate(says, () => pick(s), MenuParts.Width(f, says, size) + 66, 44); face.Draw += () =>
        {
            bool hot = b.IsHovered(); face.DrawRect(new(1, 1, 4, face.Size.Y - 2), Ui.Accent); face.DrawString(f, new(20, 28), says, HorizontalAlignment.Left, -1, size, Ui.Text); var o = new Vector2(face.Size.X - 20 + (hot ? 4 : 0), 22); face.DrawPolyline([o + new Vector2(-4, -7), o + new Vector2(3, 0), o + new Vector2(-4, 7)], hot ? Ui.Accent : Ui.Quiet, 2, true);
        };
        b.TreeEntered += () => b.GetTree().ProcessFrame += Look; b.TreeExiting += () => b.GetTree().ProcessFrame -= Look; return b;
        void Look() { bool now = show(s); if (b.Visible != now) b.Visible = now; }
    }
}

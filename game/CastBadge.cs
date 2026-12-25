using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>At the end of a part's heading on the main menu: who commands the enemy in it. Once all of it has been won, it leads to a match against them.</summary>
public static class CastBadge
{
    const float Face = 34; const int Size = 17;
    /// <param name="from">The first fight of the part.</param>
    /// <returns>The badge, sized to its words, and what it says when the mouse is on it.</returns>
    public static (Button B, string About) Of(int from)
    {
        var (part, _, of) = Cast.In(Campaign.All[from])!.Value; var who = part.Person; var f = ThemeDB.FallbackFont; bool open = MenuScreen.Open(from), beaten = Enumerable.Range(from, of).All(i => Profile.I.Won.Contains(Campaign.All[i].Id)), asks = beaten && Profile.I.RivalWins.GetValueOrDefault(who.Id) + Profile.I.RivalLosses.GetValueOrDefault(who.Id) == 0;
        string says = asks ? part.Rematch : who.Name; var b = Ui.Btn("", () => RivalScreen.Meet(who.Id), Size); MenuParts.Bare(b); b.SetMeta("says", says); b.Disabled = !beaten; b.CustomMinimumSize = b.Size = new(Face + 10 + MathF.Ceiling(MenuParts.Width(f, says, Size)), Face);
        var face = RivalPicture.Framed(who.Id, new(Face, Face), true); face.Size = new(Face, Face); if (!open) face.Modulate = new(.6f, .6f, .6f); b.AddChild(face); b.MouseEntered += b.QueueRedraw; b.MouseExited += b.QueueRedraw;
        b.Draw += () =>
        {
            bool hot = beaten && b.IsHovered(); var ink = !open ? MenuParts.Shut : hot ? Colors.White : asks ? RivalPicture.Tint(who.Id).Lightened(.25f) : new("b4bfc7"); float x = Face + 10, y = 23 + (b.ButtonPressed ? 1 : 0);
            b.DrawString(f, new(x, y), says, HorizontalAlignment.Left, -1, Size, ink); if (hot) b.DrawRect(new(x, y + 5, b.Size.X - x, 1), ink with { A = .7f });
        };
        return (b, asks ? $"{part.Rematch}. You both bring the same army, and they change their packages to beat you." : beaten ? $"You beat {who.Name} here. Click for a match against them." : $"{who.Name} commands the enemy in these {(of == 4 ? "four" : of.ToString())} fights.");
    }
}

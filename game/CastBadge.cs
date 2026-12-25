using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>The heading of a part of the campaign on the main menu: the face of whoever commands the enemy in it, what the part is about, and their name. Once all of it has been won, it leads to a match against them.</summary>
public static class CastBadge
{
    const float Face = 34; const int Size = 17;
    /// <summary>A match against them has been played to the end.</summary>
    static bool Met(RivalPerson who) => Profile.I.RivalWins.GetValueOrDefault(who.Id) + Profile.I.RivalLosses.GetValueOrDefault(who.Id) > 0;
    /// <summary>What they say at the start of a match.</summary>
    public static string Hello(RivalPerson who) => Met(who) ? who.Hello[0] : Cast.Hello(who, Profile.I.Won);

    /// <param name="from">The first fight of the part.</param>
    /// <returns>The heading, as wide as its words, and what to say when the mouse is on it.</returns>
    public static (Button B, string About) Of(int from, string title)
    {
        var (part, _, of) = Cast.In(Campaign.All[from])!.Value; var who = part.Person; var f = ThemeDB.FallbackFont; bool open = MenuScreen.Open(from), beaten = Cast.Fights(part).All(s => Profile.I.Won.Contains(s.Id)), asks = beaten && !Met(who);
        string says = asks ? part.Rematch : who.Name; float at = Face + 12, then = at + MathF.Ceiling(MenuParts.Width(f, title, Size)) + 14, end = then + MathF.Ceiling(MenuParts.Width(f, says, Size));
        var b = Ui.Btn("", () => RivalScreen.Meet(who.Id), Size); MenuParts.Bare(b); b.SetMeta("says", $"{title} {says}"); b.Disabled = !beaten; b.CustomMinimumSize = b.Size = new(end, Face);
        var face = RivalPicture.Framed(who.Id, new(Face, Face), true); face.Size = new(Face, Face); if (!open) face.Modulate = new(.6f, .6f, .6f); b.AddChild(face); b.MouseEntered += b.QueueRedraw; b.MouseExited += b.QueueRedraw;
        b.Draw += () =>
        {
            bool hot = beaten && b.IsHovered(); float y = 24 + (b.ButtonPressed ? 1 : 0); var ink = hot ? Colors.White : RivalPicture.Tint(who.Id).Lightened(asks ? .25f : .1f) with { A = open ? 1 : .6f };
            b.DrawString(f, new(at, 24), title, HorizontalAlignment.Left, -1, Size, new("b4bfc7")); b.DrawString(f, new(then, y), says, HorizontalAlignment.Left, -1, Size, ink); if (hot) b.DrawRect(new(then, y + 5, end - then, 1), ink with { A = .7f });
        };
        return (b, asks ? $"{part.Rematch}. You both bring the same army, and they change their packages to beat you." : beaten ? $"You beat {who.Name} here. Click for a match against them." : $"{who.Name} commands the enemy in these {(of == 4 ? "four" : of.ToString())} fights.");
    }
}

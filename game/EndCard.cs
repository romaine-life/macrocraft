using Godot;
namespace Macrocraft.Game;

/// <summary>What the cards after a fight share, whatever kind of fight it was. They stand at the side of the table, see <see cref="ResultCard"/>.</summary>
public static class EndCard
{
    public static VBoxContainer Column() { var v = new VBoxContainer { CustomMinimumSize = new(ResultCard.Wide, 0) }; v.AddThemeConstantOverride("separation", 11); return v; }
    /// <summary>How it went in one big word, and the facts. Three facts with wide gaps between them are the name of the fight, its time and the count: the first two go above the word.</summary>
    public static Control Head(string word, Color c, string facts)
    {
        var f = facts.Split("   "); var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 0);
        if (f.Length == 3) { var where = MenuParts.Small(f[0], MenuParts.Steel); where.AutowrapMode = TextServer.AutowrapMode.WordSmart; v.AddChild(new HBoxContainer().With(where.Fill(), Ui.Label(f[1], 18, Ui.Dim))); facts = char.ToUpperInvariant(f[2][0]) + f[2][1..]; }
        v.With(Ui.Label(word, word.Length > 16 ? 36 : 48, c, true), Ui.Label(facts, 18, Ui.Dim, true)); var all = new VBoxContainer(); all.AddThemeConstantOverride("separation", 11); return all.With(v, new Hairline(Ui.Line));
    }
    /// <summary>Slides in on that battle once its last blow has been seen.</summary>
    public static ResultCard Put(Node on, Control words) { var card = ResultCard.Of((BattleScreen)on.GetParent(), words); on.AddChild(card); return card; }
}

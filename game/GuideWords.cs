using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>How the field guide puts armies and measured results into words.</summary>
public static class GuideWords
{
    static string Cap(string s) => char.ToUpperInvariant(s[0]) + s[1..];
    public static string Name(UnitKind k) => Profile.Tuning[k].Name;
    /// <summary>"12 rifles", or "2 medics and 6 brawlers" for those who bring company.</summary>
    public static string Army(IEnumerable<Matchup.Entry> side) => string.Join(" and ", side.Select(e => $"{e.Count} {(e.Count == 1 ? RuleText.TypeNoun(e.Kind) : RuleText.TypeNames(e.Kind))}"));
    /// <summary>How a result reads, and its colour. Close to half is even.</summary>
    public static (string Word, Godot.Color Tint) Verdict(int wins) => wins >= 65 ? ("Wins", Ui.Good) : wins <= 35 ? ("Loses", Ui.Bad) : ("Even", new("c9d2d9"));
    /// <summary>One result in a sentence.</summary>
    public static string Result(Matchup m, int wins, bool about = false) => wins switch { >= 100 => $"{Cap(Army(m.Ours))} always beat {Army(m.Theirs)}{(about ? " so far" : "")}.", <= 0 => $"{Cap(Army(m.Ours))} never beat {Army(m.Theirs)}{(about ? " so far" : "")}.", _ => $"{Cap(Army(m.Ours))} beat {Army(m.Theirs)} in {(about ? "about " : "")}{wins} fights of 100." };
}

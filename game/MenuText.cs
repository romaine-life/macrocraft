using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>What the main menu says about a fight. The briefing itself comes from the campaign.</summary>
public static class MenuText
{
    /// <summary>What makes each fight hard: the problem, never the answer. A fight without a line here shows none.</summary>
    static readonly Dictionary<string, string> Hards = new()
    {
        ["overrun"] = "Stand still and they reach you.", ["ring"] = "A ring of shields, and no back to hit.", ["two-fronts"] = "Two fights at once, one pair of hands.", ["change-of-plan"] = "What beats one wave loses to the next.",
        ["short-leash"] = "One number in your package is wrong.", ["pick-your-target"] = "A package does what it says, not what you meant.", ["the-bet"] = "Dodging is right only half the time.", ["stop-running"] = "Running away is what gets you killed.",
        ["false-face"] = "Your rules can't tell a real gun from a fake.", ["habits"] = "They watch what you do, and they learn.", ["three-fronts"] = "Forget one road and you lose it.", ["home-fire"] = "Grow an army, and read every flag.",
    };
    public static string Hard(Scenario s) => Hards.GetValueOrDefault(s.Id, "");

    /// <summary>The campaign comes in parts of four.</summary>
    public static readonly (int From, string Name)[] Parts = [(0, "Packages are handed to you"), (4, "Now you write the rules"), (8, "Enemies that play you")];

    /// <summary>Nothing won and nothing lost: somebody who has never played.</summary>
    public static bool NewPlayer => Profile.I.Won.Count == 0 && Profile.I.LostTo.Count == 0;

    public static string List(IReadOnlyList<string> s) => s.Count <= 1 ? string.Concat(s) : string.Join(", ", s.Take(s.Count - 1)) + " and " + s[^1];
    public static string Number(int n) => n is >= 0 and < 7 ? new[] { "no", "one", "two", "three", "four", "five", "six" }[n] : n.ToString();

    /// <summary>What wins the fight, and how long there is for it.</summary>
    public static string Goal(Scenario s) => s.Gates.Length > 0 ? $"{(s.SurviveFor > 0 ? $"Hold the gate for {Hud.Clock(s.SurviveFor)}." : "Beat them all.")} {(s.LetPast == 0 ? $"Nobody may get through the {(s.Gates.Length > 1 ? "gates" : "gate")}." : $"No more than {Number(s.LetPast)} may get through{(s.SurviveFor > 0 ? "" : " the gate")}.")}" : s.SurviveFor > 0 ? $"Hold for {Hud.Clock(s.SurviveFor)} and keep your depot." : $"Beat them all within {Hud.Clock(s.TimeLimit)}.";
    /// <summary>What will be on the four keys when the fight starts.</summary>
    public static string OnKeys(Scenario s)
    {
        if (Profile.ByHand(s)) return "None on your first try. Use your hands."; var d = Profile.Keyed(s); var names = d.InOrder.Select(p => p.Name).ToList(); if (!s.CanEdit) return List(names);
        // The player's own keys are the same everywhere, so what the fight lends is the news.
        var yours = d.Keys.OfType<Package>().Select(p => p.Name).Distinct().ToList(); var lent = names.Where(n => s.Given.Any(g => !HomeKeys.First.Contains(g.Name) && (g.Name == n || Profile.Yours(g, s).Name == n))).ToList();
        return $"{(yours.Except(lent).ToList() is { Count: > 0 } own ? $"Your own: {string.Join(", ", own)}." : "")} {(lent.Count > 0 ? $"It lends you {List(lent)}." : "")}".Trim() is { Length: > 0 } said ? said : "None yet. Pick some with F4.";
    }
    /// <summary>The player's best time, or nothing for a fight that is won by holding out, since that always takes as long.</summary>
    public static string Best(Scenario s) => s.SurviveFor <= 0 && Profile.I.Best.TryGetValue(s.Id, out var t) ? Hud.Clock(t) : "";
    /// <summary>How the player has done in it so far.</summary>
    public static string Record(Scenario s) => Profile.I.Won.Contains(s.Id) ? Best(s) is { Length: > 0 } t ? $"Won. Your fastest is {t}." : "Won." : Profile.I.LostTo.Contains(s.Id) ? Profile.LostOften(s) ?? "Lost. The enemy won't change." : "Not fought yet.";

    /// <summary>Who stands in front when an army lines up.</summary>
    static int Rank(UnitKind k) => k switch { UnitKind.Shieldbearer => 0, UnitKind.Brawler or UnitKind.Keg => 1, UnitKind.Runner => 2, UnitKind.Decoy => 3, UnitKind.Rifle or UnitKind.Harpooner => 4, UnitKind.Lobber => 5, UnitKind.Medic or UnitKind.Jammer => 6, UnitKind.Worker => 7, _ => 8 };
    /// <summary>Everyone one side brings, front rank first. Later waves count too.</summary>
    public static List<(UnitKind Kind, int N)> Forces(Scenario s, int team) => s.Squads.Where(q => q.Team == team).GroupBy(q => q.Kind).Select(g => (g.Key, g.Sum(q => q.Count))).OrderBy(g => Rank(g.Key)).ToList();
    /// <summary>"8 rifles, 7 runners and a base".</summary>
    public static string Everyone(Scenario s, int team) { var all = Forces(s, team); var men = all.Where(x => x.Kind.IsSoldier()).ToList(); return string.Join(", ", men.Select(x => $"{x.N} {(x.N == 1 ? RuleText.TypeNoun(x.Kind) : RuleText.TypeNames(x.Kind))}")) + (men.Count == all.Count ? "" : s.Squads.Any(q => q.Team == team && q.Porter) ? $" and the {s.One}" : " and a base"); }
    /// <summary>The same in a few words, for when the whole list is too long.</summary>
    public static string InShort(Scenario s, int team) => $"{Forces(s, team).Where(x => x.Kind.IsSoldier()).Sum(x => x.N)} units{(s.Squads.Any(q => q.Team == team && q.At > 0) ? ", in waves" : "")}";
}

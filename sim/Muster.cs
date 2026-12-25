using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>What the briefing says about the squads before the clock starts: where each one stands, and who still has no package.</summary>
public static class Muster
{
    /// <summary>Squads closer together than this are in one place.</summary>
    const float Apart = 8;
    /// <summary>"North" and "South", or "West" and "East", with a "Middle" if there are three. Nothing where the map does not set them apart like that. Up on the screen is north.</summary>
    public static string[] Places(IReadOnlyList<Vector2> at)
    {
        int n = at.Count; if (n is 2 or 3) foreach (bool down in new[] { true, false })
        {
            float V(int i) => down ? at[i].Y : at[i].X; var order = Enumerable.Range(0, n).OrderBy(V).ToArray(); if (Enumerable.Range(1, n - 1).Any(k => V(order[k]) - V(order[k - 1]) < Apart)) continue;
            var said = new string[n]; for (int k = 0; k < n; k++) said[order[k]] = k == 0 ? down ? "North" : "West" : k == n - 1 ? down ? "South" : "East" : "Middle"; return said;
        }
        return Enumerable.Repeat("", n).ToArray();
    }
    /// <summary>"North, 6 rifles".</summary>
    public static string Who(string place, IEnumerable<UnitKind> units)
    {
        string who = RivalWords.List(units.GroupBy(k => k).OrderByDescending(g => g.Count()).Select(g => $"{g.Count()} {(g.Count() == 1 ? RuleText.TypeNoun(g.Key) : RuleText.TypeNames(g.Key))}").ToList()); return place == "" ? who : $"{place}, {who}";
    }
    /// <summary>What the button says while some squads have no package. It never stops anybody, but it says what will happen.</summary>
    /// <param name="without">The numbers of the squads that have none, as the player sees them.</param>
    public static string Start(IReadOnlyList<string> without, int squads) => without.Count == 0 ? "Start" : squads == 1 ? "Start on Manual" : without.Count == squads && squads > 1 ? $"Start with {(squads == 2 ? "both squads" : "every squad")} on Manual" : $"Start with {(without.Count == 1 ? "squad" : "squads")} {RivalWords.List(without)} on Manual";
    /// <summary>Which keys give a package to a squad: "Press 2, then Q or W". The number is left out for a squad that is selected already.</summary>
    public static string Keys(string squad, IReadOnlyList<string> packages) => packages.Count == 0 ? "" : (squad == "" ? "Press " : $"Press {squad}, then ") + (packages.Count == 1 ? packages[0] : string.Join(", ", packages.Take(packages.Count - 1)) + " or " + packages[^1]);
}

using Macrocraft.Sim;
namespace Macrocraft.Game;

// The best try at each fight, for the next one to run against.
public sealed partial class Profile
{
    /// <summary>The player's best try so far, per fight.</summary>
    public Dictionary<string, RaceTry> Races { get; set; } = new();

    /// <summary>The try to beat, or null when there is none. One at a fight that was changed since is as good as none.</summary>
    public static RaceTry? RaceFor(string id, string print) => I.Races.TryGetValue(id, out var t) && t.Fight == print && t.Sound ? t : null;

    /// <summary>Keeps a try that was played to its end if it is the best one.</summary>
    /// <returns>Whether it beat an older one. The first try at a fight has nothing to beat.</returns>
    public static bool KeepRace(string id, RaceTry now)
    {
        var best = RaceFor(id, now.Fight); if (!Race.Better(now, best)) return false;
        I.Races[id] = now; Save(); return best != null;
    }
}

namespace Macrocraft.Sim;

/// <summary>
/// Which ways to play stand open on the main menu. Somebody new sees one, the campaign, and it opens the others part by part, because a door that opens is a reason
/// to play one more evening. No door is ever really locked: the player can open any of them early, and wherever they have been stays open.
/// </summary>
/// <param name="canPlay">For each fight of the campaign, whether it can be gone into.</param>
/// <param name="won">For each of them, whether it has been won.</param>
/// <param name="been">The names of the ways to play the player has opened early or been in.</param>
/// <param name="everything">Everything has been opened at once.</param>
public sealed class Doors(IReadOnlyList<bool> canPlay, IReadOnlyList<bool> won, IReadOnlySet<string> been, bool everything = false)
{
    /// <summary>The names on the doors, which are also how a save remembers them.</summary>
    public const string Lab = "Lab", Rival = "Rival", Endless = "Endless", War = "Short war", Harder = "Harder fights", Skirmish = "Skirmish";
    /// <summary>The campaign comes in parts of four fights.</summary>
    public const int Part = 4;

    /// <summary>The fight a door opens after, counted from 1, or 0 for one that is always open.</summary>
    /// <param name="parts">How many parts of the campaign come before the door.</param>
    public int After(int parts) => Math.Clamp(parts * Part, 0, won.Count);
    /// <summary>
    /// The campaign has come far enough: the first fight of the next part can be played, or, after the last part, the last fight is won.
    /// It does not matter whether the fight before was won, because one that was lost often enough can be left for later.
    /// </summary>
    public bool Reached(int parts) => After(parts) is var n && (n == 0 || (n < canPlay.Count ? canPlay[n] : won[^1]));
    public bool Open(string door, int parts) => everything || been.Contains(door) || Reached(parts);
    /// <summary>The campaign has opened it and the player has not been in yet. Nothing is new to somebody who opened everything at once.</summary>
    public bool New(string door, int parts) => parts > 0 && !everything && !been.Contains(door) && Reached(parts);

    /// <summary>Where a player has been, as far as a save from before there were doors can tell.</summary>
    /// <param name="endless">There is a run, or a best one.</param>
    /// <param name="skirmish">The enemy chosen last time, which is only kept once a game was started.</param>
    /// <param name="lab">A drill was tried, or a matchup set up.</param>
    /// <param name="rival">There is a match, or one that is over.</param>
    /// <param name="fights">Every fight won or lost, campaign and all.</param>
    public static IEnumerable<string> Before(bool endless, string? skirmish, bool lab, bool rival, IEnumerable<string> fights)
    {
        if (lab) yield return Lab; if (rival) yield return Rival; if (endless) yield return Endless; if (!string.IsNullOrEmpty(skirmish)) yield return Skirmish;
        if (fights.Intersect(Challenges.All.Select(c => c.Id)).Any()) yield return Harder;
    }
}

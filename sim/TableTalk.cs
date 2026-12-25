namespace Macrocraft.Sim;

/// <summary>What a rival says across the table just before a round. The words are the ones in <see cref="Rivals"/>; this only picks.</summary>
public static class TableTalk
{
    /// <summary>Only right while they are still thinking, so not at the table.</summary>
    static bool Thinks(string line) => line.Contains("Let me think");
    /// <param name="said">What they said on the page after the last round, or nothing. If there is another line for the same moment it is said here, so nobody hears the same words twice in a row.</param>
    public static string Before(RivalMatch m, string said)
    {
        var who = m.Person; if (m.Played == 0) return who.Hello[0]; int last = m.Rounds[^1].Winner;
        if (last == 1 && m.Them == m.Goal - 1) return who.OneMore; if (last == 0 && m.You == m.Goal - 1) return who.OneLeft;
        var lines = last == 1 ? who.OnWin : last == 0 ? who.OnLoss : who.OnLevel; if (said != "" && !lines.Contains(said)) return said; // They found nothing, or they are bored: that is what there is to say.
        var others = lines.Where(l => l != said && !Thinks(l)).ToArray(); return others.Length == 0 ? lines[0] : others[(m.Seed + m.Played) % others.Length];
    }
}

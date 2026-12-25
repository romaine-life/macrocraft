using Macrocraft.Sim;
namespace Macrocraft.Game;

public sealed partial class Profile
{
    /// <summary>The marks earned in each fight, by name, so a mark this version does not know stays in the save.</summary>
    public Dictionary<string, HashSet<string>> MarksWon { get; set; } = new();
    public static bool Has(Scenario s, Mark m) => I.MarksWon.TryGetValue(s.Id, out var had) && had.Contains(m.ToString());
    /// <summary>How many marks these fights have, and how many of them the player has earned.</summary>
    public static (int Got, int Of) MarkCount(IEnumerable<Scenario> fights) { int got = 0, of = 0; foreach (var s in fights) foreach (var g in Mastery.Of(s)) { of++; if (Has(s, g.Mark)) got++; } return (got, of); }
}

// Marks are for the real fight, from its first second to its last: never for the lab, a drill, a rival, or a replay the player took over.
public partial class BattleScreen
{
    /// <summary>What the player has done in this fight so far, as far as marks go.</summary>
    public readonly Deeds Deeds = new();
    /// <summary>The marks this fight has. None where a win would not count.</summary>
    public IReadOnlyList<MarkGoal> Marks => TookOverAt != null || !_listed ? [] : Mastery.Of(Sc); bool _listed => GetType() == typeof(BattleScreen) && (Campaign.All.Contains(Sc) || Challenges.All.Contains(Sc));
    /// <summary>This fight had never been won before.</summary>
    public bool FirstWin { get; private set; }
    /// <summary>Those this very win has earned for the first time.</summary>
    public readonly HashSet<Mark> NewMarks = new();
    /// <summary>Why this win earns no marks although the fight has some, in one sentence: nothing that was proved about a fight holds with other numbers, and a slow game is an easy one.</summary>
    public string? NoMarks { get; private set; }

    void EarnMarks()
    {
        if (World.Winner != 0 || Marks.Count == 0) return; NoMarks = Deeds.Slowed ? "No marks this time: the game ran slower than normal for a while." : World.T.Entries().Any(e => e.Get() != e.Default && e.Label != "Game speed" && !e.Label.StartsWith("Darkness")) ? "No marks this time: some numbers have been changed in Tuning (F10)." : null; if (NoMarks != null) return;
        foreach (var g in Marks) if (Deeds.Met(g) && !Profile.Has(Sc, g.Mark)) { if (!Profile.I.MarksWon.TryGetValue(Sc.Id, out var had)) Profile.I.MarksWon[Sc.Id] = had = new(); had.Add(g.Mark.ToString()); NewMarks.Add(g.Mark); }
    }
    /// <summary>The mark not earned yet that this win came closest to.</summary>
    public MarkGoal? NearestMark { get { int army = Mastery.Army(Sc); return Marks.Where(g => !Profile.Has(Sc, g.Mark)).Select(g => (MarkGoal?)g).MinBy(g => Deeds.Short(g!.Value, army)); } }
}

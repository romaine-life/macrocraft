using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

// Which ways to play stand open on the main menu. The rule itself is in sim/Doors.cs.
public sealed partial class Profile
{
    /// <summary>The ways to play the player has opened early or been in. They stay open, whatever becomes of the campaign.</summary>
    public HashSet<string> DoorsUsed { get; set; } = new();
    /// <summary>The ways to play the main menu has already shown open, so that each one opens before the player's eyes once. A save from before there were doors has no list yet.</summary>
    public HashSet<string>? DoorsSeen { get; set; }

    /// <summary>Scripted games go through the menu on their way somewhere, so they find every door open unless a script asks for the player's own menu.</summary>
    public static bool Propped = true;
    internal static bool Held => Propped && Main.Auto != null; static bool AllOpen => I.UnlockAll || Held;

    public static Doors DoorsNow()
    {
        bool[] Each(Func<int, bool> f) => Enumerable.Range(0, Campaign.All.Count).Select(f).ToArray(); var open = Each(MenuScreen.Open); var won = Each(i => I.Won.Contains(Campaign.All[i].Id));
        var been = Doors.Before(I.Endless != null || I.EndlessBest > 0, I.SkirmishLevel, I.DrillsDone.Count + I.DrillBest.Count > 0 || !string.IsNullOrEmpty(I.Matchup), !string.IsNullOrEmpty(I.Rival) || I.RivalWins.Count + I.RivalLosses.Count > 0, I.Won.Concat(I.LostTo)).Concat(I.DoorsUsed ??= new()).ToHashSet();
        // Whoever has played for a while knows the ways to play that are open to them, so for them those are not new.
        if (I.DoorsSeen == null && !Held) { I.DoorsSeen = new(); var old = new Doors(open, won, been, AllOpen); foreach (var m in Mode.All.Where(m => m.After > 0 && old.Open(m.Name, m.After))) { I.DoorsSeen.Add(m.Name); if (!AllOpen) been.Add(m.Name); } if (!AllOpen) I.DoorsUsed.UnionWith(been); }
        return new(open, won, been, AllOpen);
    }

    /// <summary>Called for every page that is shown. Whoever gets somewhere has opened its door, whichever way they came.</summary>
    public static void WentTo(Node? page)
    {
        string? door = page switch { LabHome or LabScreen or Game.ByHand or OwnFight => Doors.Lab, RivalScreen or RivalBattle => Doors.Rival, EndlessScreen or EndlessBattle => Doors.Endless, SkirmishScreen => Doors.Skirmish, ChallengesScreen => Doors.Harder, _ => null };
        if (door != null) (I.DoorsUsed ??= new()).Add(door);
    }
}

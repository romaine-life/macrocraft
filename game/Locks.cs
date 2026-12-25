using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// Which of the game's fights are still locked, what opens them, and the one question a click on a locked one asks. The lab goes by the same rule as the main menu: it used to list every fight as open, and
/// so it gave away what a fight is about before anybody had been there.
/// </summary>
public static class Locks
{
    static Mode Harder => Mode.All.First(m => m.Name == Doors.Harder); static int Place(Scenario s) => Campaign.All.ToList().FindIndex(x => x.Id == s.Id);
    static bool AfterAll(Scenario s) => Challenges.All.Any(x => x.Id == s.Id);
    /// <summary>Whether a fight can be gone into. One that was fought before stays open, whatever became of the campaign, and so does one that is no fight of the game's.</summary>
    public static bool Open(Scenario s) => Profile.Held || Profile.Knows(s) || (Place(s) is >= 0 and var i ? MenuScreen.Open(i) : !AfterAll(s) || Profile.DoorsNow().Open(Harder.Name, Harder.After));
    /// <summary>What opens it: for the button, and as a sentence.</summary>
    public static string First(Scenario s) => Place(s) is > 0 and var i ? Profile.WinFirst(i) : char.ToUpperInvariant(MenuScreen.After(Harder)[0]) + MenuScreen.After(Harder)[1..];
    public static string When(Scenario s) => Place(s) is > 0 and var i ? Profile.OpensWhen(i) : $"{MenuScreen.Opens(Harder)}.";
    /// <summary>The same for all the harder fights together, under their heading.</summary>
    public static string Later => $"They open {MenuScreen.After(Harder)}.";
    /// <summary>Asks once whether to open it early.</summary>
    /// <param name="opened">What happens after a yes.</param>
    public static void Ask(Node on, Scenario s, Action opened)
    {
        void All() { Profile.I.UnlockAll = true; Profile.Save(); opened(); } if (Place(s) >= 0) MenuScreen.AskFight(on, When(s), All); else MenuScreen.AskDoor(on, Harder, () => { (Profile.I.DoorsUsed ??= new()).Add(Harder.Name); Profile.Save(); opened(); }, All);
    }
}

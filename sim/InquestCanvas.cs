namespace Macrocraft.Sim;

public sealed partial class Inquest
{
    /// <summary>
    /// Hooks that dragged in canvas. Eyes can tell it from a real gun and rules can't, so the test is the same fight with rules that can.
    /// A hook thrown by hand goes where it went, so nobody who picked the canvas himself is told that his rules did.
    /// </summary>
    Suspect? Fooled()
    {
        var frames = _rec.Frames; int canvas = 0, all = 0, shells = 0; var tags = new HashSet<int>();
        for (int i = 0; i < frames.Count; i++) foreach (var e in frames[i].Events)
        {
            if (e.Kind == EvKind.ShellFired && Find(i, e.Unit).Team == 1) shells++;
            if (e.Kind == EvKind.Hooked && Find(i, e.Other) is { Team: 0 } by) { all++; tags.Add(by.Tag); if (Find(i, e.Unit).Kind == UnitKind.Decoy) canvas++; }
        }
        if (canvas < 2 || canvas * 2 < all || shells == 0) return null;
        return new() { Kind = Fault.Aim, Tag = tags.Count == 1 ? tags.First() : -1, Band = -1, Common = true, Ways = [new(-1, -1, null, Hand.Eyes)], Say = () => $"Your harpooners hooked {all} enemies, and {(canvas == all ? "every one of them was" : $"{canvas} of them were")} canvas. The real guns fired {shells} shells." };

        // Whoever died is gone from the frame that tells of it, so look in the one before as well.
        UnitFrame Find(int j, int id) { for (int k = j; k >= 0 && k >= j - 1; k--) foreach (var u in frames[k].Units) if (u.Id == id) return u; return new() { Team = -1 }; }
    }
}

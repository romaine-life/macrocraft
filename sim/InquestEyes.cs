namespace Macrocraft.Sim;

public sealed partial class Inquest
{
    /// <summary>
    /// Gunners who watch (Watchers.cs) and never shut their eyes, or opened them again too soon. It is only named when the same fight goes clearly better
    /// if they rest once when somebody first comes within their reach, or do not wake up.
    /// </summary>
    Suspect? WideAwake(Facts f)
    {
        var frames = _rec.Frames; int who = 0, most = 0, shut = -1, open = -1, had = 0, left = 0, dead = 0; var fired = new HashSet<int>();
        for (int i = 0; i < frames.Count; i++)
        {
            int all = 0, rest = 0, ours = 0; foreach (var u in frames[i].Units) if (u.Team == 1 && u.Watches) { all++; who = u.Id; if (u.WornOut > 0) rest++; } else if (u.Team == 0 && u.Kind.IsSoldier()) ours++; most = Math.Max(most, ours);
            // Fooling them with the last few men is too late to count.
            if (shut < 0 && rest * 2 >= Math.Max(1, all) && ours * 2 >= most) (shut, had) = (i, all); else if (shut >= 0 && open < 0 && rest == 0 && all > 0) (open, left) = (i, all);
            if (shut >= 0 && open < 0) continue; foreach (var e in frames[i].Events) if (e.Kind == EvKind.Death && frames[Math.Max(0, i - 1)].Units.Any(u => u.Id == e.Unit && u.Team == 0)) dead++;
        }
        if (who == 0) return null; int band = f.BandAt(who); var fly = f.Of([band]); if (fly.Fired < 3) return null;
        if (shut < 0) return dead < 2 ? null : new() { Kind = Fault.Awake, Tag = -1, Band = band, Common = true, Ways = [new(-1, -1, null, Hand.Lull)], Say = () => $"Their eyes were open when you went in. {fly.Hit} of the {fly.Fired} shells they fired hit somebody{(fly.Most > 2 ? $", up to {fly.Most} at once" : "")}." };
        return open < 0 ? null : new() { Kind = Fault.Awake, Tag = -1, Band = band, Common = true, Ways = [new(-1, -1, null, Hand.Doze)], Say = () => $"Their eyes were shut from {Story.Clock(shut)} to {Story.Clock(open)}. {(left == had ? $"All {had}" : $"{left} of the {had}")} guns were still standing when they opened." };
    }
}

namespace Macrocraft.Sim;

public sealed partial class Inquest
{
    /// <summary>
    /// The charge that cost the most: which flag, when you did what its captain was waiting for, and how many died in the seconds after.
    /// It is only named when the same fight goes clearly better with their horns silent.
    /// </summary>
    Suspect? Charged(Facts f)
    {
        var frames = _rec.Frames; int secs = (int)MathF.Ceiling(_t.ChargeTime + .5f), at = -1, who = 0, lost = 0; float most = 0; bool hound = false;
        for (int i = 0; i < frames.Count; i++) foreach (var e in frames[i].Events)
        {
            if (e.Kind != EvKind.HornBlown || Find(i, e.Unit).Team != 1) continue; float hurt = 0; int dead = 0;
            for (int j = i + 1, end = Math.Min(frames.Count - 1, i + secs * World.Rate); j <= end; j++) foreach (var x in frames[j].Events)
                if (x.Kind is EvKind.Hit or EvKind.Blocked) { if (Ours(j, x.Unit) && Find(j, x.Other) is { Team: 1, Charging: > 0 }) hurt += x.Value; } else if (x.Kind == EvKind.Death && Ours(j, x.Unit)) dead++;
            if (dead == 0 || hurt <= most) continue; (most, lost, who, hound) = (hurt, dead, e.Unit, e.Other == (int)Flag.Hound);
            // He made up his mind when the horn went up, a moment before the charge.
            at = i; for (int j = i; j >= 0 && i - j <= (_t.HornRaise + 1) * World.Rate; j--) if (frames[j].Events.Any(x => x.Kind == EvKind.HornRaised && x.Unit == e.Unit)) { at = j; break; }
        }
        if (at < 0) return null;
        return new() { Kind = Fault.Horn, Tag = -1, Band = f.BandAt(who), Common = true, At = at, Ways = [new(-1, -1, null, Hand.Hush)], Say = () => $"You {(hound ? "gave ground" : "stood your ground")} at {Story.Clock(at)} while their captain flew a {(hound ? "hound" : "ram")}. He charged, and you lost {lost} in the next {secs} seconds." };

        // Whoever died is gone from the frame that tells of it, so look in the one before as well.
        UnitFrame Find(int j, int id) { foreach (var u in frames[j].Units) if (u.Id == id) return u; if (j > 0) foreach (var u in frames[j - 1].Units) if (u.Id == id) return u; return new() { Team = -1 }; }
        bool Ours(int j, int id) => Find(j, id) is { Team: 0 } u && u.Kind.IsSoldier();
    }
}

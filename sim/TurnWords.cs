namespace Macrocraft.Sim;

/// <summary>What happened in the few seconds after a point in a recording, in one sentence: which squad lost what, and to whom. Only what was measured.</summary>
public static class TurnWords
{
    /// <summary>Losses of <paramref name="team"/> (0 is the player) from frame <paramref name="at"/> on. Empty when next to nothing was lost.</summary>
    public static string Say(Recording rec, int at, int team, int span = 3 * World.Rate)
    {
        var fr = rec.Frames; if (fr.Count == 0) return ""; at = Math.Clamp(at, 0, fr.Count - 1); int end = Math.Min(fr.Count - 1, at + span), over = fr.FindIndex(f => f.Winner >= 0); if (over >= at) end = Math.Min(end, over); // A recording goes on for a moment after the fight, and who falls there was not lost in it.
        var units = new Dictionary<int, UnitFrame>(); var taken = new Dictionary<int, float>(); var by = new Dictionary<(int Tag, int Attacker), float>(); var dead = new Dictionary<int, int>();
        foreach (var u in fr[at].Units) units[u.Id] = u;
        for (int i = at + 1; i <= end; i++)
        {
            foreach (var u in fr[i].Units) units[u.Id] = u;
            foreach (var e in fr[i].Events)
            {
                if (!units.TryGetValue(e.Unit, out var hit) || hit.Team != team || !hit.Kind.IsSoldier()) continue; int tag = team == 0 ? hit.Tag : 0;
                if (e.Kind == EvKind.Death) dead[tag] = dead.GetValueOrDefault(tag) + 1;
                else if (e.Kind is EvKind.Hit or EvKind.Blocked) { taken[tag] = taken.GetValueOrDefault(tag) + e.Value; if (units.TryGetValue(e.Other, out var a) && a.Team != team) by[(tag, team == 0 ? (int)a.Kind : a.Tag)] = by.GetValueOrDefault((tag, team == 0 ? (int)a.Kind : a.Tag)) + e.Value; }
            }
        }
        if (taken.Count == 0) return ""; int worst = taken.MaxBy(x => x.Value).Key; var were = fr[at].Units.Where(u => u.Team == team && u.Kind.IsSoldier() && (team == 1 || u.Tag == worst)).ToList(); if (were.Count == 0) return "";
        int lost = dead.GetValueOrDefault(worst); float health = taken[worst] / were.Sum(u => u.Hp); if (lost == 0 && health < .1f) return "";
        bool one = fr[at].Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).Select(u => u.Tag).Distinct().Count() < 2; string Mine(int tag) => Story.Called(rec, tag) is var name && name.StartsWith("New") ? "Your " + Story.Lower(name) : name; string who = team == 1 ? "They" : one ? "Your squad" : Mine(worst);
        // Reinforcements that fell too would make "7 of 6", so then only the number is given.
        string what = lost == 0 ? $"{MathF.Min(1, health) * 100:0}% of {(team == 1 ? "their" : "its")} health" : lost > were.Count ? $"{lost}" : lost == were.Count ? $"all {(lost == 1 ? "it had" : lost)}" : $"{lost} of {were.Count}"; if (worst == 0 && team == 0 && !one) what = what.Replace("its health", "their health");
        // Named only when it is clear: one kind, or two between them, did nearly all of it.
        var from = by.Where(x => x.Key.Tag == worst).OrderByDescending(x => x.Value).Select(x => (Id: x.Key.Attacker, Part: x.Value / taken[worst])).ToList(); string Name(int id) => team == 0 ? RuleText.TypeNames((UnitKind)id) : Story.Lower(Mine(id)); string to = "";
        if (from.Count > 0 && (team == 0 || (!one && from[0].Id > 0))) to = from[0].Part >= .65f ? (from[0].Part > .95f ? " to " : ", mostly to ") + Name(from[0].Id) : from.Count > 1 && from[0].Part + from[1].Part >= .85f && (team == 0 || from[1].Id > 0) ? $" to {Name(from[0].Id)} and {Name(from[1].Id)}" : "";
        int seconds = (int)MathF.Round((end - at) * World.Dt); string during = seconds > 0 ? $" in {seconds} {(seconds == 1 ? "second" : "seconds")}" : ""; return to.StartsWith(",") ? $"{who} lost {what}{during}{to}." : $"{who} lost {what}{to}{during}.";
    }
}

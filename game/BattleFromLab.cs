using Macrocraft.Sim;
namespace Macrocraft.Game;

// "Fight it yourself with these": the real fight begins with what is on the bench, and the player's keys stay as they were.
public partial class LabScreen
{
    void ToBattle()
    {
        if (Sc.Id == RivalScreen.Place) { OwnFight.Begin(_fight, Home); return; } // A round of a match is played only once.
        if (Sc.Economy && (_fight.Plan ?? _fight.PlanPlayed) is { } plan)
        {
            // Changing one of the game's packages made a copy with a name of its own, and the plan has to ask for that one.
            if (plan.Lines.Any(l => _fight.NameNow(l.Package) is { } now && now != l.Package)) { plan = Profile.Plans.Find(x => x.Name == plan.Name) ?? PlanEditor.Copy(plan); foreach (var l in plan.Lines) l.Package = _fight.NameNow(l.Package) ?? l.Package; }
            Profile.RunPlan(Sc, plan);
        }
        Profile.TakeAlong(Sc, _fight); Noted(); Main.I.Fight(Sc);
    }
}

public sealed partial class Profile
{
    /// <summary>By fight, the packages that came along from the lab and are on no key there. They lie beside what the fight lends, a click away, for as long as a squad begins with one.</summary>
    public Dictionary<string, List<string>> Along { get; set; } = new();

    /// <summary>The next try of a fight begins with what its squads have on in the lab, as if the last one had begun with it. A fight that hands out its own packages gives everybody the one that theirs was made from.</summary>
    public static void TakeAlong(Scenario s, LabFight f)
    {
        I.Along.Remove(s.Id); if (ByHand(s)) return; var d = Keyed(s); int On(string? name) => Array.FindIndex(d.Keys, p => p?.Name == name);
        var took = f.Taken(Tuning, p => On(p.Name) is var k and >= 0 ? k : s.CanEdit ? -1 : On(HomeKeys.MadeFrom(p))); if (took.Values.Any(q => q.Any(x => x != null))) I.Began[s.Id] = took; else I.Began.Remove(s.Id);
        var far = took.Values.SelectMany(q => q).OfType<OnKey>().Select(x => x.Name).Distinct().Where(n => On(n) < 0 && !d.Spare.Exists(p => p.Name == n)).ToList(); if (s.CanEdit && far.Count > 0) I.Along[s.Id] = far; Save();
    }
    static Dealt WithAlong(Scenario s, Dealt d, Func<string, Package?> find)
    {
        if (!I.Along.TryGetValue(s.Id, out var names)) return d; var more = names.Where(n => !d.Keys.Concat(d.Spare).Any(p => p?.Name == n)).Select(find).OfType<Package>().ToList();
        return more.Count == 0 ? d : d with { Spare = [.. d.Spare, .. more], InOrder = [.. d.InOrder, .. more] };
    }
    /// <summary>After a try, what no squad began with is left behind.</summary>
    static void LeaveBehind(string id) { if (!I.Along.TryGetValue(id, out var names)) return; var had = I.Began.GetValueOrDefault(id)?.Values.SelectMany(q => q).OfType<OnKey>().Select(x => x.Name).ToHashSet() ?? []; if (names.RemoveAll(n => !had.Contains(n)) > 0 && names.Count == 0) I.Along.Remove(id); }
    static void AlongRenamed(string old, string now) { foreach (var names in I.Along.Values) for (int i = 0; i < names.Count; i++) if (names[i] == old) names[i] = now; }

    /// <summary>This plan runs the base from the start of the next try. If it is on no key of the fight, it goes on one that is empty, or else on the one whose plan it takes over from.</summary>
    public static void RunPlan(Scenario s, BuildPlan plan)
    {
        if (!Plans.Concat(ShippedPlans).Any(p => p.Name == plan.Name)) return; var keys = PlansFor(s); int k = Array.FindIndex(keys, p => p?.Name == plan.Name); if (k < 0) { k = Array.FindIndex(keys, p => p == null); if (k < 0) k = Math.Max(0, PlanOn(s)); SetPlanKey(s, k, plan); } SetPlanOn(s, k);
    }
}

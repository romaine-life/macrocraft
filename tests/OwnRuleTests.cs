using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;

/// <summary>
/// The fights that ask for a rule of the player's own (<see cref="Scenario.OwnRule"/>): lost with everything they have been handed, whether by hand, without hands or with both, and won with one edit.
/// This looks with few tries, so that it stays quick and finds the day somebody changes a number that opens such a fight. `Balance.dll campaign 160 [fight]` and `Balance.dll lazy [fight]` look much harder, and they decide.
/// </summary>
public class OwnRuleTests(ITestOutputHelper log)
{
    public static IEnumerable<object[]> Fights => Campaign.All.Concat(Challenges.All).Where(s => s.OwnRule).Select(s => s.Id).DefaultIfEmpty("none yet").Select(id => new object[] { id });
    static Scenario? Find(string id) => Campaign.All.Concat(Challenges.All).FirstOrDefault(s => s.Id == id);

    /// <summary>Under 35 % is asked of the hundreds of tries on the command line. Here a dozen or two have to tell a fight that holds from one that does not.</summary>
    const float Most = .5f, Least = .6f;

    [Theory, MemberData(nameof(Fights))] public void NobodyWinsItWithoutTheEditor(string id)
    {
        if (Find(id) is not { } s) return; var me = new LazyPlayer(s); void Lost(LazyPlayer.Found best) { log.WriteLine($"{best.Share:P0} of {best.Of}: {me.Words(best.Plan)} ({me.Fights} fights)"); Assert.True(best.Share < Most, $"{id} is won without opening the editor in {best.Share:P0} of {best.Of} tries: {me.Words(best.Plan)}. `Balance.dll lazy {id}` tells more."); }
        // First what came closest when the fight was last searched: that is what a change opens first. Then a short look for something new.
        var known = LazyBook.Best.GetValueOrDefault(id, []).Select(me.Read).OfType<LazyPlayer.Plan>().ToList(); Assert.True(known.Count >= 6, $"This test needs to know what comes closest to winning {id} without the editor. `Balance.dll lazy {id} keep` finds that and writes it into tests/LazyBook.cs.");
        Lost(me.Fresh(me.Fresh(known, 8, 1000).Take(2).Select(f => f.Plan).ToList(), 24, 2000)[0]); Lost(me.Search(12, wide: .05f)[0]);
    }

    [Theory, MemberData(nameof(Fights))] public void GoodHandsDoNotWinItWithWhatIsHandedOut(string id)
    {
        if (Find(id) is not { } s) return; var (hand, how) = Best(s, []); log.WriteLine($"by hand {hand:P0}: {how}"); Assert.True(hand < Most, $"{id} is won by hand in {hand:P0} of the tries: {how}");
        var packs = LazyPlayer.OnKeys(s); var (given, with) = Best(s, packs); log.WriteLine($"with what is handed out {given:P0}: {with}"); Assert.True(given < Most, $"{id} is won with what is handed out in {given:P0} of the tries: {with}");
    }

    /// <summary>The worked answer in Solutions.cs is the edit. It wins with the hands of a good player, and it does most of the work itself, so it wins with one plain order too.</summary>
    [Theory, MemberData(nameof(Fights))] public void OneEditWinsIt(string id)
    {
        if (Find(id) is not { } s) return; var keys = LazyPlayer.OnKeys(s); var steps = Solutions.For[id]; static string Print(Package p) { var c = p.Clone(); c.Name = c.Note = ""; return c.ToJson(); }
        var edits = steps.Select(x => x.Package).OfType<Package>().DistinctBy(Print).Where(p => !keys.Exists(k => Print(k) == Print(p))).ToList(); Assert.True(edits.Count > 0, $"Solutions.cs answers {id} with nothing but packages that are handed out.");
        var (good, how) = Best(s, edits, steps); log.WriteLine($"with the edit {good:P0}: {how}"); Assert.True(good > Least, $"{id} is won with the edit in only {good:P0} of the tries: {how}");
        // Every squad with the package it has in the worked answer, and then the same single order for all of them.
        var me = new LazyPlayer(s, keys.Concat(edits)); int Of(int group) => steps.FirstOrDefault(x => (x.Group == group || x.Group == 0) && x.Package != null)?.Package is { } p ? me.Packs.FindIndex(q => Print(q) == Print(p)) : -1;
        var plain = me.Fresh(me.Fresh(me.Plainest(me.Squads.Select(Of).ToArray()), 6, 1000).Take(2).Select(f => f.Plan).ToList(), 20, 2000)[0]; log.WriteLine($"plain orders {plain.Share:P0}: {me.Words(plain.Plan)}"); Assert.True(plain.Share > Least, $"{id} is won by one plain order with the edit in only {plain.Share:P0} of the tries: {me.Words(plain.Plan)}");
    }

    /// <summary>A good player's best way of fighting among the common ones: three tries for each, and then ten more for the best two.</summary>
    /// <param name="packs">What they may use, each of them for everybody, or squad by squad as in <paramref name="steps"/>. Nothing: by hand.</param>
    static (float Share, string How) Best(Scenario s, IReadOnlyList<Package> packs, Solutions.Step[]? steps = null)
    {
        var c = FightMaker.Copy(s); c.Given = packs.ToList(); var t = new Tuning(); var squads = s.Squads.Where(q => q.Team == 0 && q.Kind.IsSoldier() && q.Group > 0).ToList(); var plans = new List<BotPlan>();
        Dictionary<int, PackageUse> For(Func<Squad, PackageUse> use) => squads.SelectMany(q => new[] { false, true }.Select(merged => (Key: HumanBot.KeyOf(q.Group, q.Kind, merged), Use: use(q)))).DistinctBy(x => x.Key).ToDictionary(x => x.Key, x => x.Use);
        foreach (var hands in new BotPlan[] { new(), new() { Wait = true }, new() { Step = StepWay.None, Room = 0, Dodge = false }, new() { Step = StepWay.Forward, Focus = FocusOn.Weakest, Together = false, OwnRoad = true } }.SelectMany(p => s.HasObjective ? new[] { p, p with { Goal = true } } : [p]))
        {
            if (packs.Count == 0) { plans.Add(hands); continue; } for (int i = 0; i < packs.Count; i++) { int k = i; plans.Add(hands with { Use = For(_ => new(k)) }); }
        }
        if (steps != null)
        {
            // Each squad as in the worked answer. What it gives that is handed out goes along.
            var more = steps.Select(x => x.Package).OfType<Package>().Where(p => !c.Given.Contains(p)).DistinctBy(p => p.Name).ToList(); c.Given = [.. c.Given, .. more]; int Of(Package? p) => p == null ? -1 : c.Given.FindIndex(x => ReferenceEquals(x, p) || x.Name == p.Name);
            var as1 = For(q => new(Of(steps.FirstOrDefault(x => (x.Group == q.Group || x.Group == 0) && x.Package != null)?.Package))); foreach (var hands in new BotPlan[] { new(), new() { Wait = true }, new() { Step = StepWay.None, Room = 0, Dodge = false }, new() { Together = false, OwnRoad = true, Dodge = false } }) plans.Add(hands with { Use = as1, Goal = s.HasObjective });
        }
        // Changing the package at the horn, or for the guns in front, between any two of those that the fight itself lends.
        else foreach (var when in new[] { SwapWhen.HornUp, SwapWhen.FacingGuessers }) if (when == SwapWhen.HornUp ? s.Squads.Any(q => q.Team == 1 && q.Captain != Flag.None) : s.Squads.Any(q => q.Team == 1 && HumanBot.Guesses(q.Package)))
            for (int i = 0; i < packs.Count; i++) for (int j = 0; j < packs.Count; j++) if (i != j && s.Given.Exists(p => p.Name == packs[i].Name) && s.Given.Exists(p => p.Name == packs[j].Name)) { int a = i, b = j; plans.Add(new() { Use = For(_ => new(a, b, when)), Goal = s.HasObjective, Together = false, OwnRoad = true, Dodge = false }); }
        float[] Shares(IReadOnlyList<BotPlan> ps, int tries, int seed) { var won = new int[ps.Count]; Parallel.For(0, ps.Count * tries, i => { if (HumanBot.Play(c, t, BotSkill.Good, ps[i / tries], seed + i % tries).Winner == 0) Interlocked.Increment(ref won[i / tries]); }); return won.Select(x => x / (float)tries).ToArray(); }
        var first = Shares(plans, 3, 1); var top = plans.Select((p, i) => (p, i)).OrderByDescending(x => first[x.i]).Take(2).Select(x => x.p).ToList(); var last = Shares(top, 14, 1000); int best = last[0] >= last[1] ? 0 : 1; return (last[best], top[best].Words(c.Given));
    }

    /// <summary>
    /// Pick your target as it was on 25 December 2026. Somebody who had hardly ever played such a game won it at the first try with two keys and two clicks and never opened the editor.
    /// Whoever judges fights by the lazy player has to know that it finds such things: one that finds nothing would pass everything.
    /// </summary>
    [Fact] public void ItFindsWhatANewcomerFound()
    {
        var s = new Scenario
        {
            Id = "pick-your-target", Width = 52, Height = 34, CanEdit = true, TimeLimit = 32, Given = { Packages.Press(), Packages.ShieldBreaker() },
            Squads =
            {
                new(0, UnitKind.Rifle, 10, 12, 17) { Group = 1 }, new(0, UnitKind.Runner, 9, 13, 27) { Group = 2 },
                new(1, UnitKind.Shieldbearer, 5, 29, 17) { Package = Packages.Wall(), PerRow = 5 }, new(1, UnitKind.Rifle, 8, 33, 17) { Package = Packages.Behind(), PerRow = 8 },
            },
        };
        var me = new LazyPlayer(s); int ahead = me.Marks.FindIndex(m => m.Name == "straight ahead"); var own = new LazyPlayer.Plan([new(0, LazyPlayer.Told.Attack, ahead), new(1, LazyPlayer.Told.Attack, ahead)], Briefed: true, First: 0); Assert.Equal(["Press", "Shield breaker"], me.Packs.Take(2).Select(p => p.Name));
        var same = me.Read(me.Write(own))!; Assert.Equal(own.Key, same.Key); var theirs = me.InTurn([same], 24, 1)[0]; log.WriteLine($"{theirs.Share:P0} of {theirs.Of} as they did it: {me.Words(theirs.Plan)}"); Assert.True(theirs.Won > 0, "The newcomer's own way never wins");
        var best = me.Search(12, wide: .1f)[0]; log.WriteLine($"{best.Share:P0} of {best.Of}: {me.Words(best.Plan)} ({me.Fights} fights)"); Assert.True(best.Share > .35f, $"The lazy player wins only {best.Share:P0}: {me.Words(best.Plan)}");
    }

    [Fact] public void EditsAreReadAsTheyAreWritten()
    {
        var s = Campaign.All.First(x => x.Id == "short-leash"); string Says(string line) { var p = Edits.One(s, line); return string.Join(" | ", p.Attack.Select((_, i) => RuleText.Describe(p.Attack, i)).Concat(p.Reflexes.Select((_, i) => RuleText.Describe(p.Reflexes, i)))); }
        Assert.Contains("strayed more than 6 from", Says("Long leash; 20 -> 6")); Assert.Equal(Says("Long leash; 20 -> 6"), Says("Long leash; attack 1 = 6"));
        Assert.StartsWith("If a rifle is in sight, aim at it", Says("Shield breaker; shieldbearer -> rifle")); Assert.Contains("If my weapon is reloading and my target is a brawler and any enemy is closer than 4.5, back away", Says("Hold the line; + attack 3 BackAway 4.5 if Reloading and TargetIs Brawler"));
        Assert.EndsWith("If a shell is coming at me and their last shell was aimed straight at us, dodge the shell", Says("Never dodge; + reflex Dodge if ShellComing and EnemyAimedStraightInARow 1")); Assert.Equal(8, Edits.One(s, "Kite; alone within 8").AloneWithin);
        Assert.Equal(20, Edits.Read(s, "Long leash; 20 -> *").Count); Assert.Equal(Packages.Kite().Attack.Count - 1, Edits.One(s, "Kite; - attack 1").Attack.Count); foreach (string wrong in new[] { "No such package", "Kite; attack 99 = 3", "Kite; 77 -> 3", "Kite; + attack Fly" }) Assert.Throws<FormatException>(() => Edits.Read(s, wrong));
    }
}

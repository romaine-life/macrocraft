using System.Numerics; using System.Text.Json; using System.Text.Json.Serialization; using Macrocraft.Sim; using Xunit;

/// <summary>Racing the best try. The words beside the bar have to be right to the soldier, and calm.</summary>
public class RaceTests
{
    static readonly Tuning T = new(); static IEnumerable<Scenario> Raced => Campaign.All.Concat(Challenges.All).Where(Race.Fits);
    public static TheoryData<string> Ids { get { var d = new TheoryData<string>(); foreach (var s in Raced) d.Add(s.Id); return d; } }
    static Scenario Find(string id) => Raced.First(s => s.Id == id);

    /// <summary>One try by a player who always does the same with the same seed. Seed 0 gives no orders at all, and an even one waits for the enemy to come.</summary>
    static (Recording Rec, World End) Play(Scenario s, int seed)
    {
        var w = s.Build(new Tuning()); var r = new Recording(); r.Add(w); var bot = seed == 0 ? null : new HumanBot(s, BotSkill.All[seed % 3], new() { Step = (StepWay)(seed % 3), Wait = seed % 2 == 0 }, seed);
        while (w.Winner < 0) { bot?.Act(w); w.Step(); r.Add(w); } return (r, w);
    }
    static readonly Dictionary<(string, int), RaceTry> _tries = new(); /// <summary>The same as a finished try. Each is only played once.</summary>
    static RaceTry Try(Scenario s, int seed) => _tries.TryGetValue((s.Id, seed), out var t) ? t : _tries[(s.Id, seed)] = RaceCount.Of(Play(s, seed).Rec);
    const int Yours = 0, Theirs = 1, Gate = 2;
    static RaceTry Made(params (float Second, int What)[] falls) => Made(falls.Select(f => ((int)MathF.Round(f.Second * World.Rate), f.What)), 60 * World.Rate);
    static RaceTry Made(IEnumerable<(int Tick, int What)> falls, int end)
    {
        var t = new RaceTry { End = end }; var n = new int[3]; foreach (var g in falls.GroupBy(f => f.Tick).OrderBy(g => g.Key)) { foreach (var f in g) n[f.What]++; t.Changes.AddRange([g.Key, n[Yours], n[Theirs], n[Gate]]); } return t;
    }
    /// <summary>Every single loss in a try, with its tick.</summary>
    static List<(int Tick, int What)> Falls(RaceTry t)
    {
        var l = new List<(int, int)>(); var was = new int[3]; for (int i = 0; i < t.Changes.Count; i += 4) for (int k = 0; k < 3; k++) for (; was[k] < t.Changes[i + 1 + k]; was[k]++) l.Add((t.Changes[i], k)); return l;
    }
    static IEnumerable<(int Tick, int Now, int Shown)> Against(RaceTry best, RaceTry now, Tuning? t = null) { var lead = new RaceLead(best, t ?? T); for (int i = 0; i <= now.End; i++) { lead.See(i, now.At(i)); yield return (i, lead.Now, lead.Shown); } }

    [Theory, MemberData(nameof(Ids))] public void TheSameOrdersTwiceStayLevelFromStartToFinish(string id)
    {
        var s = Find(id); var best = Try(s, 5); Assert.True(best.Sound); Assert.NotEmpty(best.Changes); var (again, end) = Play(s, 5); var count = new RaceCount(); var lead = new RaceLead(best, T); var seen = new HashSet<int>[] { new(), new() }; int moments = 0;
        while (count.Read(again, int.MaxValue))
        {
            lead.See(count.Tick, count.Now); Assert.Equal((0, 0), (lead.Now, lead.Shown)); moments++;
            // Counted the way a player would: everybody who was ever there, less whoever still is.
            var f = again.Frames[count.Tick]; Assert.Equal(f.Tick, count.Tick); var there = new int[2]; foreach (var u in f.Units) if (u.Kind.IsSoldier()) { seen[u.Team].Add(u.Id); there[u.Team]++; }
            Assert.Equal((seen[0].Count - there[0], seen[1].Count - there[1]), (count.Now.Yours, count.Now.Theirs + count.Now.Through)); Assert.Equal(f.GotPast, count.Now.Through);
        }
        Assert.Equal(again.Frames.Count, moments); var same = count.Done(""); Assert.Equal(best.Changes, same.Changes); Assert.Equal((best.Won, best.End, best.Left), (same.Won, same.End, same.Left)); Assert.Equal((end.Winner == 0, end.Tick), (same.Won, same.End)); Assert.False(Race.Better(same, best));
    }

    [Theory, MemberData(nameof(Ids))] public void TheSameLossesUpToASecondOffStayLevelToo(string id)
    {
        var best = Try(Find(id), 5); var falls = Falls(best); Assert.NotEmpty(falls); var r = new Random(7);
        foreach (int early in new[] { 0, World.Rate }) for (int n = 0; n < 20; n++)
            Assert.All(Against(best, Made(falls.Select(f => (Math.Max(0, f.Tick + r.Next(-early, World.Rate + 1)), f.What)), best.End + World.Rate)), x => Assert.Equal((0, 0), (x.Now, x.Shown)));
    }

    [Fact] public void OneMoreDownIsOneAheadFromThenOn()
    {
        (float, int)[] was = [(3, Theirs), (6, Yours), (8.5f, Theirs), (12, Theirs), (12.4f, Yours), (14, Theirs), (14.3f, Theirs), (15, Yours), (22, Theirs), (22, Yours), (30, Yours)]; var best = Made(was);
        foreach (var (what, lead) in new[] { (Theirs, 1), (Yours, -1), (Gate, -1) })
            Assert.All(Against(best, Made([.. was, (10, what)])), x => { Assert.Equal(x.Tick < 300 ? 0 : lead, x.Now); if (x.Tick is < 300 or >= 300 + RaceLead.Sure) Assert.Equal(x.Now, x.Shown); });
        // The same soldiers down, only later than the second that is let pass: behind while they still stand, level once they are down too.
        Assert.Equal([(255 + World.Rate + RaceLead.Sure, -1), (429 + RaceLead.Sure, 0)], Words(best, Made(was.Select(f => f.Item1 == 8.5f ? (13f, f.Item2) : f).ToArray())));
    }
    /// <summary>Every change of what is shown, with its tick.</summary>
    static List<(int, int)> Words(RaceTry best, RaceTry now) { var l = new List<(int, int)>(); int was = 0; foreach (var x in Against(best, now)) if (x.Shown != was) l.Add((x.Tick, was = x.Shown)); return l; }

    [Fact] public void AfterTheOldTryEndedItsLastNumberStands()
    {
        var best = Made([(300, Theirs), (600, Yours)], 700); Assert.Equal(new Fallen(1, 1, 0), best.At(5000)); Assert.Equal(default, best.At(299)); Assert.Equal(default, best.At(-30)); Assert.Equal(default, new RaceTry { End = 90 }.At(60));
        Assert.Equal((2, 2), Against(best, Made([(300, Theirs), (600, Yours), (900, Theirs), (950, Theirs)], 1200)).Select(x => (x.Now, x.Shown)).Last());
    }

    [Fact] public void WhoeverGetsThroughTheGateCountsAgainstYouAndNeverAsDown()
    {
        var gates = Raced.Where(s => s.Gates.Length > 0).ToList(); Assert.NotEmpty(gates); int through = 0;
        foreach (var s in gates) { var (r, w) = Play(s, 0); var t = RaceCount.Of(r).At(int.MaxValue); Assert.Equal(w.Through.Count, t.Through); Assert.Equal(t.Theirs - t.Yours - t.Through, t.Stands); through += t.Through; }
        Assert.True(through > 0, "nobody got through any gate"); Assert.Equal(-1, Against(Made(), Made((10, Gate))).Last().Now); Assert.Equal(-2, Against(Made((10, Theirs)), Made((10, Gate))).Last().Now);
    }

    [Theory, MemberData(nameof(Ids))] public void TheWordsNeverFlash(string id)
    {
        var s = Find(id); var tries = new[] { 0, 4, 5 }.Select(n => Try(s, n)).ToList();
        foreach (var best in tries) foreach (var now in tries)
        {
            int shown = 0, since = -1; foreach (var x in Against(best, now)) if (x.Shown != shown) { if (since >= 0) Assert.True(x.Tick - since >= World.Rate, $"\"{Race.Words(shown)}\" stood for only {x.Tick - since} ticks at {x.Tick}"); (shown, since) = (x.Shown, x.Tick); }
            // Once both are over and a second has gone by, it is the plain difference that anybody can count.
            var lead = new RaceLead(best, T); int end = Math.Max(best.End, now.End) + 2 * World.Rate; for (int i = 0; i <= end; i++) lead.See(i, now.At(i)); Assert.Equal(now.At(end).Stands - best.At(end).Stands, lead.Now); Assert.Equal(lead.Now, lead.Shown);
        }
    }

    [Fact] public void AWinReplacesALossAndAWorseTryNeverReplacesAnything()
    {
        static RaceTry Won(int left, int end) => new() { Won = true, Left = left, End = end }; static RaceTry Lost(int theirs, int yours, int end, int gate = 0) => new() { End = end, Changes = [end, yours, theirs, gate] };
        // From the best to the worst.
        RaceTry[] order = [Won(9, 1500), Won(9, 1600), Won(2, 900), Lost(15, 14, 1200), Lost(9, 12, 2000), Lost(9, 12, 1900), Lost(11, 14, 2400, 1), Lost(2, 12, 3000)];
        for (int i = 0; i < order.Length; i++) { Assert.True(order[i].Sound); Assert.True(Race.Better(order[i], null)); for (int k = 0; k < order.Length; k++) Assert.Equal(i < k, Race.Better(order[i], order[k])); }
    }

    /// <summary>A small fight that is lost long before its last wave would come.</summary>
    static Scenario Small(int late = 4, float wall = 3, float limit = 90, float gate = 2, string title = "Small", Package? theirs = null) => new()
    {
        Id = "small", Title = title, Brief = title, TimeLimit = limit, Walls = [new(20, 4, 2, wall)], Gates = [new(1, 10, gate, 10)], LetPast = 9,
        Squads = { new(0, UnitKind.Rifle, 3, 10, 16) { Group = 1 }, new(1, UnitKind.Brawler, 8, 30, 16) { Attack = new(10, 16), Delay = 1, Package = theirs ?? Packages.Chaser() }, new(1, UnitKind.Runner, late, 40, 16) { At = 80, Attack = new(10, 16), Package = Packages.Chaser() } },
    };
    [Fact] public void ATryAtAFightThatWasChangedNoLongerFits()
    {
        static Tuning With(Action<Tuning> change) { var t = new Tuning(); change(t); return t; } static Tuning Slider(string group, string label) => With(t => { var e = t.Entries().Single(e => e.Group == group && e.Label.StartsWith(label)); e.Set(e.Get() + e.Step); });
        string print = Race.Print(Small(), new()); Assert.Equal(16, print.Length); Assert.Equal(print, Race.Print(Small(), new())); Assert.True(Play(Small(), 0).End.Time < 60);
        // Another fight: a wave nobody lives to see, a wall, the clock, the gate, or what the enemy does.
        string[] others = [Race.Print(Small(late: 5), new()), Race.Print(Small(wall: 3.5f), new()), Race.Print(Small(limit: 95), new()), Race.Print(Small(gate: 2.5f), new()), Race.Print(Small(theirs: Packages.Pack()), new()),
            // Other numbers: one that a designer changed for everybody, and one that the player moved.
            Race.Print(Small(), With(t => t[UnitKind.Rifle].Hp += 1)), Race.Print(Small(), With(t => t[UnitKind.Runner].Radius += .01f)), Race.Print(Small(), Slider("Runner", "Speed")), Race.Print(Small(), Slider("Battle", "Turn speed"))];
        Assert.DoesNotContain(print, others); Assert.Equal(others.Length, others.Distinct().Count());
        // Still the same fight: other words, the speed of the game, how dark it is drawn, a base there is none of, and a unit that is not in it.
        Assert.All(new[] { Race.Print(Small(title: "Another name"), new()), Race.Print(Small(), Slider("Battle", "Game speed")), Race.Print(Small(), Slider("Battle", "Darkness")), Race.Print(Small(), Slider("Base", "Doctrine cost")), Race.Print(Small(), With(t => t[UnitKind.Lobber].Hp += 1)), Race.Print(Small(), Slider(Race.Group, "The words")) }, x => Assert.Equal(print, x));
    }
    [Fact] public void ThePlainRunStopsWhenThePlayerLeaves() { using var stop = new CancellationTokenSource(); stop.Cancel(); Assert.ThrowsAny<OperationCanceledException>(() => Race.Print(Small(), new(), stop.Token)); }

    [Fact] public void NothingIsSaidWhereSoldiersAreNotWhatCounts()
    {
        Assert.True(Race.Fits(Small())); Assert.Contains(Raced, s => s.Gates.Length > 0); Assert.Contains(Raced, s => s.Squads.Any(q => q.Team == 1 && q.At > 0));
        Assert.All(Campaign.All.Concat(Challenges.All).Where(s => s.Spots.Length > 0 || s.BringHome > 0 || s.Economy || s.FullBase || s.Minerals.Count > 0), s => Assert.False(Race.Fits(s), s.Id));
        static Scenario With(Squad q) { var s = Small(); s.Squads.Add(q); return s; } Assert.False(Race.Fits(With(new(1, UnitKind.Worker, 1, 30, 5) { March = [new(5, 5)] }))); Assert.False(Race.Fits(With(new(1, UnitKind.Depot, 1, 30, 5) { Target = true }))); Assert.False(Race.Fits(With(new(0, UnitKind.Depot, 1, 5, 5) { Protect = true })));
        Assert.Equal(["2 ahead", "1 behind", ""], new[] { 2, -1, 0 }.Select(Race.Words));
    }

    /// <summary>The kinds of parts the game's own save has, with the tries among them.</summary>
    sealed class Kept { public HashSet<string> Won { get; set; } = new(); public float Volume { get; set; } = .7f; public Dictionary<string, RaceTry> Races { get; set; } = new(); [JsonExtensionData] public Dictionary<string, JsonElement>? Newer { get; set; } }
    [Fact] public void OldSavesLoadAndTheChaseGoesOnTomorrow()
    {
        string dir = Directory.CreateTempSubdirectory("macrocraft-race").FullName, path = Path.Combine(dir, "save.json"); Save<Kept> Open(string text) { File.WriteAllText(path, text); return SaveFile.Open<Kept>(path, 100); }
        try
        {
            var old = Open("""{"Won":["overrun"],"Volume":0.2}"""); Assert.Equal(Opened.Fine, old.How); Assert.Empty(old.It.Races); Assert.Equal(["overrun"], old.It.Won);
            var t = RaceCount.Of(Play(Small(), 4).Rec, "abc"); old.It.Races["small"] = t; var back = Open(JsonSerializer.Serialize(old.It)); Assert.Equal(Opened.Fine, back.How); var b = back.It.Races["small"];
            Assert.Equal((t.Fight, t.Won, t.End, t.Left), (b.Fight, b.Won, b.End, b.Left)); Assert.Equal(t.Changes, b.Changes); Assert.True(b.Sound); Assert.NotEmpty(b.Changes);
            // A damaged part never takes the rest along, and a try there is no sense in is no try.
            var odd = Open("""{"Won":["overrun"],"Races":{"small":7}}"""); Assert.Equal(Opened.Partly, odd.How); Assert.Empty(odd.It.Races); Assert.Equal(["overrun"], odd.It.Won); Assert.Empty(Open("""{"Races":null}""").It.Races);
            foreach (string bad in new[] { """{}""", """{"End":90,"Changes":[30,1,0]}""", """{"End":90,"Changes":[30,1,0,0,40,0,2,0]}""", """{"End":90,"Changes":[40,1,0,0,30,1,1,0]}""", """{"End":90,"Changes":[95,1,0,0]}""", """{"End":90,"Changes":[-5,1,0,0]}""", """{"End":90,"Changes":null,"Left":-1}""" }) Assert.False(Open("""{"Races":{"small":""" + bad + "}}").It.Races["small"].Sound, bad);
        }
        finally { SaveFile.Forget(path); Directory.Delete(dir, true); }
    }
}

using System.Numerics; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;

/// <summary>
/// Fight 9. Seven of the ten guns are canvas, and only eyes can tell which, so hands aim the hooks and packages look after the rifles. Nobody lures the guards away from their guns:
/// they let people come and go. But touch one gun, real or not, and all of them come at once.
/// </summary>
public class FalseFaceTests(ITestOutputHelper log)
{
    static readonly Scenario S = Campaign.All.First(s => s.Id == "false-face"); static readonly int[] Everybody = [1, 2, 3], Rifles = [1, 3];
    static IEnumerable<Unit> Guards(World w) => w.Units.Where(u => u.Team == 1 && u.Kind == UnitKind.Brawler); static IEnumerable<Unit> Ours(World w) => w.Units.Where(u => u.Team == 0);
    static World Fresh(ulong seed = 1, float shift = 0) => S.Build(new Tuning(), seed, shift, q => q.Team == 0 ? null : q.Package);
    /// <summary>Sends squads so far to the right, or back, each in its own lane.</summary>
    static void Go(World w, OrderKind how, float x, params int[] squads) { foreach (int g in squads) { var us = w.StartGroups[g].Select(w.Get).OfType<Unit>().ToList(); if (us.Count > 0) w.Issue(new(0, how, us.Select(u => u.Id).ToArray(), new(x, us.Average(u => u.Start.Y)))); } }
    /// <summary>From here a rope reaches every real gun.</summary>
    const float Near = 15.5f;
    static float Apart(World w) => Ours(w).SelectMany(u => w.Units.Where(e => e.Team == 1), World.Gap).DefaultIfEmpty(99).Min();
    int Won(string what, int tries, Func<int, World> play) { int won = 0; Parallel.For(1, tries + 1, i => { if (play(i).Winner == 0) Interlocked.Increment(ref won); }); log.WriteLine($"{what}: {won} of {tries}"); return won; }

    // ---- what the enemy does

    [Fact] public void NothingHappensUntilSomebodyTakesAStep()
    {
        var w = Fresh(); while (w.Time < 15) { w.Step(); Assert.DoesNotContain(w.Events, e => e.Kind == EvKind.ShellFired); } Assert.All(w.Units, u => Assert.Equal(u.S.Hp, u.Hp));
        // Everybody can be looked at before that, the guards too.
        Assert.All(w.Units, u => Assert.True(u.Team == 0 || w.SeenBy(0).Contains(u))); Assert.Equal(3, w.Units.Count(u => u.Kind == UnitKind.Lobber)); Assert.Equal(7, w.Units.Count(u => u.Kind == UnitKind.Decoy));
    }

    [Fact] public void NobodyLeavesTheGunsForSomebodyWhoOnlyTeases()
    {
        var w = Fresh(); var home = Guards(w).ToDictionary(u => u.Id, u => u.Pos); bool away = true; int turns = 0; float strayed = 0, closest = 99; Go(w, OrderKind.Move, 21, Everybody);
        while (w.Time < 20 && w.Winner < 0)
        {
            float gap = Apart(w); closest = MathF.Min(closest, gap); if (away && gap < 5) { away = false; turns++; Go(w, OrderKind.Move, 6, Everybody); } else if (!away && gap > 12) { away = true; Go(w, OrderKind.Move, 21, Everybody); }
            w.Step(); strayed = MathF.Max(strayed, Guards(w).Max(u => Vector2.Distance(u.Pos, home[u.Id])));
        }
        log.WriteLine($"{turns} turns, as close as {closest:0.0}, and the guard who strayed most went {strayed:0.0}"); Assert.InRange(turns, 2, 9); Assert.InRange(strayed, 0, .5f);
    }

    /// <summary>One hook is enough. It doesn't matter what it brings in, or they would tell which of the guns are real.</summary>
    [Theory, InlineData(UnitKind.Lobber), InlineData(UnitKind.Decoy)] public void TouchOneAndAllOfThemCome(UnitKind what)
    {
        var w = Fresh(); var home = Guards(w).ToDictionary(u => u.Id, u => u.Pos); List<float> Way() => Guards(w).Select(u => Vector2.Distance(u.Pos, home[u.Id])).Order().ToList(); var boats = w.StartGroups[2].ToArray();
        w.Issue(new(0, OrderKind.Move, boats, new(Near, 15))); while (w.Time < 2.2f) w.Step(); Assert.InRange(Way()[^1], 0, .5f);
        var prey = w.Units.Where(u => u.Team == 1 && u.Kind == what).MinBy(u => Math.Abs(u.Pos.Y - 15))!; w.Issue(new(0, OrderKind.Ability, boats, prey.Pos)); while (w.Time < 6 && prey.HookedBy == 0) w.Step(); Assert.NotEqual(0, prey.HookedBy);
        float touched = w.Time; while (w.Time < touched + 1.5f) w.Step(); var way = Way(); log.WriteLine($"{what} hooked at {touched:0.0}, and a second and a half later the guards had gone {string.Join(" ", way.Select(x => $"{x:0.0}"))}"); Assert.True(way[0] > 2 && way[^1] - way[0] < 2, "they don't come together");
    }

    /// <summary>The last of them has nobody left to call him, so he has to notice it himself. One who stands there while he is shot dead looks broken, and is a cheap win.</summary>
    [Fact] public void AGuardWhoIsShotDoesNotJustStandThere()
    {
        var w = Fresh(); var last = Guards(w).First(); foreach (var u in w.Units.Where(u => u.Team == 1 && u != last)) u.Hp = 0; w.Step(); var home = last.Pos; w.Issue(new(0, OrderKind.AttackUnit, w.StartGroups[1].ToArray(), last.Pos, last.Id));
        while (w.Time < 12 && last.Hp >= last.S.Hp) w.Step(); float hit = w.Time; while (w.Time < hit + 1) w.Step(); log.WriteLine($"hit at {hit:0.0}, and {Vector2.Distance(last.Pos, home):0.0} away from his place a second later"); Assert.InRange(Vector2.Distance(last.Pos, home), 1.5f, 5);
    }

    // ---- by hand

    /// <summary>Stepping up to them and back once used to win it by hand seven times in ten. These are the best plans the simulated player found, with that trick and without, against the guards of then and of now.</summary>
    static readonly (string Name, BotPlan Plan)[] ByHand =
    [
        ("teased, as it used to win", new() { Step = StepWay.Forward, Room = 4, Focus = FocusOn.Captain, Dodge = false, ReadsFlags = false, Linger = 0, Lead = 3, Feints = 1, Dare = -.5f, Retreat = 3.5f, Again = 4 }),
        ("teased from close by", new() { Step = StepWay.None, Room = 4, Dodge = false, Swing = false, Fallback = true, Linger = .1f, Lead = .75f, Feints = 1, Dare = 2.5f, Retreat = 3.5f, Again = 4 }),
        ("teased, all in one squad", new() { Wait = true, Step = StepWay.None, Room = 4, Dodge = false, Fallback = true, Merge = true, Together = false, Linger = 0, Lead = 3, Feints = 1, Dare = -.5f, Retreat = 3.5f }),
        ("teased, everybody in one block", new() { Step = StepWay.None, Room = 4, Dodge = false, ReadsFlags = false, Merge = true, Together = false, Lead = 3, Feints = 1, Dare = 2.5f, Retreat = 1, Again = 6 }),
        ("teased once, everybody in one block", new() { Step = StepWay.None, Room = 4, Dodge = false, Merge = true, Together = false, Lead = 3, Feints = 1, Dare = .5f, Retreat = 2 }),
        ("straight in", new() { Step = StepWay.None, Room = 4, Dodge = false, Swing = false, Fallback = true, Baits = true, Linger = 0, Lead = 3 }),
    ];
    static World Hands(BotPlan plan, int seed, Action<World>? see = null) { var w = Fresh(); see?.Invoke(w); var bot = new HumanBot(S, BotSkill.Good, plan, seed); while (w.Winner < 0) { bot.Act(w); w.Step(); see?.Invoke(w); } return w; }
    [Fact] public void HandsAloneAreNotEnoughHoweverTheyBegin() { var won = ByHand.Select(p => Won(p.Name, 24, k => Hands(p.Plan, k))).ToList(); Assert.All(won, x => Assert.InRange(x, 0, 8)); }

    // ---- with the lesson

    /// <summary>
    /// Somebody who has read the advice: a package on the rifles before the start. The harpooners walk up to the row, and then it is F for each real gun, one after the other, a little beside it each time.
    /// The rifles go in so many seconds after the harpooners. Whoever has nobody left to fight is sent on, once every two seconds at most.
    /// </summary>
    /// <param name="gap">Seconds between two hooks.</param>
    /// <param name="look">Seconds between the walk and the first hook.</param>
    /// <param name="hooks">A package that aims the hooks instead.</param>
    /// <param name="shift">How far everybody may stand from the usual place. With none the start is the usual one, and the card can play it again.</param>
    /// <param name="eyes">Whether the rifles are pointed at a real gun once no guard is about.</param>
    static World Reader(Package? rifles, int seed, float gap = .5f, float look = 1.2f, float beside = .25f, float after = 1, Package? hooks = null, Action<World>? see = null, float shift = .4f, bool eyes = true)
    {
        var w = shift > 0 ? Fresh((ulong)seed, shift) : Fresh(); see?.Invoke(w); var dice = new Random(seed); var tried = new Dictionary<int, float>(); foreach (int g in Rifles) w.Issue(new(0, OrderKind.Idle, w.StartGroups[g].ToArray(), SetsPackage: true, Package: rifles)); if (hooks != null) w.Issue(new(0, OrderKind.Idle, w.StartGroups[2].ToArray(), SetsPackage: true, Package: hooks));
        const float start = .5f; float x = Near; bool boats = false, guns = false; float next = start + look, sent = 0;
        while (w.Winner < 0)
        {
            if (!boats && w.Time >= start) { boats = true; w.Issue(new(0, hooks == null ? OrderKind.Move : OrderKind.Attack, w.StartGroups[2].ToArray(), new(hooks == null ? x : x + 3.5f, 15))); }
            if (!guns && w.Time >= start + after) { guns = true; sent = w.Time; Go(w, OrderKind.Attack, x + 3.5f, Rifles); }
            if (hooks == null && boats && w.Time >= next && w.StartGroups[2].Select(w.Get).OfType<Unit>().Where(h => h.AbilityLeft <= 0 && h.HookAim <= 0 && !h.Helpless).ToList() is { Count: > 0 } ready)
            {
                float From(Unit u) => ready.Min(h => Vector2.Distance(h.Pos, u.Pos)); var prey = w.Units.Where(u => u.Kind == UnitKind.Lobber && u.HookedBy == 0 && w.Time - tried.GetValueOrDefault(u.Id, -9) > 1.5f && From(u) < ready[0].S.Reach + .1f).MinBy(From);
                if (prey != null) { tried[prey.Id] = w.Time; next = w.Time + gap; w.Issue(new(0, OrderKind.Ability, w.StartGroups[2].ToArray(), prey.Pos + new Vector2(dice.NextSingle() - .5f, dice.NextSingle() - .5f) * 2 * beside)); }
            }
            if (boats && guns && w.Time > sent + 2 && (tried.Count > 0 || hooks != null || w.Time > start + 6))
            {
                sent = w.Time;
                foreach (int g in Everybody) if (w.StartGroups[g].Select(w.Get).OfType<Unit>().Where(u => u.HookAim <= 0).ToList() is { Count: > 0 } men)
                {
                    var mid = men.Aggregate(Vector2.Zero, (sum, u) => sum + u.Pos) / men.Count; Unit? Next(Func<Unit, bool> who) => w.Units.Where(u => u.Team == 1 && who(u)).MinBy(u => Vector2.Distance(u.Pos, mid));
                    // With no guard about, whoever can see which of the guns are real clicks on one of those.
                    bool calm = eyes && (Next(u => u.Kind == UnitKind.Brawler) is not { } guard || Vector2.Distance(guard.Pos, mid) > 11); if (calm && (g != 2 || hooks == null) && Next(u => u.Kind == UnitKind.Lobber) is { } gun) { if (men.Any(u => u.Order.Target != gun.Id)) w.Issue(new(0, OrderKind.AttackUnit, men.Select(u => u.Id).ToArray(), gun.Pos, gun.Id)); }
                    // Nobody marches the harpooners into the guards.
                    else if ((g != 2 || calm || hooks != null) && men.Where(u => u.Order.Kind == OrderKind.Idle).Select(u => u.Id).ToArray() is { Length: > 0 } idle && (Next(u => u.Kind != UnitKind.Decoy) ?? Next(_ => true)) is { } foe) w.Issue(new(0, OrderKind.Attack, idle, foe.Pos));
                }
            }
            w.Step(); see?.Invoke(w);
        }
        return w;
    }
    [Fact] public void TheWorkedAnswerWinsFromAnyStart() => Assert.InRange(Won("worked answer", 24, i => Solutions.Run(S, (ulong)i, .4f, null, Solutions.For[S.Id])), 22, 24);
    /// <summary>With the package as it is handed out, whether the rifles go in at once or a few seconds later.</summary>
    [Fact] public void KiteAndYourOwnHooksWin() => Assert.All(new[] { 0f, 1, 3 }.Select(after => Won($"Kite, and hooks by hand, rifles {after} s later", 24, i => Reader(Packages.Kite(), i, after: after))).ToList(), won => Assert.InRange(won, 17, 24));
    [Fact] public void SlowHandsWinItToo() => Assert.All(new[] { 0f, 1, 3 }.Select(after => Won($"slow hands, rifles {after} s later", 24, i => Reader(Packages.Kite(), i, 1.2f, 1.8f, .5f, after))).ToList(), won => Assert.InRange(won, 12, 24));
    /// <summary>To a rule canvas is a gun, and one whose crew is badly hurt, so it goes for that first.</summary>
    [Fact] public void HooksThatRulesAimLose() => Assert.All(new[] { 0f, 1, 3 }.Select(after => Won($"Kite, and Hook and haul, rifles {after} s later", 24, i => Reader(Packages.Kite(), i, after: after, hooks: Packages.HookAndHaul(), eyes: false))).ToList(), won => Assert.InRange(won, 0, 6));
    [Fact] public void KiteForEverybodyIsNotEnough() => Assert.InRange(Won("Kite for everybody, and nobody throws a hook", 24, i => Reader(Packages.Kite(), i, hooks: Packages.Kite(), eyes: false)), 0, 6);
    [Fact] public void HooksAloneAreNotEnough() => Assert.InRange(Won("hooks by hand, and no package", 24, i => Reader(null, i)), 0, 6);

    // ---- what the card says

    static Story Card(Func<Action<World>, World> play) { var film = new Recording(); var w = play(film.Add); Assert.Equal(1, w.Winner); return new Inquest(S, w.T, w.Log, film, film.Frames.Count - 1, S.Given).Hold(); }
    void Show(string what, Story card) => log.WriteLine($"{what}\n      {string.Join("\n      ", card.Lines)}{(card.Advice == null ? "" : "\n      > " + card.Advice)}");

    /// <summary>Four squads' worth of keys are lit, so most people give the harpooners a package as well.</summary>
    [Theory, InlineData(0), InlineData(1), InlineData(3)] public void TheCardNamesTheCanvas(float after)
    {
        var card = Card(see => Reader(Packages.Kite(), 1, after: after, hooks: Packages.HookAndHaul(), see: see, shift: 0, eyes: false)); Show($"rules aim the hooks, rifles {after} s later", card);
        Assert.Matches(@"^Your harpooners hooked \d+ enemies, and (every one of them was|\d+ of them were) canvas\.", card.Lines[0]); Assert.Equal(S.Lesson, card.Advice);
    }

    /// <summary>Whoever steps up to them and back gets to read what beat him, and never only when it turned.</summary>
    [Fact] public void TheCardSaysWhatBeatSomebodyWhoTeasedThem()
    {
        var cards = ByHand.SelectMany(p => new[] { 1, 2 }.Select(i => (p.Name, Seed: i, p.Plan))).AsParallel().AsOrdered().Select(p => (p.Name, Card: Card(see => Hands(p.Plan, p.Seed, see)))).ToList(); foreach (var (name, card) in cards) Show(name, card);
        Assert.All(cards, c => Assert.Matches("without a package|Shells did|Brawlers reached|canvas", c.Card.Lines[0])); Assert.True(cards.Count(c => c.Card.Advice == S.Lesson) >= cards.Count / 2, "too few of them hear what helps");
    }

    [Fact] public void TheCardSaysWhenNobodyThrewAHook()
    {
        var card = Card(see => { var w = Fresh(); see(w); foreach (int g in Rifles) w.Issue(new(0, OrderKind.Idle, w.StartGroups[g].ToArray(), SetsPackage: true, Package: Packages.Kite())); Go(w, OrderKind.Attack, 23, Everybody); while (w.Winner < 0) { if (w.Tick % 60 == 0) Go(w, OrderKind.Attack, 23, Everybody); w.Step(); see(w); } return w; }); Show("nobody pressed F", card);
        Assert.Contains("Squad 2 never threw a hook.", card.Lines);
    }

    /// <summary>The whole answer waits for the second loss.</summary>
    [Fact] public void TheFirstLossOnlyNudges() { Assert.EndsWith("?", S.Nudge); foreach (string word in new[] { "Kite", "press", "point at" }) { Assert.DoesNotContain(word, S.Nudge); Assert.Contains(word, S.Lesson, StringComparison.OrdinalIgnoreCase); } }
}

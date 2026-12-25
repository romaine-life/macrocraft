using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>
/// What a side is told in a lab fight. Attack: every squad is sent at the enemy nearest to it, and again when it runs out of things to do.
/// AsPlayed: the orders the player really gave, at the moments they were given.
/// </summary>
public enum LabOrder { Attack, LeftAlone, AsPlayed }

/// <summary>The orders of a fight that was really played, and the tick it ended on.</summary>
public sealed record Played(IReadOnlyList<(int Tick, Command Cmd)> Log, int End)
{
    /// <summary>The orders as they were really given, when these are a changed copy, and what was changed: by the number of a mark, the tick it is given on now, or minus one if it is left out. See <see cref="OrderMarks"/>.</summary>
    public Played? Real { get; init; } public IReadOnlyDictionary<int, int> Moves { get; init; } = new Dictionary<int, int>();
    /// <summary>Which entries of the log stand at another moment than they were given.</summary>
    internal HashSet<int> Moved { get; init; } = [];
}
/// <summary>Who runs a package: one of the scenario's squads, from the start (zero) or from the second the player switched it over. Below zero, it is for units a plan trains, which belong with the base.</summary>
public readonly record struct Seat(int Squad, float From) { public bool Trained => From < 0; }

/// <summary>How one lab fight went.</summary>
/// <param name="GateLost">Lost because more of them got through the gate than may.</param>
public sealed record LabResult(ulong Seed, bool Won, bool Passed, int Left, int Started, int EnemyLeft, int EnemyStarted, float Health, float Seconds, bool GateLost = false)
{
    /// <summary>What went wrong, if it did.</summary>
    public Mishap Mishap { get; init; }
    /// <summary>How near it came to the goal.</summary>
    public Near Near { get; init; }
}

/// <summary>What a drill asks for beyond winning.</summary>
public sealed record Goal(int KeepAlive = 0, float Within = 0)
{
    /// <summary>"win with 5 or more left in under 20 seconds."</summary>
    public string Words => $"win{(KeepAlive > 1 ? $" with {KeepAlive} or more left" : "")}{(Within > 0 ? $" in under {Within:0} seconds" : "")}.";
    public bool Met(bool won, int left, float seconds) => won && left >= KeepAlive && (Within <= 0 || seconds <= Within);
}

/// <summary>One fight set up in the lab: a scenario, who runs which package, and what each side is told.</summary>
public sealed partial class LabFight
{
    public readonly Scenario Scenario; public readonly Goal Goal; public LabOrder Order;
    /// <summary>One for each of the scenario's squads, in the same order, then one for each package a squad was switched to later and one for each package a plan hands to new units. <see cref="Seats"/> says whose is whose.</summary>
    public Package?[] Packages { get; private set; } public Seat[] Seats { get; private set; }
    /// <summary>Set for a fight opened after playing it. <see cref="LabOrder.AsPlayed"/> then plays the very same fight.</summary>
    public Played? Played { get; internal set; } readonly Dictionary<(int Squad, Package P), int> _seat = new(); readonly HashSet<int> _switched = new();
    /// <summary>What the base does without being told, in a fight that has one. When set it takes the place of whatever the player ran in the fight as played.</summary>
    public BuildPlan? Plan { get => _plan; set { _plan = value; Take(value); } } BuildPlan? _plan;
    /// <summary>Where each package that a plan hands to new units has its place here, by the name the plan uses. Replaced, never changed, because copies of the fight share it.</summary>
    Dictionary<string, int> _packs = new();
    /// <summary>How far units may start from their usual place, and how late a side may set off, in the varied runs.</summary>
    public const float Shift = 0.6f;

    /// <summary>
    /// Set where neither side may have an edge, as in the lab's own matchups: the place our side is sent to, which is theirs seen in a mirror. Our squads then set off
    /// as late as theirs do, and squads of both sides that run out of things to do are sent on. A side that always set off first was first through a gap, one by one, and lost two fights of three to its own mirror image.
    /// </summary>
    public Vector2? Across;

    public LabFight(Scenario s, Goal? goal = null, LabOrder order = LabOrder.Attack)
    {
        Scenario = s; Goal = goal ?? new(); Order = order; Packages = s.Squads.Select(q => q.Package).ToArray(); Seats = s.Squads.Select((_, i) => new Seat(i, 0)).ToArray();
    }
    LabFight(LabFight from, Package?[] ps) { Scenario = from.Scenario; Goal = from.Goal; Order = from.Order; Packages = ps; Seats = from.Seats; Played = from.Played; _plan = from._plan; _packs = from._packs; _seat = from._seat; _switched = from._switched; Across = from.Across; }
    LabFight(Scenario s, Played played, List<Package?> ps, List<Seat> seats, Dictionary<(int, Package), int> seat, HashSet<int> switched) { Scenario = s; Goal = new(); Order = LabOrder.AsPlayed; Packages = ps.ToArray(); Seats = seats.ToArray(); Played = played; _seat = seat; _switched = switched; }

    /// <summary>
    /// The fight that was just played: the same orders at the same moments, so without a change it comes out exactly the same.
    /// Every package a squad used gets a place of its own, so each can be changed by itself.
    /// </summary>
    /// <param name="own">Trades a package from the log for the one to edit.</param>
    public static LabFight AsPlayed(Scenario s, IReadOnlyList<(int Tick, Command Cmd)> log, int end, Tuning t, Func<Package, Package>? own = null)
    {
        var ps = s.Squads.Select(q => q.Package).ToList(); var seats = s.Squads.Select((_, i) => new Seat(i, 0)).ToList(); var plans = log.Where(x => x.Cmd.Team == 0 && x.Cmd.Plan != null).Select(x => x.Cmd.Plan!).ToList(); var seat = new Dictionary<(int, Package), int>(); var switched = new HashSet<int>(); var mine = new Dictionary<Package, Package>(ReferenceEqualityComparer.Instance);
        // Played through once, because who a package was handed to is only known when the order comes: units may be trained on the way.
        LabFight Whole() { var f = new LabFight(s, new Played(log, end), ps, seats, seat, switched); foreach (var p in plans) f.Take(p, own); return f; }
        var run = new LabRun(Whole(), t, 0) { Handed = (squad, p, tick) => {
            if (squad < 0 || seat.ContainsKey((squad, p))) return; if (!mine.TryGetValue(p, out var live)) mine[p] = live = own?.Invoke(p) ?? p; int at = squad;
            if (!s.Squads[squad].Kind.IsBuilding() || s.Squads[squad].Kind == UnitKind.Barracks ? switched.Add(squad) : false) ps[squad] = live; else { int old = Enumerable.Range(0, ps.Count).FirstOrDefault(i => seats[i].Squad == squad && ReferenceEquals(ps[i], live), -1); if (old >= 0) at = old; else { at = ps.Count; ps.Add(live); seats.Add(new(squad, tick * World.Dt)); } } seat[(squad, p)] = at; } };
        while (!run.Over && run.W.Tick < end) run.Step(); return Whole();
    }

    /// <summary>Gives every package the plan hands out a place here, so that it can be read, changed and swapped like any other.</summary>
    void Take(BuildPlan? plan, Func<Package, Package>? own = null)
    {
        int home = Scenario.Squads.FindIndex(q => q.Team == 0 && q.Kind.IsBuilding()); if (home < 0) return;
        foreach (var l in plan?.Lines ?? [])
        {
            if (l.Pack is not { } p || _packs.ContainsKey(p.Name)) continue; int at = Enumerable.Range(0, Seats.Length).FirstOrDefault(i => Seats[i].Trained && Packages[i]?.Name == p.Name, -1);
            if (at < 0) { at = Packages.Length; Packages = [.. Packages, own?.Invoke(p) ?? p]; Seats = [.. Seats, new(home, -1)]; } _packs = new(_packs) { [p.Name] = at };
        }
    }
    /// <summary>The same plan, handing out the packages as they are here.</summary>
    public BuildPlan Suit(BuildPlan plan) { var c = plan.Clone(); foreach (var l in c.Lines) if (l.Pack is { } p && _packs.TryGetValue(p.Name, out int at)) { l.Pack = Packages[at]; l.Package = Packages[at]?.Name ?? ""; } return c; }
    /// <summary>What a package that a plan asks for by name is called here now: changing one of the game's own makes a copy with a new name. Null if the plan's packages are not looked after here.</summary>
    public string? NameNow(string asked) => _packs.TryGetValue(asked, out int at) ? Packages[at]?.Name ?? "" : null;
    /// <summary>Places the plan in use hands out, and to which kinds of unit.</summary>
    public IEnumerable<(int Place, UnitKind[] Kinds)> Trained => (Plan != null ? [Plan] : Order == LabOrder.AsPlayed && Played != null ? Played.Log.Where(x => x.Cmd.Team == 0 && x.Cmd.Plan != null).Select(x => x.Cmd.Plan!) : Enumerable.Empty<BuildPlan>())
        .SelectMany(p => p.Lines).Where(l => l.On && l.Pack != null && _packs.ContainsKey(l.Pack.Name)).GroupBy(l => _packs[l.Pack!.Name]).OrderBy(g => g.Key).Select(g => (g.Key, g.Select(l => l.Make).Distinct().ToArray()));
    /// <summary>A rough guess at how well a package goes with a kind of unit, for dealing packages out before the player has chosen.</summary>
    public static int Fit(Package p, UnitKind k)
    {
        bool close = k is UnitKind.Brawler or UnitKind.Runner or UnitKind.Shieldbearer or UnitKind.Keg; int s = 0;
        foreach (var r in p.Attack.Concat(p.Reflexes)) if (r.On) s += r.Do == Act.Surround ? close ? 3 : -3 : r.Do == Act.BackAway ? close ? -2 : 1 : !RuleGuide.Suits(k, r.Do) ? -3 : RuleGuide.Suits(null, r.Do) && !RuleGuide.Suits(UnitKind.Decoy, r.Do) ? 3 : 0;
        return s;
    }
    /// <summary>Gives each of our squads that starts with nothing the package that suits its kind best, out of what is on the player's keys, and new units one that suits rifles. A squad that the fight itself gives a package starts with that one, here as anywhere.</summary>
    public void Deal(IReadOnlyList<Package> keys)
    {
        for (int i = 0; i < Scenario.Squads.Count; i++)
            if (Scenario.Squads[i] is { Team: 0, Package: null } q && (q.Kind.IsSoldier() || q.Kind == UnitKind.Barracks)) { var kind = q.Kind.IsSoldier() ? q.Kind : UnitKind.Rifle; Packages[i] = keys.MaxBy(p => Fit(p, kind)); }
    }
    /// <summary>The player's own places that have this package. An enemy may well use the very same one, and is never meant.</summary>
    public int[] Ours(Package p) => Enumerable.Range(0, Packages.Length).Where(i => ReferenceEquals(Packages[i], p) && Scenario.Squads[Seats[i].Squad].Team == 0).ToArray();
    /// <summary>Puts a package where the player's own squads had another.</summary>
    public void Replace(Package old, Package now) { foreach (int i in Ours(old)) Packages[i] = now; }
    /// <summary>The same fight with other packages, in the order of <see cref="Packages"/>.</summary>
    public LabFight With(Package?[] ps) => new(this, ps);
    public LabFight With(Package?[] ps, BuildPlan? plan) { var f = new LabFight(this, ps); f.Plan = plan; return f; }
    /// <summary>A copy that is safe to run on another thread while the original is edited. Each place gets a package of its own, so a unit's package also says which place it has.</summary>
    public LabFight Snapshot() { var f = With(Packages.Select(p => p?.Clone()).ToArray()); f.Plan = Plan?.Clone(); foreach (var l in f.Plan?.Lines ?? []) l.Pack = l.Pack?.Clone(); return f; }
    /// <summary>The plan the player ran in the fight as played: the last one, if there were several.</summary>
    public BuildPlan? PlanPlayed => Played?.Log.Where(x => x.Cmd.Team == 0 && (x.Cmd.Plan != null || x.Cmd.Standing != null)).Select(x => x.Cmd.Plan ?? BuildPlan.From(x.Cmd.Standing!)).LastOrDefault();
    public bool FollowsPlayer => Order == LabOrder.AsPlayed && Played != null;
    /// <summary>Where a package from the log is looked up, or minus one to use it as it was.</summary>
    public int SeatOf(int squad, Package p) => _seat.GetValueOrDefault((squad, p), -1);
    /// <summary>The squad starts without this package, because the player only handed it over during the fight.</summary>
    public bool Waits(int squad) => FollowsPlayer && _switched.Contains(squad);
    /// <summary>The same orders, some of them at other moments or left out. Who runs which package from when goes with them: a package that is never handed over now counts from never.</summary>
    public void Give(OrderMarks marks, IReadOnlyDictionary<int, int>? moves)
    {
        Played = marks.With(moves); var given = marks.Handed(Played).GroupBy(x => SeatOf(x.Squad, x.Package)).ToDictionary(g => g.Key, g => g.Min(x => x.Tick));
        Seats = Seats.Select((s, i) => { bool first = i < Scenario.Squads.Count; if (s.Trained || first && !_switched.Contains(i)) return s; return s with { From = !given.TryGetValue(i, out int at) ? float.PositiveInfinity : first ? 0 : at * World.Dt }; }).ToArray();
    }
    /// <summary>Whether the player's orders, as they stand now, never hand this package over.</summary>
    public bool Never(int place) => FollowsPlayer && float.IsInfinity(Seats[place].From);
    /// <summary>The same packages with nobody's hands: each squad starts with the first one it was given, and gets the lab's one order and no more.</summary>
    public LabFight WithoutOrders() { var f = Snapshot(); f.Order = Scenario.SurviveFor > 0 ? LabOrder.LeftAlone : LabOrder.Attack; f.Plan ??= PlanPlayed; return f; }
    /// <summary>What our squads have on here when the fight begins, written down like the last try of the real fight, which can then begin with it: see <see cref="LastTry.Deal"/>.</summary>
    /// <param name="keyOf">Which key a package is on there, or minus one.</param>
    public Dictionary<int, OnKey?[]> Taken(Tuning t, Func<Package, int> keyOf)
    {
        var f = With(Packages.Select((p, i) => Never(i) ? null : p).ToArray()); if (f.FollowsPlayer) f.Order = LabOrder.Attack; // Nobody waits there for what was only handed over on the way.
        return f.Build(t).Units.Where(u => u.Team == 0).OrderBy(u => u.Id).GroupBy(u => u.Tag).ToDictionary(g => g.Key, g => g.Select(u => u.Package is { } p ? new OnKey(keyOf(p), p.Name) : null).ToArray());
    }
    /// <summary>Two fights with the same text play out the same.</summary>
    public string Fingerprint() => Order + (FollowsPlayer ? string.Join(",", Played!.Moves.OrderBy(x => x.Key).Select(x => $" {x.Key} at {x.Value}")) : "") + "|" + string.Join("|", Packages.Select(p => { if (p == null) return "-"; var c = p.Clone(); c.Name = c.Note = ""; return c.ToJson(); })) + (Plan == null ? "" : "|" + string.Join("|", Plan.Lines.Select(l => PlanText.Describe(l) + l.On + l.X + "," + l.Y + l.Pack?.ToJson())));

    Package? PackageFor(Squad s) { for (int i = 0; i < Scenario.Squads.Count; i++) if (ReferenceEquals(Scenario.Squads[i], s)) return Waits(i) ? s.Package : Packages[i]; return s.Package; }

    // A matchup has no start of its own that matters until somebody has fought it. Two sides lined up to the hair play oddly, so even its first run is shifted a little.
    public World Build(Tuning t, ulong seed = 0, Action<Squad>? placed = null) => Scenario.Build(t, seed + 1, seed == 0 && (Scenario.Id != Matchup.Id || Played != null) ? 0 : Shift, s => { placed?.Invoke(s); return PackageFor(s); });

    /// <summary>Plays the whole fight. Seed 0 is the fixed fight; any other seed shifts the start a little, always the same way.</summary>
    public LabResult Run(Tuning t, ulong seed = 0, Recording? rec = null, CancellationToken stop = default)
    {
        var r = new LabRun(this, t, seed); rec?.Add(r.W);
        while (!r.Over) { if ((r.W.Tick & 63) == 0) stop.ThrowIfCancellationRequested(); r.Step(); rec?.Add(r.W); }
        return r.Result();
    }
}

/// <summary>One lab fight in progress. The same fight, tuning and seed always play out the same, so any moment can be reached again by replaying up to it.</summary>
public sealed partial class LabRun
{
    public LabFight Fight { get; private set; } public readonly ulong Seed; public readonly World W; readonly HashSet<int> _told = new(), _mine = new(), _enemies = new(); readonly Dictionary<int, int> _quiet = new(); readonly Queue<int> _placed = new(); int _known, _next; readonly int _home;
    /// <summary>Which of the scenario's squads each unit came with, and which of the fight's packages it was handed last. A trained unit belongs with the building that made it. A package that waits behind an order is not the one in use yet: see <see cref="Runs"/>.</summary>
    public readonly Dictionary<int, int> SquadOf = new(), SeatOf = new(); public bool Over => W.Winner >= 0;
    /// <summary>Called when the player's log hands a package to a unit of a squad.</summary>
    internal Action<int, Package, int>? Handed;

    public LabRun(LabFight f, Tuning t, ulong seed) { Fight = f; Seed = seed; _home = f.Scenario.Economy ? f.Scenario.Squads.FindIndex(q => q.Team == 0 && q.Kind.IsBuilding()) : -1; W = f.Build(t, seed, s => _placed.Enqueue(f.Scenario.Squads.FindIndex(x => ReferenceEquals(x, s)))); if (f.Plan != null) W.SetPlan(0, f.Suit(f.Plan)); Sort(); if (f.Across != null) SetOff(); _blame.See(W); }
    readonly Blame _blame = new();
    void Sort()
    {
        // Whoever is new stands at the end of the list.
        if (W.Units.Count == 0 || W.Units[^1].Id <= _known) return;
        // Squads arrive before anything is trained, in the order they were placed.
        foreach (var u in W.Units) if (u.Id > _known)
        {
            _known = u.Id; if (u.Team == 1 && u.Kind != UnitKind.Decoy) _enemies.Add(u.Id); else if (u.Team == 0 && Soldier(u)) _mine.Add(u.Id); if (_placed.Count > 0) { int q = _placed.Dequeue(); if (q >= 0) { SquadOf[u.Id] = q; SeatOf[u.Id] = u.Team == 0 && Fight.Waits(q) ? -1 : q; } continue; }
            int at = u.Package == null ? -1 : Array.FindIndex(Fight.Packages, p => ReferenceEquals(p, u.Package)); if (at >= 0) { SquadOf[u.Id] = Fight.Seats[at].Squad; SeatOf[u.Id] = at; } else if (u.Team == 0 && _home >= 0) SquadOf[u.Id] = _home;
        }
    }
    public void Step()
    {
        if (Fight.FollowsPlayer) Follow();
        if (W.Tick % 15 == 0)
        {
            // The player's own orders are the whole story until the fight they were given in was over.
            if (!Fight.FollowsPlayer) Lead(); else if (W.Tick >= Fight.Played!.End) { if (_told.Count == 0) _told.UnionWith(_mine); Lead(); }
            if (_both) Lead(1);
        }
        if (W.Tick < _late.Length) foreach (int q in _late[W.Tick]) W.Issue(new(0, OrderKind.Attack, W.Units.Where(u => SquadOf.GetValueOrDefault(u.Id, -1) == q).Select(u => u.Id).ToArray(), Fight.Across!.Value));
        W.Step(); Sort(); _blame.See(W);
    }
    /// <summary>Gives the player's own orders again, each at its moment. A package that was handed over is taken from the fight, where it may have been changed.</summary>
    void Follow()
    {
        for (var log = Fight.Played!.Log; _next < log.Count && log[_next].Tick <= W.Tick; _next++)
        {
            var c = log[_next].Cmd; if (Fight.Played.Moved.Contains(_next)) c = OrderMarks.Fits(W, c); if (Fight.Plan != null && c.Team == 0 && (c.Plan != null || c.Standing != null || c.StandingOn != null)) continue; if (!c.SetsPackage || c.Team != 0) { W.Issue(c.Team == 0 && c.Plan != null ? c with { Plan = Fight.Suit(c.Plan) } : c); continue; }
            if (c.Package is not { } p) { foreach (int id in c.Units) SeatOf[id] = -1; W.Issue(c); continue; }
            foreach (int id in c.Units) if (W.Get(id) != null) Handed?.Invoke(SquadOf.GetValueOrDefault(id, -1), p, W.Tick);
            foreach (var g in c.Units.GroupBy(id => Handed != null ? -1 : Fight.SeatOf(SquadOf.GetValueOrDefault(id, -1), p))) { foreach (int id in g) SeatOf[id] = g.Key; W.Issue(c with { Units = g.ToArray(), Package = g.Key < 0 ? p : Fight.Packages[g.Key] }); }
        }
    }
    /// <summary>Which of the fight's packages a unit runs at this moment, or minus one for none of them. Every place has a package of its own, so the package tells; without one, a unit may still be in a place that is empty.</summary>
    int Runs(Unit u) => u.Package is { } p ? PlaceOf(p) : SeatOf.GetValueOrDefault(u.Id, -1) is var s && s >= 0 && Fight.Packages[s] == null ? s : -1;
    int PlaceOf(Package? p) => p == null ? -1 : Array.FindIndex(Fight.Packages, x => ReferenceEquals(x, p));
    /// <summary>
    /// Puts other packages in the places of this fight from here on: with whoever runs the old one now, whoever has it waiting behind an order, and whoever
    /// is still to be trained with it. A rule that says the same as before goes on undisturbed, so only what really changed can make a difference.
    /// </summary>
    public void Swap(Package?[] now)
    {
        foreach (var u in W.Units)
        {
            if (Runs(u) is var s && s >= 0 && s < now.Length) { Trade(u, now[s]); SeatOf[u.Id] = s; }
            for (int i = 0; i < u.Queue.Count; i++) if (u.Queue[i].Kind == OrderKind.Swap && PlaceOf(u.Queue[i].Package) is var k && k >= 0 && k < now.Length) u.Queue[i] = u.Queue[i] with { Package = now[k] };
        }
        foreach (var l in W.Bases[0].Plan?.Lines ?? []) if (PlaceOf(l.Pack) is var k && k >= 0 && k < now.Length) l.Pack = now[k];
        for (int i = 0; i < Math.Min(now.Length, Fight.Packages.Length); i++) Fight.Packages[i] = now[i];
    }
    /// <summary>Goes on with everything that can be changed in the lab as it is in another copy of this fight: the packages, and what the base does by itself.</summary>
    public void Swap(LabFight now)
    {
        static string Lines(BuildPlan? p) => p == null ? "" : string.Join("|", p.Lines.Select(l => PlanText.Describe(l) + l.On + l.X + "," + l.Y)); Swap(now.Packages); if (Lines(Fight.Plan) == Lines(now.Plan)) return; Fight = now.With(now.Packages.ToArray()); var plan = now.Plan; bool on = true;
        // Back to how it was played means whatever the player had told the base by this moment.
        if (plan == null)
        {
            if (now.Scenario.StandingOrders is { Count: > 0 } first) plan = BuildPlan.From(first); foreach (var (_, c) in now.Played?.Log.Take(_next) ?? []) if (c.Team == 0) { plan = c.Plan ?? (c.Standing != null ? BuildPlan.From(c.Standing) : plan); on = c.StandingOn ?? on; }
        }
        W.SetPlan(0, plan == null ? null : Fight.Suit(plan)); W.Bases[0].PlanOn = on;
    }
    static void Trade(Unit u, Package? p)
    {
        int Now(Part part, int i) => u.Package is not { } was || p == null || i < 0 || i >= was[part].Count ? -1 : i < p[part].Count && Says(p[part][i]) == Says(was[part][i]) ? i : p[part].FindIndex(r => Says(r) == Says(was[part][i]));
        (u.RuleIndex, u.AimIndex) = (Now(u.RulePart, u.RuleIndex), Now(u.RulePart, u.AimIndex)); Same(ref u.Keep); Same(ref u.KeepReflex); u.Package = p;
        void Same(ref Upkeep k) { if (k.Rule == null) return; k.Index = Now(k.Part, k.Index); if (k.Index < 0) k = default; else k.Rule = p![k.Part][k.Index]; }
    }
    static string Says(Rule r) => new Package { Attack = { r } }.ToJson();
    public LabResult Result()
    {
        var mine = W.Units.Where(u => u.Team == 0 && Soldier(u)).ToList(); int left = mine.Count, there = W.Units.Count(u => u.Team == 1 && u.Kind != UnitKind.Decoy);
        var r = new LabResult(Seed, W.Winner == 0, Fight.Goal.Met(W.Winner == 0, left, W.Time), left, _mine.Count, there, _enemies.Count, _mine.Count == 0 ? 0 : mine.Sum(u => u.HpShare) / _mine.Count, W.Time, W.GateLost); return r with { Mishap = _blame.Say(r, Fight.Goal, Fight.Scenario.TimeLimit), Near = HowNear() };
    }
    static bool Soldier(Unit u) => u.Kind.IsSoldier();

    /// <summary>
    /// Stands in for a player who gives each squad one order and lets go: to attack the enemy nearest to that squad, and again whenever the squad has
    /// stood about for a second. An enemy that another squad is nearer to is left to that squad, so squads on separate roads each stay on their own. A squad with a gate behind it is told to attack from where it stands instead.
    /// </summary>
    void Lead(int team = 0)
    {
        var squads = W.Units.Where(u => u.Team == team && Soldier(u)).GroupBy(u => SquadOf.GetValueOrDefault(u.Id, -1)).ToList(); var mids = squads.ToDictionary(g => g.Key, g => Middle(g.Select(u => u.Pos)));
        foreach (var g in squads)
        {
            var us = g.ToList(); var to = us.Where(u => _told.Add(u.Id)).ToList(); if (team == 0 && Fight.Order == LabOrder.LeftAlone) continue;
            bool busy = us.Any(u => u.Order.Kind != OrderKind.Idle || u.Phase != Phase.Ready || u.Reload > 0 || u.AttackersNow > 0 || u.Mending || u.Vel.LengthSquared() > 0.05f), again = false;
            if (busy) _quiet[g.Key] = 0; else if ((_quiet[g.Key] = _quiet.GetValueOrDefault(g.Key) + 1) > 2) { to = us; again = true; _quiet[g.Key] = 0; }
            if (to.Count == 0 || (team == 0 && W.MindPost(Fight.Scenario, to, W.Units.Where(u => u.Team == 1)))) continue; var mid = mids[g.Key]; float Off(Unit u) => Vector2.DistanceSquared(u.Pos, mid);
            var foes = W.Units.Where(u => u.Team != team).OrderBy(Off).ToList(); var foe = foes.Find(u => mids.Values.All(m => Vector2.DistanceSquared(u.Pos, m) >= Off(u))) ?? foes.FirstOrDefault(); if (foe == null && again) continue;
            // With nobody there yet, look toward where the first of them will come from.
            var at = foe?.Pos ?? Fight.Scenario.Squads.Where(s => s.Team == 1).OrderBy(s => s.At).Select(s => new Vector2(s.X, s.Y)).Append(mid).First();
            W.Issue(new(team, OrderKind.Attack, to.Select(u => u.Id).ToArray(), at));
        }
    }
    /// <summary>For each of the first moments, which of our squads set off then, and whether theirs are sent on as ours are. Only where both sides are treated alike.</summary>
    List<int>[] _late = []; bool _both;
    /// <summary>Theirs are told by the scenario, a little late. Ours get their first order the same way.</summary>
    void SetOff()
    {
        var squads = Fight.Scenario.Squads; _both = squads.Any(s => s.Team == 1 && s.Attack != null); foreach (var u in W.Units) _told.Add(u.Id); if (Fight.Order != LabOrder.Attack) return;
        _late = Enumerable.Range(0, (int)(LabFight.Shift * World.Rate) + 1).Select(_ => new List<int>()).ToArray(); for (int q = 0; q < squads.Count; q++) if (squads[q].Team == 0) _late[(int)(W.Rand() * LabFight.Shift * World.Rate)].Add(q);
    }
    static Vector2 Middle(IEnumerable<Vector2> ps) { Vector2 m = default; int n = 0; foreach (var p in ps) { m += p; n++; } return n == 0 ? m : m / n; }
}

/// <summary>Many varied runs of one fight, played on background threads.</summary>
public sealed partial class Batch
{
    /// <summary>Leaves a few cores for drawing.</summary>
    public static int Threads = Math.Max(1, Environment.ProcessorCount - 3);
    readonly LabResult?[] _r; readonly CancellationTokenSource _stop = new(); int _done;
    public readonly LabFight Fight; public readonly Tuning Tuning; public int Count => _r.Length; public int Done => Volatile.Read(ref _done); public Task Work { get; }
    public bool Finished => Work.IsCompletedSuccessfully; public Exception? Error => Work.IsFaulted ? Work.Exception?.GetBaseException() : null;

    public Batch(LabFight f, Tuning t, int count = 100)
    {
        Fight = f.Snapshot(); Tuning = t.Clone(); _r = new LabResult?[count];
        var opt = new ParallelOptions { MaxDegreeOfParallelism = Threads, CancellationToken = _stop.Token };
        Work = Task.Run(() => Parallel.For(0, count, opt, i => { _r[i] = Fight.Run(Tuning, (ulong)i + 1, null, _stop.Token); Interlocked.Increment(ref _done); }));
    }
    public void Cancel() => _stop.Cancel();

    List<LabResult>? _all;
    public List<LabResult> Results => _all != null && _all.Count == Count ? _all : _all = _r.Where(x => x != null).Select(x => x!).ToList();
    public float PassRate => Avg(r => r.Passed ? 1 : 0); public float WinRate => Avg(r => r.Won ? 1 : 0);
    public float Left => Avg(r => r.Left); public float Seconds => Avg(r => r.Seconds);
    public List<LabResult> Failures => Results.Where(r => !r.Passed).ToList();
    /// <summary>How far luck may have moved the rate, in points either way. Zero when every run ended alike: then the squares say it all.</summary>
    public int GiveOrTake { get { int n = Results.Count, k = Results.Count(r => r.Passed); if (k == 0 || k == n) return 0; var (low, high) = Sweep.Luck(k, n); return (int)MathF.Round((high - low) * 50); } }
    /// <summary>Whether these runs did better or worse than others of the same starts by more than luck would.</summary>
    public bool Differs(Batch from)
    {
        var was = from.Results.ToDictionary(r => r.Seed, r => r.Passed); int up = 0, down = 0; foreach (var r in Results) if (was.TryGetValue(r.Seed, out bool w) && w != r.Passed) { if (r.Passed) up++; else down++; }
        return Sweep.MoreThanLuck(up, down) || Sweep.MoreThanLuck(down, up);
    }
    float Avg(Func<LabResult, float> f) { var r = Results; return r.Count == 0 ? 0 : r.Average(f); }
}

/// <summary>How much each rule was used in a recorded fight, as a share of the time units spent under orders from the package.</summary>
public static class RuleUse
{
    /// <summary>For how many units and moments each rule was at work, and how many there were in all.</summary>
    public static (Dictionary<(Part Part, int Rule), float> Times, float All) Count(Recording rec, Package p)
    {
        var n = new Dictionary<(Part, int), float>(); float all = 0;
        foreach (var f in rec.Frames) foreach (var u in f.Units)
        {
            if (!ReferenceEquals(u.Package, p) || u.Rule < 0) continue; all++;
            n[(u.Part, u.Rule)] = n.GetValueOrDefault((u.Part, u.Rule)) + 1; if (u.Aim >= 0) n[(u.Part, u.Aim)] = n.GetValueOrDefault((u.Part, u.Aim)) + 1;
        }
        return (n, all);
    }
    /// <summary>The share of the time each rule was at work, for everybody who was counted.</summary>
    public static Dictionary<(Part Part, int Rule), float> Of(params (Dictionary<(Part Part, int Rule), float> Times, float All)[] counts) { float all = Math.Max(1, counts.Sum(c => c.All)); return counts.SelectMany(c => c.Times).GroupBy(x => x.Key).ToDictionary(g => g.Key, g => g.Sum(x => x.Value) / all); }
    public static Dictionary<(Part Part, int Rule), float> Of(Recording rec, Package p) => Of(Count(rec, p));
}

/// <summary>Goes back to one moment of a fight and asks every unit what it was thinking.</summary>
public static class Moment
{
    /// <param name="frame">Which recorded frame to explain. Its decisions were made in the step that led to it.</param>
    /// <param name="now">Packages to judge that moment by, one for each place in the fight, or null for the ones that were really in use.</param>
    public static Dictionary<int, Thinking> Of(LabFight f, Tuning t, ulong seed, int frame, Package?[]? now = null, int swapAt = -1, LabFight? swap = null, CancellationToken stop = default)
    {
        var r = new LabRun(f.Snapshot(), t, seed); frame = Math.Max(1, frame);
        while (r.W.Tick < frame - 1 && !r.Over) { if ((r.W.Tick & 63) == 0) stop.ThrowIfCancellationRequested(); if (r.W.Tick == swapAt && swap != null) r.Swap(swap); r.Step(); }
        if (r.W.Tick == swapAt && swap != null) r.Swap(swap); if (now != null) r.Swap(now);
        return Listen(r.W, r.Step);
    }
    /// <summary>The same for a fight that was played by hand, from its list of orders.</summary>
    public static Dictionary<int, Thinking>? Of(Scenario sc, Tuning t, IReadOnlyList<(int Tick, Command Cmd)> log, Frame shown) => new Explainer(sc, t).At(shown, log);
    internal static Dictionary<int, Thinking> Listen(World w, Action step)
    {
        var d = new Dictionary<int, Thinking>(); w.Watching = (u, near) => d[u.Id] = w.Think(u, near, u.Package); step(); w.Watching = null;
        // Whoever finished an order in this very step has the package that waited behind it by now, and has not read that one yet.
        foreach (var u in w.Units) if (d.TryGetValue(u.Id, out var th) && !ReferenceEquals(th.Package, u.Package)) d[u.Id] = World.Switched(u); return d;
    }
}

/// <summary>
/// Explains a fight that was played by hand, one moment after the other. Going forward it only plays what lies in between, so the replay of a whole game can be explained while it runs.
/// </summary>
public sealed class Explainer(Scenario sc, Tuning t)
{
    World? _w; readonly List<Command> _given = new(); /// <summary>How often it had to play the fight from the start.</summary>
    public int Starts { get; private set; }
    /// <param name="shown">The recorded moment.</param> <param name="log">Every order of the fight, as far as it has gone.</param>
    /// <returns>What every unit was thinking, or null if the fight does not come out the way it was recorded.</returns>
    public Dictionary<int, Thinking>? At(Frame shown, IReadOnlyList<(int Tick, Command Cmd)> log)
    {
        int frame = Math.Max(1, shown.Tick); if (_w == null || _w.Tick >= frame || !Same(log)) { _w = sc.Build(t); _given.Clear(); Starts++; }
        while (_w.Tick < frame - 1) Next(log); var got = Moment.Listen(_w, () => Next(log));
        // Say nothing rather than something wrong if the replay did not come out the same.
        if (shown.Tick == 0) return got; if (_w.Units.Count != shown.Units.Length) return null; for (int i = 0; i < _w.Units.Count; i++) if (_w.Units[i].Id != shown.Units[i].Id || Vector2.DistanceSquared(_w.Units[i].Pos, shown.Units[i].Pos) > 1e-6f) return null;
        // Orders given while the clock stood still are in the picture already, and the step that led to it knew nothing of them. Then it is the next step that has to be explained.
        if (!Ordered(shown)) return got; var next = _w.Fork(); foreach (var (tick, c) in log) if (tick == shown.Tick) next.Issue(c); return Moment.Listen(next, next.Step);
    }
    /// <summary>Whether somebody in the picture has another package or another order than the step before left them with.</summary>
    bool Ordered(Frame shown)
    {
        for (int i = 0; i < shown.Units.Length; i++) if (_w!.Units[i] is var u && shown.Units[i] is var s && (!ReferenceEquals(u.Package, s.Package) || u.Order.Kind != s.Order || u.Order.Point != s.OrderPoint)) return true; return false;
    }
    void Next(IReadOnlyList<(int Tick, Command Cmd)> log) { while (_given.Count < log.Count && log[_given.Count].Tick <= _w!.Tick) { _given.Add(log[_given.Count].Cmd); _w.Issue(_given[^1]); } _w!.Step(); }
    /// <summary>Whether what has been played so far still belongs to these orders. After taking over from a replay it does not.</summary>
    bool Same(IReadOnlyList<(int Tick, Command Cmd)> log)
    {
        if (log.Count < _given.Count || (log.Count > _given.Count && log[_given.Count].Tick < _w!.Tick)) return false; for (int i = 0; i < _given.Count; i++) if (!ReferenceEquals(log[i].Cmd, _given[i])) return false; return true;
    }
}

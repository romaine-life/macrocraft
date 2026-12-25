using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>How good a pair of hands is. Times are in seconds.</summary>
public sealed record BotSkill(string Name, float Apm, float React, float ReactSpread, float Timing, float LookTime, float Dwell, float Notice, float Slip)
{
    /// <summary>React is the delay between something happening and the first order that can depend on it.
    /// Timing is the usual error in a practised rhythm, Slip the usual error in where a click lands.</summary>
    public static readonly BotSkill Casual = new("casual", 80, .30f, .05f, .14f, .60f, 1.4f, .45f, .7f);
    public static readonly BotSkill Good = new("good", 150, .26f, .04f, .06f, .42f, .8f, .80f, .35f);
    public static readonly BotSkill Expert = new("expert", 250, .22f, .02f, .03f, .30f, .4f, .95f, .2f);
    public static readonly BotSkill[] All = [Casual, Good, Expert];
}

public enum FocusOn { Nearest, Weakest, Dangerous, Captain }
public enum StepWay { None, Back, Forward }
public enum SwapWhen { Never, FacingRanged, Outnumbered, Hurt, FacingHound, FacingRam, HornUp, /* the nearest guns are the ones that shell the spot you would jump to */ FacingGuessers }

/// <summary>Which package a squad is given, and which one the player swaps to when things change. -1 means by hand.</summary>
public readonly record struct PackageUse(int First, int Then = -1, SwapWhen When = SwapWhen.Never);

/// <summary>What a player has decided to try. Fights are fixed and retry is instant, so players settle on one by practice.</summary>
public sealed partial record BotPlan
{
    public bool Wait { get; init; }
    /// <summary>In fights with an objective: go for what the fight is about before whoever is nearest.</summary>
    public bool Goal { get; init; }
    /// <summary>With an objective: come at it by the top edge (-1), the bottom edge (1) or straight (0). Squads may differ.</summary>
    public int Side { get; init; } public int SideOf { get; init; }
    public StepWay Step { get; init; } = StepWay.Back;
    /// <summary>Back off when a melee enemy is nearer than this.</summary>
    public float Room { get; init; } = 5;
    public FocusOn Focus { get; init; }
    /// <summary>Extra seconds to stand still for each shot. Too short and the next move cancels it.</summary>
    public float Linger { get; init; } = .15f;
    /// <summary>
    /// How long it walks between two shots before it clicks attack again, in seconds. Then whoever still has to turn, or to walk on until he can hit somebody, does so while
    /// the weapons load. Zero: it walks for as long as they take to load, and those are late.
    /// </summary>
    public float Stride { get; init; }
    public bool Swing { get; init; } = true;
    public bool Dodge { get; init; } = true;
    public bool Fallback { get; init; }
    /// <summary>Looks at the enemy captain's flag: gives no ground to a hound whose horn is ready, and keeps backing off from a ram.</summary>
    public bool ReadsFlags { get; init; } = true;
    /// <summary>Sends one unit ahead to waste a captain's charge, and strikes with the rest while the enemy is worn out.</summary>
    public bool Baits { get; init; }
    /// <summary>Use the ability key by hand.</summary>
    public bool Abilities { get; init; } = true;
    /// <summary>Hold the kegs back and send them one at a time with the ability key, with or without a package.</summary>
    public bool Ration { get; init; } = true;
    /// <summary>How near somebody worth hitting has to be before their own captain is told to blow.</summary>
    public float HornNear { get; init; } = 3;
    /// <summary>And how many of them there have to be. Somebody who has lost to the second crowd knows not to spend it on the first. Zero: there is no such captain.</summary>
    public int HornCount { get; init; }
    /// <summary>Drive all units of one kind as one squad, whatever group they started in.</summary>
    public bool Merge { get; init; }
    /// <summary>Send everyone at the same enemy instead of each squad at its nearest.</summary>
    public bool Together { get; init; } = true;
    /// <summary>Each squad goes on along the road it is on, whoever else is fighting next to it.</summary>
    public bool OwnRoad { get; init; }
    /// <summary>Seconds the shooters hang back behind the front line.</summary>
    public float Lead { get; init; }
    /// <summary>In fights with a base: how many workers to aim for, what to train, and whether that comes before the fighting.</summary>
    public int Workers { get; init; } = 9;
    public UnitKind Train { get; init; } = UnitKind.Rifle;
    public bool BaseFirst { get; init; }
    /// <summary>Let standing orders do the training. Counts as automation, like a package.</summary>
    public bool Standing { get; init; }
    /// <summary>By squad key; see <see cref="HumanBot.KeyOf(int, UnitKind, bool)"/>.</summary>
    public IReadOnlyDictionary<int, PackageUse> Use { get; init; } = new Dictionary<int, PackageUse>();

    public BotPlan Mutate(Random r, IReadOnlyList<int> keys, int packages, bool economy = false)
    {
        if (economy && r.Next(3) == 0) return r.Next(3) switch { 0 => this with { Workers = 6 + r.Next(7) }, 1 => this with { Train = World.FromBarracks[r.Next(4)] }, _ => this with { BaseFirst = !BaseFirst } };
        var p = this; int n = 1 + r.Next(3); if (keys.Any(k => k % 100 == (int)UnitKind.Keg) && r.Next(4) == 0) p = p with { Ration = !p.Ration };
        if (HornCount > 0 && r.Next(3) == 0) p = p with { HornCount = 1 + r.Next(5) * 2, HornNear = 2 + r.Next(3) };
        if (Feints > 0 && r.Next(2) == 0) { var o = p.Feigning(r); p = r.Next(4) switch { 0 => p with { Feints = o.Feints }, 1 => p with { Dare = o.Dare }, 2 => p with { Retreat = o.Retreat }, _ => p with { Again = o.Again } }; }
        if (Stride > 0 && r.Next(2) == 0) p = p.Striding(r);
        for (int i = 0; i < n; i++) p = r.Next(packages > 0 ? 18 : 13) switch
        {
            0 => p with { Wait = !p.Wait }, 1 => p with { Step = (StepWay)r.Next(3) }, 2 => p with { Room = 3 + r.Next(9) * .5f },
            3 => p with { Focus = (FocusOn)r.Next(4) }, 4 => p with { Swing = !p.Swing }, 5 => p with { Dodge = !p.Dodge }, 6 => p with { Fallback = !p.Fallback },
            7 => p with { Merge = !p.Merge }, 8 => p with { Together = !p.Together }, 9 => p with { Lead = r.Next(5) * .75f }, 10 => p with { Linger = r.Next(7) * .05f }, 11 => p with { ReadsFlags = !p.ReadsFlags }, 12 => p with { Baits = !p.Baits },
            _ => p with { Use = Reassign(p.Use, r, keys, packages) },
        };
        return p;
    }
    /// <summary>The same plan, but between two shots it clicks attack again after a few steps instead of when the weapons are loaded.</summary>
    public BotPlan Striding(Random r) => this with { Step = Step == StepWay.None ? (StepWay)(1 + r.Next(2)) : Step, Stride = .15f + r.Next(5) * .1f };
    static Dictionary<int, PackageUse> Reassign(IReadOnlyDictionary<int, PackageUse> old, Random r, IReadOnlyList<int> keys, int packages)
    {
        var d = new Dictionary<int, PackageUse>(old); if (keys.Count == 0) return d;
        d[keys[r.Next(keys.Count)]] = r.Next(3) > 0 || packages < 2 ? new(r.Next(-1, packages)) : new(r.Next(packages), r.Next(packages), (SwapWhen)r.Next(1, 7));
        return d;
    }
    public string Words(IReadOnlyList<Package> given)
    {
        string N(int i) => i < 0 || i >= given.Count ? "by hand" : given[i].Name;
        var s = new List<string> { Goal ? "goes for the objective" : "fights whoever is there", Wait ? "waits for them" : "goes to them", Step == StepWay.None ? "stands to shoot" : $"steps {Step.ToString().ToLowerInvariant()} between shots{(Stride > 0 ? $" for {Stride:0.##}s" : "")}", $"backs off inside {Room:0.##}", $"aims {Focus.ToString().ToLowerInvariant()}" };
        if (Swing) s.Add("swings melee round"); if (Dodge) s.Add("dodges"); if (Fallback) s.Add("pulls hurt squads back"); if (ReadsFlags) s.Add("reads flags"); if (Baits) s.Add("baits captains"); if (Feints > 0) s.Add(FeintWords); if (Merge) s.Add("merges squads"); if (Step != StepWay.None || Room > 0) s.Add($"lingers {Linger:0.##}s"); if (Together) s.Add("keeps together"); if (OwnRoad) s.Add("each squad keeps to its road"); if (Lead > 0) s.Add($"shooters {Lead:0.##}s behind");
        if (Standing) s.Add($"standing orders for {Workers} workers and {Train.ToString().ToLowerInvariant()}s");
        foreach (var (k, u) in Use.OrderBy(x => x.Key)) if (u.First >= 0) s.Add($"{(k >= 100 ? "group " + k / 100 + " " : "")}{((UnitKind)(k % 100)).ToString().ToLowerInvariant()}: {N(u.First)}{(u.When == SwapWhen.Never ? "" : $", then {N(u.Then)} when {u.When}")}");
        return string.Join(", ", s);
    }
}

/// <summary>
/// A stand-in for a person at the keyboard. It reads the battle as it was a reaction time ago, sees only what its side sees,
/// has a limited number of actions a minute, orders whole squads, and can only order squads near where it is looking.
/// Call <see cref="Act"/> once before each World.Step.
/// </summary>
public sealed partial class HumanBot
{
    /// <summary>Squads farther than this from where the player is looking cannot be given orders.</summary>
    public const float Screen = 20;
    /// <summary>Actions that can be fired off in a quick burst before the average rate bites.</summary>
    public const float Burst = 3;

    public readonly record struct Deed(int Tick, int Squad, int Cost, Vector2 Focus, Vector2 SquadAt, int InfoTick, bool BeforeStart);
    /// <summary>Everything the player did, for checking that the limits hold.</summary>
    public readonly List<Deed> Deeds = new();
    public Vector2 Focus { get; private set; }

    struct Sight { public int Id, Tag; public UnitKind Kind; public Vector2 Pos, Vel; public float Hp, Share, Reload; public bool Idle, Shelled, Aiming, FieldUp, Jammed; public float Rest; public Vector2 AimDir; public Package? Pkg; public Flag Flag; public bool Captain, HornReady, HornUp, Charging, Worn, OffGuard, Guesses; public Vector2 Looks; }
    struct ShellSight { public Vector2 Src, At; public int Fired, Lands; }
    sealed class View { public int Tick; public float Minerals; public readonly List<Sight> Mine = new(), Foes = new(); public readonly List<ShellSight> Shells = new(); }
    sealed class Squad
    {
        public int Key; public UnitKind Kind; public readonly List<Sight> Us = new(); public Vector2 Mid; public float Share;
        public int NextAt, AttackAt = -999, ShotAt = -999, SwungAt = -999, FellAt = -999, SwapAt = -999, UseAt, LookedAt, Pkg = -1, Target; public bool MoveNext, Attacking, Ordered; public Vector2 Home; public int DodgeOf = -1; public bool WillDodge, Walking, Stands; /* turning back on purpose */ public int Turned, TurnAt; public float Nerve; public bool Walks, GoingBack, WentIn, Fooled; /// <summary>Aiming a throw until then. Another order would call it off.</summary>
        public int Throwing;
    }
    readonly record struct Want(float Priority, Command Cmd, Action<int> Done);

    readonly BotSkill _k; readonly BotPlan _p; readonly IReadOnlyList<Package> _given; readonly Scenario _s; readonly Random _r;
    readonly View[] _views = new View[32]; readonly Dictionary<int, Squad> _squads = new(); readonly List<Vector2> _places = new();
    float _tokens = Burst; int _busyUntil, _blindUntil, _lookedAt, _lag, _selected = -1; View _v = null!; World _w = null!;

    public HumanBot(Scenario s, BotSkill skill, BotPlan plan, int seed)
    {
        _s = s; _k = skill; _p = plan; _given = s.Given; _r = new(seed);
        for (int i = 0; i < _views.Length; i++) _views[i] = new() { Tick = -1 };
        // Fights are fixed, so after a try or two the player knows where the enemy starts.
        foreach (var q in s.Squads) if (q.Team == 1) _places.Add(new(q.X, q.Y));
        _lag = Lag();
    }

    public static int KeyOf(int tag, UnitKind kind, bool merge) => (merge ? 0 : tag * 100) + (int)kind;

    /// <summary>Guns whose shells always come down where you would jump to. After a try or two everybody knows which ones those are.</summary>
    public static bool Guesses(Package? p) => p != null && p.Attack.Exists(r => r.Do == Sim.Act.ShootAhead && r.Value > 0);

    /// <summary>Plays a whole fight. The fight itself never varies; only the hands do.</summary>
    public static World Play(Scenario s, Tuning t, BotSkill skill, BotPlan plan, int seed) => Play(s, t, skill, plan, seed, out _);
    public static World Play(Scenario s, Tuning t, BotSkill skill, BotPlan plan, int seed, out HumanBot bot)
    {
        var w = s.Build(t, 1, 0, q => q.Team == 0 ? null : q.Package); bot = new HumanBot(s, skill, plan, seed);
        while (w.Winner < 0) { bot.Act(w); w.Step(); }
        return w;
    }

    float Gauss() { float a = 0; for (int i = 0; i < 6; i++) a += _r.NextSingle(); return (a - 3) / .7071f; }
    static int Ticks(float s) => (int)MathF.Round(s * World.Rate);
    int Lag() => Math.Max(Ticks(_k.React - _k.ReactSpread), Ticks(_k.React + Gauss() * _k.ReactSpread));
    /// <summary>The shortest delay this player ever manages, in ticks.</summary>
    public int FastestReaction => Ticks(_k.React - _k.ReactSpread);
    int Around(float seconds) => Math.Max(1, Ticks(seconds + Gauss() * _k.Timing));
    Vector2 Slip(Vector2 p) => p + new Vector2(Gauss(), Gauss()) * _k.Slip;

    // ---------------------------------------------------------------- seeing

    void Record(World w)
    {
        var v = _views[w.Tick % _views.Length]; v.Tick = w.Tick; v.Minerals = w.Minerals[0]; v.Mine.Clear(); v.Foes.Clear(); v.Shells.Clear(); v.Mine.EnsureCapacity(w.Units.Count); v.Foes.EnsureCapacity(w.SeenBy(0).Count);
        foreach (var u in w.Units) if (u.Team == 0) v.Mine.Add(new() { Id = u.Id, Tag = u.Tag, Kind = u.Kind, Pos = u.Pos, Vel = u.Vel, Hp = u.Hp, Share = u.HpShare, Reload = u.Reload, Idle = u.Order.Kind == OrderKind.Idle, Shelled = u.Shell != null, Pkg = u.Package, Rest = u.AbilityLeft, FieldUp = u.FieldWanted, Jammed = u.Jammed, HornReady = w.HornReady(u) });
        // Rules are fooled by decoys; a person can see they are cloth.
        foreach (var u in w.SeenBy(0)) if (u.Alive) v.Foes.Add(new() { Id = u.Id, Kind = u.Kind, Pos = u.Pos, Vel = u.Vel, Hp = u.Hp, Share = u.HpShare, Aiming = u.HookAim > 0, AimDir = u.HookDir, Captain = u.IsCaptain, Flag = u.Horn is { } h && w.Get(h.Captain) != null ? h.Flag : Flag.None, HornReady = u.Horn is { Rest: < 1 }, HornUp = u.Horn is { Raised: true }, Charging = u.Charge > 0, Worn = u.Worn > .5f, OffGuard = World.OffGuard(u) > 0, Looks = new(MathF.Cos(u.Facing), MathF.Sin(u.Facing)), Guesses = Guesses(u.Package) });
        foreach (var s in w.Shells) if (s.Team == 1) v.Shells.Add(new() { Src = s.Src, At = s.VictimAt, Fired = s.Fired, Lands = s.Lands });
    }

    void Group(View v)
    {
        foreach (var q in _squads.Values) { q.Us.Clear(); q.Mid = default; q.Share = 0; }
        foreach (ref readonly var m in Each(v.Mine))
        {
            if (m.Kind == UnitKind.Worker || (m.Kind.IsBuilding() && !_s.Economy)) continue;
            int key = m.Kind.IsBuilding() ? 8000 + (int)m.Kind : m.Id == _w.Protect ? 9900 + (int)m.Kind : m.Id == _bait ? BaitKey + (int)m.Kind : KeyOf(m.Tag, m.Kind, _p.Merge);
            if (!_squads.TryGetValue(key, out var q)) _squads[key] = q = new() { Key = key, Kind = m.Kind, NextAt = v.Tick == 0 ? 0 : _w.Tick + 1, Home = Post() ?? _s.Rally ?? m.Pos };
            q.Us.Add(m); q.Mid += m.Pos; q.Share += m.Share;
        }
        foreach (var q in _squads.Values) if (q.Us.Count > 0)
        {
            q.Mid /= q.Us.Count; if (!q.Ordered && v.Tick < 3 && Post() == null) q.Home = q.Mid;
            // Reinforcements may not carry what the rest of the squad does yet.
            var first = q.Us[0].Pkg; bool same = true; foreach (ref readonly var u in Each(q.Us)) same &= u.Pkg == first; q.Pkg = same ? first == null ? -1 : IndexOf(first) : -2;
        }
    }

    // ---------------------------------------------------------------- acting

    public void Act(World w)
    {
        _w = w; Record(w);
        _tokens = MathF.Min(Burst, _tokens + _k.Apm / 60 * World.Dt);
        if (w.Tick == 0) Open(w);
        if (w.Tick < _busyUntil || w.Tick < _blindUntil || _tokens < 1) return;
        _v = _views[Math.Max(0, w.Tick - _lag) % _views.Length]; PickBait(); Group(_v);

        Want? best = null; Squad? who = null; Squad? away = null; float awayNeed = 0;
        foreach (var q in _squads.Values)
        {
            if (q.Us.Count == 0) continue;
            if (Vector2.Distance(q.Mid, Focus) > Screen) { float n = NeedFromMinimap(q); if (n > awayNeed) { awayNeed = n; away = q; } continue; }
            q.LookedAt = w.Tick;
            if (Decide(q) is { } want && (best == null || want.Priority > best.Value.Priority)) { best = want; who = q; }
        }
        // Looking elsewhere costs an action and time, and nothing there can be acted on until it has been taken in.
        if (away != null && w.Tick - _lookedAt >= Ticks(_k.Dwell) && awayNeed > (best?.Priority ?? 0) + (best == null ? 0 : .5f))
        {
            Focus = away.Mid; _lookedAt = w.Tick; _tokens -= 1; _selected = away.Key; int look = Around(_k.LookTime);
            _busyUntil = w.Tick + look; _blindUntil = _busyUntil + (_lag = Lag()); return;
        }
        if (best is not { } b || who == null) return;
        int cost = _selected == who.Key ? 1 : 2; if (_tokens < cost) return;
        _tokens -= cost; _selected = who.Key; _busyUntil = w.Tick + Ticks(.1f * cost);
        w.Issue(b.Cmd); Deeds.Add(new(w.Tick, who.Key, cost, Focus, who.Mid, _v.Tick, false)); who.Ordered = true; b.Done(w.Tick); _lag = Lag();
    }

    /// <summary>The game waits for the first order, so packages can be picked before the clock starts.</summary>
    void Open(World w)
    {
        Group(_views[0]); Vector2 mid = default; int n = 0;
        foreach (var q in _squads.Values)
        {
            if (q.Kind.IsBuilding()) continue;
            mid += q.Mid * q.Us.Count; n += q.Us.Count;
            if (Use(q) is { First: >= 0 } u) { w.Issue(SetPackage(q, u.First)); Deeds.Add(new(0, q.Key, 0, q.Mid, q.Mid, 0, true)); }
        }
        if (n > 0) Focus = mid / n;
        if (!_s.Economy) return;
        // New units carry their barracks' package.
        var barracks = _squads.Values.FirstOrDefault(q => q.Kind == UnitKind.Barracks);
        if (barracks != null && _p.Use.TryGetValue(KeyOf(barracks.Us[0].Tag, _p.Train, _p.Merge), out var b) && b.First >= 0 && b.First < _given.Count) w.Issue(SetPackage(barracks, b.First));
        if (_p.Standing) w.Issue(new(0, OrderKind.Idle, [], Standing: [new() { Make = UnitKind.Worker, AtMinerals = 50, UpTo = _p.Workers }, new() { Make = _p.Train, AtMinerals = 50, UpTo = 60 }]));
    }

    int IndexOf(Package p) { for (int i = 0; i < _given.Count; i++) if (_given[i] == p) return i; return -2; }
    PackageUse? Use(Squad q) => q.Key < 8000 && _p.Use.TryGetValue(q.Key, out var u) && u.First < _given.Count && u.Then < _given.Count ? u : null;
    static int[] Ids(Squad q) => q.Us.Select(x => x.Id).ToArray();
    Command SetPackage(Squad q, int i) => new(0, OrderKind.Idle, Ids(q), SetsPackage: true, Package: i < 0 ? null : _given[i]);
    UnitStats Stats(UnitKind k) => _w.T[k];
    bool Shooter(UnitKind k) => Stats(k).Range >= 2;

    /// <summary>Press the training key once: a worker until there are enough, then soldiers, whenever there is money.</summary>
    Want? Produce(Squad q)
    {
        if (_p.Standing || _w.Tick < q.NextAt) return null; int workers = 0; foreach (var m in _v.Mine) if (m.Kind == UnitKind.Worker) workers++;
        bool depot = q.Kind == UnitKind.Depot; if (depot && workers >= _p.Workers) return null;
        var make = depot ? UnitKind.Worker : _p.Train; if (_v.Minerals < Stats(make).Cost) return null;
        return new(_p.BaseFirst ? 3.8f : 1.8f, new(0, OrderKind.Idle, Ids(q), Train: make), n => q.NextAt = n + (depot ? Ticks(Stats(make).BuildTime) : Around(.4f)));
    }

    float NeedFromMinimap(Squad q)
    {
        if (q.Kind.IsBuilding()) return Produce(q)?.Priority ?? 0;
        float since = (_w.Tick - q.LookedAt) * World.Dt, d = float.MaxValue; foreach (ref readonly var f in Each(_v.Foes)) d = MathF.Min(d, Vector2.Distance(f.Pos, q.Mid));
        bool minded = q.Pkg >= 0; if (Use(q) is { } u && u.First >= 0 && q.Pkg < 0) return 4;
        if (Alarm(q) is > 0 and var alarm) return alarm; if (d < 11) return (minded ? 1.2f : 3f) + MathF.Min(1.5f, since * .3f);
        return !q.Ordered && !_p.Wait ? 2.5f : MathF.Min(1.2f, since * .12f);
    }

    // ---------------------------------------------------------------- deciding

    float Ahead => (_w.Tick - _v.Tick) * World.Dt;
    Vector2 Now(in Sight s) => s.Pos + s.Vel * Ahead;

    Want? Decide(Squad q)
    {
        if (q.Kind.IsBuilding()) return Produce(q);
        int t = _w.Tick; var s = Stats(q.Kind);
        // The nearest enemy to any of the squad, and the nearest one that has to touch us to hurt us.
        // Gaps go a little below zero when bodies touch, so never compare one with a limit of zero.
        float near = float.MaxValue, melee = float.MaxValue, share = q.Share / q.Us.Count; Sight nf = default, mf = default; int inReach = 0;
        foreach (ref readonly var u in Each(q.Us))
        {
            bool reach = false;
            foreach (ref readonly var f in Each(_v.Foes))
            {
                if (f.Kind.IsBuilding() && _v.Foes.Count > 1 && near < 99) continue;
                float g = Vector2.Distance(Now(u), Now(f)) - s.Radius - Stats(f.Kind).Radius; if (g + (Stats(f.Kind).Damage <= 0 ? 6 : 0) < near) { near = g; nf = f; }
                if (!Shooter(f.Kind) && Stats(f.Kind).Damage > 0 && f.Kind.IsSoldier() && g < melee) { melee = g; mf = f; }
                if (g <= s.Range) reach = true;
            }
            if (reach) inReach++;
        }
        bool contact = near < MathF.Max(11, s.Range + 1);

        if (Use(q) is { } use && t - q.SwapAt > 45 && _bait == 0)
        {
            bool swap = use.When switch { SwapWhen.FacingRanged => contact && Shooter(nf.Kind), SwapWhen.Outnumbered => contact && Strength(_v.Foes, q.Mid) > Strength(_v.Mine, q.Mid) * 1.3f, SwapWhen.Hurt => share < .5f, SwapWhen.FacingHound => contact && nf.Flag == Flag.Hound && nf.HornReady, SwapWhen.FacingRam => contact && nf.Flag == Flag.Ram && nf.HornReady, SwapWhen.HornUp => nf.Flag != Flag.None && (nf.HornUp || nf.Charging), SwapWhen.FacingGuessers => contact && nf.Guesses, _ => false };
            int want = swap ? use.Then : use.First;
            if (want != q.Pkg) return new(5, SetPackage(q, want), n => { q.SwapAt = n; q.Attacking = false; });
        }

        if ((contact || q.Walks) && Feinting(q, nf, out var feint)) return feint;
        if (_p.Dodge && t >= q.Throwing && (Shell(q) ?? HookDodge(q)) is { } dodge) return dodge;
        if ((Ability(q, near) ?? Unjam(q)) is { } use2) return use2;
        if (Luring(q, contact, nf, out var lure)) return lure;
        if (t < q.NextAt) return null;
        if (OwnWay(q, contact, nf, out var own)) return own;

        if (q.Key >= 9900) // someone we must not lose: keep it out of reach and otherwise leave it be
            return near < 6 && s.Speed > 0 ? Go(q, 4, Away(q, 5), n => q.NextAt = n + Around(.6f)) : null;

        if (CutOff(q) is { } cut) return cut;
        if (Homeward(q, contact, nf, out var back)) return back;
        if (Minds(q, out var mind)) return mind;
        if (Detour(q) is { } round) return round;
        if (Steer(q) is { } steer) return steer;
        if (!contact) return Travel(q);

        if (q.Pkg >= 0)
        {
            if (q.Attacking && !Idle(q)) return null;
            return Strike(q, 3, nf, false, n => q.NextAt = n + Ticks(.8f));
        }

        if (_p.Fallback && share < .4f && near < 7 && t - q.FellAt > 240 && _squads.Values.Any(o => o != q && o.Kind.IsSoldier() && o.Us.Count > 0 && o.Share / o.Us.Count > .6f))
            return Go(q, 3.5f, Away(q, 7), n => { q.FellAt = n; q.NextAt = n + Around(2f); q.MoveNext = false; });

        if (s.Damage <= 0) // bait: show itself, then run when hurt
            return near < 5 ? Go(q, 2, Away(q, 4), n => q.NextAt = n + Around(.8f)) : Strike(q, 1.5f, nf, false, n => q.NextAt = n + Around(1.2f));

        if (Shooter(q.Kind))
        {
            var way = _p.Step; float room = _p.Room;
            if (_p.ReadsFlags && nf.HornReady && nf.Flag == Flag.Hound) { way = StepWay.Forward; room = 0; } else if (_p.ReadsFlags && nf.HornReady && nf.Flag == Flag.Ram) { way = StepWay.Back; room = MathF.Max(room, 6); }
            bool pressed = room > 0 && melee < room, recoil = s.PlantedReload < 1;
            if (q.MoveNext)
            {
                int again = Math.Max(t + 3, q.ShotAt + Around(s.Cooldown + .05f)); float far = _p.Stride > 0 ? 3 : 1.5f; // Whoever cuts the walk short himself points farther ahead, so that nobody has arrived by then.
                if (pressed) return Go(q, 3.6f, Away(q, 5), n => { q.MoveNext = false; q.NextAt = Math.Max(n + 3, again); });
                if (recoil && way != StepWay.None)
                    return Go(q, 2.4f, way == StepWay.Back ? Away(q, far) : q.Mid + Dir(Now(nf) - q.Mid) * far, n => { q.MoveNext = false; q.NextAt = _p.Stride > 0 ? n + Around(_p.Stride) : Math.Max(n + 3, again); });
                q.MoveNext = false; q.NextAt = again; return null;
            }
            // Too close for a lobber to fire at all: walk first.
            if (s.MinRange > 0 && near < s.MinRange) return Go(q, 3.6f, Away(q, 5), n => q.NextAt = n + Around(.5f));
            // Units turn before they aim, so a shot after backing off needs the turn as well as the aim.
            float turn = q.Attacking ? .03f : 120 / _w.T.TurnRate, wait = turn + s.Windup + _p.Linger + (inReach * 2.5f >= q.Us.Count ? 0 : Math.Clamp((near - s.Range + 1f) / s.Speed, .05f, .7f));
            return Strike(q, 3, nf, _p.Focus != FocusOn.Nearest, n => { q.AttackAt = n; int fired = n + Around(wait); if (_p.Stride > 0 && way != StepWay.None) fired = Math.Max(fired, q.ShotAt + Around(s.Cooldown + .1f)); q.ShotAt = fired; q.MoveNext = true; q.NextAt = fired; });
        }

        // Melee: run past and close in from behind once, then fight, changing target now and then.
        if (_p.Swing && near is > .5f and < 4.5f && t - q.SwungAt > 150 && q.Us.Count > 2)
            return Go(q, 3.2f, Now(nf) + Dir(Now(nf) - q.Mid) * 1.8f, n => { q.SwungAt = n; q.NextAt = n + Around((near + 1.6f) / s.Speed); });
        if (q.Attacking && _p.Focus == FocusOn.Nearest && !Idle(q)) { q.NextAt = t + 10; return null; }
        return Strike(q, 2.2f, nf, _p.Focus != FocusOn.Nearest, n => q.NextAt = n + Around(.9f));
    }

    /// <summary>Goes through a list without copying what is on it.</summary>
    static ReadOnlySpan<Sight> Each(List<Sight> l) => System.Runtime.InteropServices.CollectionsMarshal.AsSpan(l);
    static bool Idle(Squad q) { int n = 0; foreach (ref readonly var u in Each(q.Us)) if (u.Idle) n++; return n * 2 >= q.Us.Count; }
    float Strength(List<Sight> side, Vector2 at) { float s = 0; foreach (ref readonly var u in Each(side)) if (u.Kind.IsSoldier() && Vector2.Distance(u.Pos, at) < 11) s += Stats(u.Kind).Cost * u.Share; return s; }

    Want Go(Squad q, float pri, Vector2 to, Action<int> done) => new(pri, new(0, OrderKind.Move, Ids(q), _w.Map.Clamp(Slip(to), .5f)), n => { q.Attacking = false; done(n); });

    Want? Strike(Squad q, float pri, in Sight nearest, bool pick, Action<int> done)
    {
        var s = Stats(q.Kind); int id = 0; float bs = float.MaxValue; var ids = Ids(q);
        if (pick) foreach (ref readonly var f in Each(_v.Foes))
        {
            float d = Vector2.Distance(Now(f), q.Mid); if (d > s.Range + (Shooter(q.Kind) ? 2.5f : 5) || f.Kind.IsBuilding()) continue;
            if (Stats(f.Kind).Damage <= 0) d += 20;
            float v = _p.Focus == FocusOn.Weakest ? f.Hp + d * 2 : d - Stats(f.Kind).Threat * 6; if (f.Id == q.Target) v -= 8; if (_p.Focus == FocusOn.Captain && f.Captain) v -= 1000; if (v < bs) { bs = v; id = f.Id; }
        }
        void After(int n) { q.Attacking = true; done(n); }
        if (Mark(q) is { } mark && Vector2.Distance(Now(mark), q.Mid) < 14) id = mark.Id;
        if (id != 0) return new(pri, new(0, OrderKind.AttackUnit, ids, default, id), n => { q.Target = id; After(n); });
        return new(pri, new(0, OrderKind.Attack, ids, _w.Map.Clamp(Slip(Now(nearest)), .5f)), After);
    }

    Want? Shell(Squad q)
    {
        foreach (var s in _v.Shells)
        {
            float left = (s.Lands - _w.Tick) * World.Dt; if (left < .15f) continue;
            bool ours = false; foreach (var u in q.Us) if (Vector2.Distance(Now(u), s.At) < 1.9f) { ours = true; break; }
            if (!ours) continue; int id = s.Fired * 4096 + (int)(s.At.X * 8) * 64 + (int)(s.At.Y * 8);
            // Each shell is either noticed in time or not; looking twice does not help.
            if (q.DodgeOf != id) { q.DodgeOf = id; q.WillDodge = _r.NextSingle() < _k.Notice; }
            if (!q.WillDodge) continue;
            var fly = Dir(s.At - s.Src); var side = new Vector2(-fly.Y, fly.X); if (Vector2.Dot(side, q.Mid - s.At) < 0) side = -side;
            var to = q.Mid + side * 3; if (_w.Map.Blocked(to, .5f)) to = q.Mid - side * 3;
            return Go(q, 4, to, n => { q.WillDodge = false; q.MoveNext = false; q.NextAt = n + Around(MathF.Min(left, .8f)); });
        }
        return null;
    }

    Want? Travel(Squad q)
    {
        int t = _w.Tick; bool idle = !q.Ordered || !q.Attacking || Idle(q); if (!idle) return null;
        var army = q.Mid; if (_p.Together) { Vector2 m = default; int n = 0; foreach (var o in _squads.Values) if (o.Key < 8000) { m += o.Mid * o.Us.Count; n += o.Us.Count; } if (n > 0) army = m / n; }
        // Anything on the minimap first, then the places it is known to start from. Whoever keeps to its own road counts what lies off to the side as three times as far.
        float Far(Vector2 p) => _p.OwnRoad ? MathF.Abs(p.X - army.X) + 3 * MathF.Abs(p.Y - army.Y) : Vector2.Distance(p, army);
        Vector2? goal = null; float bd = float.MaxValue;
        foreach (ref readonly var f in Each(_v.Foes)) { float d = Far(f.Pos) + (f.Kind.IsBuilding() ? 40 : 0); if (d < bd) { bd = d; goal = Now(f); } }
        if (_p.Wait)
        {
            if (goal != null && bd < 16) { }
            else if (Vector2.Distance(q.Mid, q.Home) > 3) goal = q.Home;
            // Waiting forever wins nothing: once it has been quiet a while, go and look.
            else if (t < 60 * World.Rate || _s.SurviveFor > 0) return null;
        }
        if (Errand(q) is { } errand) { goal = errand; if (Vector2.Distance(errand, q.Mid) < 4) return null; }
        if (goal == null || _p.OwnRoad)
        {
            _places.RemoveAll(p => _v.Mine.Any(m => Vector2.Distance(m.Pos, p) < 4));
            foreach (var p in _places) { float d = Far(p); if (d < bd) { bd = d; goal = p; } }
            goal ??= new Vector2(3 + _r.NextSingle() * (_s.Width - 6), 3 + _r.NextSingle() * (_s.Height - 6));
        }
        if (_p.Lead > 0 && Shooter(q.Kind) && t < _p.Lead * World.Rate) return null;
        var at = Slip(goal.Value); bool raw = Stats(q.Kind).Damage <= 0;
        return new(1 + (q.Ordered ? 0 : 1), new(0, OrderKind.Attack, Ids(q), _w.Map.Clamp(at, .5f)), n => { q.Attacking = true; q.MoveNext = false; q.NextAt = n + Ticks(raw ? 1.5f : .8f); });
    }

    static Vector2 Dir(Vector2 v) { float l = v.Length(); return l < 1e-5f ? default : v / l; }

    /// <summary>A way out for the whole squad, judged by eye: away from the crowd, not into a wall or a corner.</summary>
    Vector2 Away(Squad q, float far)
    {
        Vector2 best = q.Mid; float bs = float.MinValue; var going = Dir(q.Us[0].Vel);
        for (int i = 0; i < 16; i++)
        {
            float a = i * MathF.Tau / 16; var dir = new Vector2(MathF.Cos(a), MathF.Sin(a)); var p = q.Mid + dir * 2;
            if (_w.Map.Blocked(p, .8f) || !_w.Map.Clear(q.Mid, p, .4f)) continue;
            float near = float.MaxValue, sum = 0; int n = 0;
            foreach (ref readonly var f in Each(_v.Foes)) { if (Stats(f.Kind).Damage <= 0) continue; float d = Vector2.Distance(p, Now(f)); if (d > 14) continue; near = MathF.Min(near, d); sum += d; n++; }
            if (n == 0) break;
            float s = near + sum / n * .5f + Vector2.Dot(dir, going) * .5f; if (_w.Map.Blocked(q.Mid + dir * 5, .8f)) s -= 1.4f;
            if (s > bs) { bs = s; best = q.Mid + dir * far; }
        }
        return best;
    }
}

using System.Collections.Concurrent; using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>
/// A fight that was played, with its orders, ready to be given again while the fight goes another way. The log says which units an order went to,
/// but that is only who happened to be alive. What the player meant is kept instead: an order to all that was left of a squad is an order to the squad.
/// Everything is copied when the book is made, so it can be read on other threads while the player goes on, edits packages and all.
/// </summary>
public sealed class OrderBook
{
    /// <param name="Groups">The squads, and the kinds in them, that the order went to as a whole.</param>
    /// <param name="Place">Where it was aimed. For a click on an enemy, where that enemy stood.</param>
    internal sealed record Line(int Tick, Command Cmd, (int Squad, UnitKind Kind)[] Groups, Vector2 Place)
    {
        /// <summary>Not an order to troops: it says something that no order to troops says, and the base goes on being run as it was.</summary>
        public bool ForBase { get; } = Cmd with { Kind = 0, Units = Nobody, Point = default, Target = 0, Queue = false, SetsPackage = false, Package = null, Loop = false } != new Command(Cmd.Team, 0, Nobody); static readonly int[] Nobody = [];
        /// <summary>Something a player does to a squad by hand, apart from sending it at the enemy: moves, stops, clicks on one enemy, package keys, abilities.</summary>
        public bool Hands => !ForBase && (Cmd.SetsPackage || Cmd.Kind != OrderKind.Attack);
    }
    public readonly Scenario Fight; public readonly Tuning Tuning; public readonly IReadOnlyList<(int Tick, Command Cmd)> Log;
    /// <summary>What was on the player's package keys.</summary>
    public readonly IReadOnlyList<Package> Keys; internal readonly List<Line> Lines = new(); internal readonly Names Then = new();
    /// <summary>Who has been in each numbered squad, dead or alive, for every time the squads changed: a number means whoever it was given to at that moment. <see cref="Loose"/> stands for soldiers without a number.</summary>
    public IReadOnlyList<SquadsAt> Squads => _squads; public const int Loose = -1; readonly List<SquadsAt> _squads; readonly bool _own; bool _read;
    /// <summary>Every number that was in use at some time.</summary>
    public IEnumerable<int> Numbers => _squads.SelectMany(s => s.Squads.Keys).Distinct().Order();
    internal IReadOnlyDictionary<int, IReadOnlySet<int>> At(int tick) => _squads[ControlGroups.At(_squads, tick)].Squads; static bool Numbered(IReadOnlyDictionary<int, IReadOnlySet<int>> squads, int id) { foreach (var s in squads.Values) if (s.Contains(id)) return true; return false; }
    /// <summary>When the fight ended and who won, once it has been read.</summary>
    public int End { get; private set; } public int Winner { get; private set; } = -1; readonly int _end;

    /// <param name="end">The tick the fight ended on, if it is known. Orders after that are left out.</param>
    /// <param name="squads">The player's numbered squads and how they changed, or null for the ones the fight starts with.</param>
    public OrderBook(Scenario s, Tuning t, IReadOnlyList<(int Tick, Command Cmd)> log, IEnumerable<Package?> keys, int end = -1, IReadOnlyList<SquadsAt>? squads = null)
    {
        var copies = new Dictionary<Package, Package>(ReferenceEqualityComparer.Instance as IEqualityComparer<Package>); Package Own(Package p) => copies.TryGetValue(p, out var c) ? c : copies[p] = p.Clone();
        Fight = s; Tuning = t.Clone(); _end = end; Keys = keys.OfType<Package>().Select(Own).ToArray(); _own = squads is not { Count: > 0 }; _squads = squads?.ToList() ?? new();
        Log = log.Where(l => end < 0 || l.Tick < end).Select(l => (l.Tick, l.Cmd.Package == null ? l.Cmd : l.Cmd with { Package = Own(l.Cmd.Package) })).ToArray();
    }

    /// <summary>Plays the fight through once to see whom every order reached. False if it does not come out the way it was played, and then nothing learned from it can be trusted.</summary>
    public bool Read(CancellationToken stop = default)
    {
        if (_read) return _end < 0 || End == _end; var w = Fight.Build(Tuning); int i = 0, there = 0; Lines.Clear(); if (_own) { _squads.Clear(); Meet(); }
        while (w.Winner < 0)
        {
            for (; i < Log.Count && Log[i].Tick <= w.Tick; i++) { var c = Log[i].Cmd; Lines.Add(new(Log[i].Tick, c, Whole(w, c), c.Target != 0 && w.GetAny(c.Target) is { } foe ? foe.Pos : c.Point)); w.Issue(c); }
            w.Step(); if ((w.Tick & 63) == 0) stop.ThrowIfCancellationRequested(); if (_own && w.StartGroups.Values.Sum(g => g.Count) != there) Meet();
        }
        Then.Read(w); End = w.Tick; Winner = w.Winner; _read = true; return _end < 0 || End == _end;
        // Some squads arrive later on.
        void Meet() { there = w.StartGroups.Values.Sum(g => g.Count); _squads.Add(SquadsAt.Of(w.StartGroups, w.Tick)); }
    }

    (int, UnitKind)[] Whole(World w, Command c)
    {
        if (c.Team != 0 || c.Units.Length == 0) return []; var got = c.Units.ToHashSet(); var squads = At(w.Tick);
        IEnumerable<int> SquadsOf(int id, UnitKind k) => Numbered(squads, id) ? squads.Where(g => g.Value.Contains(id)).Select(g => g.Key) : k.IsSoldier() ? [Loose] : [];
        return w.Units.Where(u => u.Team == 0 && u.Alive).SelectMany(u => SquadsOf(u.Id, u.Kind).Select(g => (Squad: g, u.Kind, u.Id))).GroupBy(x => (x.Squad, x.Kind)).Where(g => g.All(x => got.Contains(x.Id))).Select(g => g.Key).ToArray();
    }

    /// <summary>When the player last did something by hand to anybody who was ever in this squad (null for the whole army) other than sending them at the enemy. Minus one for never.</summary>
    internal int LastHands(int? squad)
    {
        bool Was(int id) => _squads.Exists(s => squad == Loose ? !Numbered(s.Squads, id) : s.Squads.TryGetValue(squad!.Value, out var ids) && ids.Contains(id));
        int last = -1; foreach (var l in Lines) if (l.Hands && l.Cmd.Team == 0 && (squad == null || l.Groups.Any(g => g.Squad == squad) || l.Cmd.Units.Any(Was))) last = l.Tick; return last;
    }

    /// <summary>The squad's living members in this telling of the fight, by who had that number at this moment of it. Null stands for the whole army.</summary>
    internal List<Unit> Living(World w, int? squad, Names now, UnitKind? kind = null)
    {
        var r = new List<Unit>(); var squads = At(w.Tick); if (squad is { } g && g != Loose && !squads.ContainsKey(g)) return r; foreach (var u in w.Units)
        {
            if (u.Team != 0 || !u.Alive || (kind != null && u.Kind != kind)) continue;
            if (squad == null ? u.Kind.IsSoldier() : Then.Of(now, u.Id) is var id && (squad == Loose ? u.Kind.IsSoldier() && !Numbered(squads, id) : squads[squad.Value].Contains(id))) r.Add(u);
        }
        return r;
    }

    readonly ConcurrentDictionary<Package, string> _says = new(ReferenceEqualityComparer.Instance as IEqualityComparer<Package>);
    /// <summary>Two packages are the same if they say the same, whichever object holds them.</summary>
    internal bool Same(Package? a, Package? b) => ReferenceEquals(a, b) || (a != null && b != null && Says(a) == Says(b)); internal string Says(Package p) => _says.GetOrAdd(p, static p => p.ToJson());

    /// <summary>
    /// Units are numbered as they appear, and when units are trained that order can differ from one telling of a fight to the next.
    /// The third rifle a side fielded is still its third rifle, so that is how they are recognised.
    /// </summary>
    internal sealed class Names
    {
        readonly List<(int Team, UnitKind Kind, int Nth)> _name = [default]; readonly Dictionary<(int, UnitKind, int), int> _id = new(); readonly Dictionary<(int, UnitKind), int> _n = new();
        public void Read(World w) { while (w.GetAny(_name.Count) is { } u) { int n = _n[(u.Team, u.Kind)] = _n.GetValueOrDefault((u.Team, u.Kind)) + 1; _id[(u.Team, u.Kind, n)] = _name.Count; _name.Add((u.Team, u.Kind, n)); } }
        /// <summary>The number here of a unit known by another number there. Zero if it has not appeared yet.</summary>
        public int Of(Names there, int id) => id > 0 && id < there._name.Count ? _id.GetValueOrDefault(there._name[id]) : 0;
    }
}

/// <summary>
/// Gives a player's orders again, each at its old moment, in a fight that may be going another way. Until something new happens they are given
/// exactly as they were. From then on what stays the same is what the player meant:
/// <list type="bullet">
/// <item>An order to a whole squad goes to everyone in it who is alive this time, also to those who had fallen by then the first time.</item>
/// <item>A click on an enemy that is dead or out of sight this time becomes an attack on the place that was clicked. Nobody clicks on the dead.</item>
/// <item>Units the player gives a new order by hand get none of the old ones any more.</item>
/// <item>The squads keep the numbers they have. Whoever gathered the last survivors under 1 does not want squad 1 to shrink to them now that more are alive.</item>
/// <item>The old orders run out where the fight was lost. From there, squads with nothing to do go where the fight is, as any player would have them do.</item>
/// </list>
/// </summary>
/// <param name="from">The tick to start at.</param>
/// <param name="handsOff">
/// Units given a new package are left to it: of their old orders only the attacks remain, which say where to go next.
/// Without this, the old moves, stops and package keys come as they did.
/// </param>
/// <param name="leave">Lines of the book that are not given this time, by their place in it. From the first of them on it is another fight.</param>
public sealed class Echo(OrderBook book, int from, bool handsOff = false, IReadOnlySet<int>? leave = null)
{
    int _at = book.Lines.FindIndex(l => l.Tick >= from) is var i and >= 0 ? i : book.Lines.Count; readonly OrderBook.Names _now = new(); readonly HashSet<int> _taken = new(), _left = new(); readonly Dictionary<int, int> _quiet = new();
    /// <summary>The player has done something that was not in the book, so the fight is no longer the old one.</summary>
    public bool Changed { get; private set; }
    /// <summary>Whether some of the old orders are still to come.</summary>
    public bool More => _at < book.Lines.Count;
    /// <summary>The player numbered a squad anew, so the old numbers do not come any more. The fight itself is still the old one.</summary>
    public void Numbered() => _numbered = true; bool _numbered;

    /// <summary>Call once for the moment to start from, and again after every step. Whatever the player does next then comes after the old orders and wins.</summary>
    public void Give(World w)
    {
        _now.Read(w); while (_at < book.Lines.Count && book.Lines[_at].Tick <= w.Tick) { if (leave?.Contains(_at) == true) { Changed = true; _at++; continue; } var l = book.Lines[_at++]; if (l.Cmd.Group > 0 && (Changed || _numbered)) continue; if (Changed) Again(w, l); else w.Issue(l.Cmd); }
        if (w.Tick >= book.End && w.Tick % 15 == 0) SendOn(w);
    }

    /// <summary>The player gave an order that was not in the book.</summary>
    public void Took(Command c)
    {
        if (c.Team != 0) return; Changed = true; if (!c.SetsPackage) _taken.UnionWith(c.Units); else if (handsOff) _left.UnionWith(c.Units);
    }

    void Again(World w, OrderBook.Line l)
    {
        var c = l.Cmd; var ids = new HashSet<int>(); foreach (int id in c.Units) if (_now.Of(book.Then, id) is var here and > 0) ids.Add(here);
        if (l.ForBase || c.Team != 0) { w.Issue(c with { Units = ids.ToArray() }); return; }
        foreach (var (squad, kind) in l.Groups) foreach (var u in book.Living(w, squad, _now, kind)) ids.Add(u.Id);
        ids.ExceptWith(_taken); var there = c with { Kind = OrderKind.Attack, Target = 0, Point = l.Place }; bool attack = !c.SetsPackage && c.Kind is OrderKind.Attack or OrderKind.AttackUnit;
        if (_left.Count > 0) { var left = ids.Where(_left.Contains).ToArray(); ids.ExceptWith(left); if (left.Length > 0 && attack) w.Issue(there with { Units = left }); }
        if (ids.Count == 0) return; if (c.Target != 0) c = c with { Target = _now.Of(book.Then, c.Target) };
        w.Issue((c.Kind == OrderKind.AttackUnit && !(w.Get(c.Target) is { } foe && w.SeenBy(0).Contains(foe)) ? there : c) with { Units = ids.ToArray() });
    }

    void SendOn(World w)
    {
        var s = book.Fight; if (s.SurviveFor > 0) return; // whoever is keeping a place safe stays there
        foreach (var g in w.Units.Where(u => u.Team == 0 && u.Alive && u.Kind.IsSoldier() && !_taken.Contains(u.Id) && !w.IsMarching(u.Id)).GroupBy(u => u.Tag))
        {
            if (s.HasPost(g.First().Start)) continue; bool busy = g.Any(u => u.Order.Kind != OrderKind.Idle || u.Phase != Phase.Ready || u.Reload > 0 || u.AttackersNow > 0 || u.Mending || u.Vel.LengthSquared() > .05f);
            if (busy) { _quiet[g.Key] = 0; continue; } if ((_quiet[g.Key] = _quiet.GetValueOrDefault(g.Key) + 1) <= 2) continue;
            var mid = g.Aggregate(Vector2.Zero, (a, u) => a + u.Pos) / g.Count(); if (Where(w, s, mid) is { } to) { w.Issue(new(0, OrderKind.Attack, g.Select(u => u.Id).ToArray(), to)); _quiet[g.Key] = 0; }
        }
    }
    /// <summary>Where the fight is: in the ring, beside whoever is being walked home, or else at what has to be stopped or the nearest enemy.</summary>
    static Vector2? Where(World w, Scenario s, Vector2 mid)
    {
        if (s.Holds) return s.SpotAt(w.Time) is var ring && Vector2.Distance(ring, mid) > s.SpotSize * .7f ? ring : null;
        if (s.BringHome > 0 && w.Units.Find(u => u.Team == 0 && w.IsMarching(u.Id)) is { } walker) return Vector2.Distance(walker.Pos, mid) > 4 ? walker.Pos : null;
        return w.Units.Where(u => u.Team == 1 && u.Alive).OrderBy(u => w.IsTarget(u.Id) || w.IsMarching(u.Id) ? 0 : 1).ThenBy(u => Vector2.DistanceSquared(u.Pos, mid)).FirstOrDefault()?.Pos;
    }
}

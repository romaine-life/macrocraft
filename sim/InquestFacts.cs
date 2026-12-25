using System.Numerics;
namespace Macrocraft.Sim;

public sealed partial class Inquest
{
    /// <summary>Everything that happened between one squad and one band, while the squad carried one package and followed one of its parts.</summary>
    readonly record struct Key(int Tag, int Band, Package? Pack, int Part)
    {
        /// <summary>The unit was not following any rule.</summary>
        public const int NoRule = 3;
    }
    sealed class Tally
    {
        public int Ticks, Alone, Jammed, Shots, Gaps, Planted, Hits, Blocked, Lost, Killed, Hooked, HookedDead; public float Taken, Dealt, Shell, Chased, Still, Walked, Blast, Close;
        /// <summary>Hits by the kind they landed on, and the same for only those made while another kind of the same band was still standing. Then there was a choice.</summary>
        public readonly int[] HitKind = new int[Enum.GetValues<UnitKind>().Length], Chosen = new int[Enum.GetValues<UnitKind>().Length]; public int Choices; public readonly Dictionary<(Part Part, int Rule), int> Ran = new();
        public void Add(Tally a)
        {
            Ticks += a.Ticks; Alone += a.Alone; Jammed += a.Jammed; Shots += a.Shots; Gaps += a.Gaps; Planted += a.Planted; Hits += a.Hits; Blocked += a.Blocked; Lost += a.Lost; Killed += a.Killed; Hooked += a.Hooked; HookedDead += a.HookedDead;
            Taken += a.Taken; Dealt += a.Dealt; Shell += a.Shell; Chased += a.Chased; Still += a.Still; Walked += a.Walked; Blast += a.Blast; Close += a.Close;
            for (int i = 0; i < HitKind.Length; i++) { HitKind[i] += a.HitKind[i]; Chosen[i] += a.Chosen[i]; } Choices += a.Choices; foreach (var (k, n) in a.Ran) Ran[k] = Ran.GetValueOrDefault(k) + n;
        }
    }

    /// <summary>Watches one run of the fight and counts what the suspects need to know.</summary>
    sealed class Facts
    {
        sealed class Track { public Unit U = null!; public int Band = -1, Born, StillSince, LastFire = -999, LastHit = -999, HitBy, HookedAt = -999, HoldTill = -1; public bool Shot; public float Walked; public Vector2 Was; public Package? Real, Set; public Vector2[]? Way; public Vector2 From; public Key By; public bool Ahead, Raider; }

        public readonly Dictionary<Key, Tally> By = new(); public readonly SortedSet<int> Tags = new();
        /// <summary>The first and last blow between a squad and a band.</summary>
        public readonly Dictionary<(int Tag, int Band), (int From, int To)> Clash = new();
        public string Called(int tag) => Story.Called(_q._rec, tag);
        public readonly Dictionary<int, int> FirstShot = new(), Size = new(); readonly Dictionary<(int Tag, int Band), int> _stood = new();
        /// <summary>A squad is under fire for this long after a hit. Lobbers need nearly that long for the next one.</summary>
        const int UnderFire = 4 * World.Rate;
        /// <summary>The longest that most of a squad stood there under fire, in ticks.</summary>
        public int Stood(int tag, int band) => _stood.Where(x => x.Key.Tag == tag && (band < 0 || x.Key.Band == band)).Select(x => x.Value).DefaultIfEmpty(0).Max();
        public float Ours;
        /// <summary>For fights with a goal: how far the player's best walker got, as a share of its way, how many of the enemy's walkers were killed, when the first enemy got away, when the player's walker was first hit, and when the ring was last held.</summary>
        public float Walked; public int Caught, FirstAway = -1, WardHit = -1, LastHeld = -1;
        /// <summary>For the same fights: how often each squad hit whoever the fight is about, how often it hit anybody, and how far off it was whenever the walker it should guard was hit.</summary>
        public readonly Dictionary<int, int> OnGoal = new(), Hits = new(); public readonly Dictionary<int, (float Sum, int Count)> Off = new();
        /// <summary>How many moments each squad's units spent in the ring they had to hold, and how many altogether.</summary>
        public readonly Dictionary<int, (int In, int All)> Ring = new();
        /// <summary>How much farther from its gate each squad stood than at the start, when the first of them went through. Empty as long as nobody has.</summary>
        public readonly Dictionary<int, float> Gone = new();
        /// <summary>For a gate that is too long to look after from one spot: where and when the one came through who decided it, how far from there each squad was that had to look after the gate, and each that did not.</summary>
        public Vector2? Broken; public int BrokenAt; public readonly Dictionary<int, float?> Way = new(), Far = new();
        /// <summary>When a squad last hit somebody or was hit. Minus one if it never was.</summary>
        public int LastBlow(int tag) => Clash.Where(x => x.Key.Tag == tag).Select(x => x.Value.To).DefaultIfEmpty(-1).Max();
        /// <summary>How many had got through a gate by some moment.</summary>
        public int Past(int tick) => _w.Through.Count(x => x.Tick <= tick);
        /// <summary>What the enemy's shells and kegs did, for each band, and in the last place for any that belong to none.</summary>
        public sealed class Flown { public int Fired, Hit, Ahead, Most, Blast; } readonly Flown[] _flown;
        public Flown Of(IEnumerable<int> bands) { var s = new Flown(); foreach (var x in bands.Select(k => _flown[k])) { s.Fired += x.Fired; s.Hit += x.Hit; s.Ahead += x.Ahead; s.Most = Math.Max(s.Most, x.Most); s.Blast = Math.Max(s.Blast, x.Blast); } return s; }

        readonly Inquest _q; readonly World _w; readonly Func<int, int> _squadOf; readonly List<Track> _all = [null!]; readonly Dictionary<int, int> _facing = new(), _run = new();
        public Facts(Inquest q, World w, Func<int, int> squadOf) { _q = q; _w = w; _squadOf = squadOf; _flown = Enumerable.Range(0, q._bands.Count + 1).Select(_ => new Flown()).ToArray(); Meet(); Face(); }

        void Meet()
        {
            while (_w.GetAny(_all.Count) is { } n)
            {
                int squad = _squadOf(n.Id); var t = new Track { U = n, Born = _w.Tick, StillSince = _w.Tick, Was = n.Pos, Real = n.Package, Set = n.Package, Band = n.Team == 1 && squad >= 0 ? _q._bandOfSquad[squad] : -1, Way = squad >= 0 ? _q._s.Squads[squad].March : null, From = n.Pos, Raider = squad >= 0 && _q._raider[squad] }; _all.Add(t);
                if (n.Team != 0 || !n.Kind.IsSoldier()) continue; Tags.Add(n.Tag); Size[n.Tag] = Size.GetValueOrDefault(n.Tag) + 1; if (n.Fights) Ours += n.S.Cost;
            }
        }
        float _raidersDown;
        /// <summary>How much of those who were after a gate has been beaten, in what they cost. Whoever got through has not been.</summary>
        public float Raided(World w) { float hurt = _raidersDown; foreach (var u in w.Units) if (_all[u.Id].Raider) hurt += u.S.Cost * (1 - Math.Clamp(u.HpShare, 0, 1)); return hurt; }
        /// <summary>The package the player gave a unit, whatever it carries in this run.</summary>
        public Package? Carries(Unit u) { var t = _all[u.Id]; if (_w.Tick < t.HoldTill) return t.Real; if (!ReferenceEquals(u.Package, t.Set)) t.Real = t.Set = u.Package; return t.Real; }
        public void Put(Unit u, Package? p, int hold = 0) { var t = _all[u.Id]; t.Set = p; if (hold > 0) t.HoldTill = _w.Tick + hold; }
        public bool Held(Unit u) => _w.Tick < _all[u.Id].HoldTill;
        public bool HitLately(Unit u) => _w.Tick - _all[u.Id].LastHit < World.Rate;
        public int HitBy(Unit u) => _all[u.Id].HitBy;
        /// <summary>Has not moved or fired for a while, though it could have.</summary>
        public bool Stood(Unit u, float seconds = 1) { var m = _all[u.Id]; int now = _w.Tick; return now - m.StillSince >= World.Rate * seconds && now - Math.Max(m.LastFire, m.Born) >= World.Rate * (.5f + seconds + u.S.Cooldown) && u.Phase == Phase.Ready; }
        /// <summary>Which band a squad is up against: the newest one close by, or else the last one that was. Minus one before it has met any.</summary>
        public int Facing(int tag) => _facing.GetValueOrDefault(tag, -1);
        public UnitKind Favourite => _q._log.Where(x => x.Cmd.Train is { } k && k.IsSoldier()).GroupBy(x => x.Cmd.Train!.Value).MaxBy(g => g.Count())?.Key ?? UnitKind.Rifle;

        public int BandAt(int id) => id > 0 && id < _all.Count ? _all[id].Band : -1;
        public int TagAt(int id) => id > 0 && id < _all.Count && _all[id].U.Team == 0 ? _all[id].U.Tag : -1;
        public UnitKind KindAt(int id) => _all[id].U.Kind;
        Tally At(Key k) => By.TryGetValue(k, out var t) ? t : By[k] = new();
        Key Of(Track m, int band) => new(m.U.Tag, band, m.Real, m.U.RuleIndex >= 0 ? (int)m.U.RulePart : Key.NoRule);
        /// <summary>Everything that fits: a squad (or minus one), a band (or minus one), a package unless any will do.</summary>
        public Tally Sum(int tag, int band, Package? p = null, bool any = true, int part = -1)
        {
            var s = new Tally(); foreach (var (k, a) in By) if ((tag < 0 || k.Tag == tag) && (band < 0 || k.Band == band) && (any || ReferenceEquals(k.Pack, p)) && (part < 0 || k.Part == part)) s.Add(a); return s;
        }

        void Face()
        {
            var near = new Dictionary<(int, int), float>();
            foreach (var u in _w.Units) if (u.Team == 0 && u.Kind.IsSoldier()) foreach (var e in _w.Units) if (e.Team == 1 && _all[e.Id].Band is >= 0 and var k) { float d = Vector2.DistanceSquared(u.Pos, e.Pos); if (d < 225 && (!near.TryGetValue((u.Tag, k), out float x) || d < x)) near[(u.Tag, k)] = d; }
            foreach (int tag in Tags)
            {
                int now = Facing(tag), best = -1; float bd = 0;
                foreach (var ((g, k), d2) in near) { if (g != tag) continue; float d = MathF.Sqrt(d2) - (k == now ? 2 : 0), newer = best < 0 ? 9 : _q._bands[k].At - _q._bands[best].At; if (newer > 4 || (newer >= -4 && d < bd)) { best = k; bd = d; } }
                if (best >= 0) _facing[tag] = best;
            }
        }

        /// <summary>Takes in what happened in the step just played.</summary>
        public void See(World w)
        {
            Meet(); int now = w.Tick; if (now % 5 == 0) Face(); if (FirstAway < 0 && w.GotAway[1] > 0) { FirstAway = now; if (w.Through.Count > 0) foreach (int g in Tags) if (_q.FromGate(w.Units.Where(u => u.Team == 0 && u.Tag == g && u.Kind.IsSoldier())) is { } far) Gone[g] = far; } if (w.Held) LastHeld = now;
            if (Broken == null && w.Through.Count > _q._s.LetPast && w.Through[_q._s.LetPast].At is var hole && _q._s.GateNear(hole) is { Long: true })
            {
                Broken = hole; BrokenAt = now; foreach (var g in w.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).GroupBy(u => u.Tag)) (_q._s.HasPost(g.First().Start) ? Way : Far)[g.Key] = g.Average(u => Vector2.Distance(u.Pos, hole));
            }
            foreach (var u in w.Units) if (u.Team == 0) { var m = _all[u.Id]; Carries(u); m.Walked += Vector2.Distance(u.Pos, m.Was); m.Was = u.Pos; if (u.Vel.LengthSquared() > .3f) m.StillSince = now + 1; }
            if (_q._s.BringHome > 0) foreach (var u in w.Units) if (u.Team == 0 && _all[u.Id] is { Way: { } way } m) Walked = MathF.Max(Walked, 1 - Vector2.Distance(u.Pos, way[^1]) / MathF.Max(1, Vector2.Distance(m.From, way[^1])));
            if (_q._s.Holds && now % 3 == 0) { var spot = _q._s.SpotAt(w.Time - World.Dt); foreach (var u in w.Units) if (u.Team == 0 && u.Kind.IsSoldier()) { var (n, all) = Ring.GetValueOrDefault(u.Tag); Ring[u.Tag] = (n + (Vector2.Distance(u.Pos, spot) <= _q._s.SpotSize ? 1 : 0), all + 1); } }
            foreach (var e in w.Events)
            {
                if (e.Unit <= 0 || e.Unit >= _all.Count) continue; var a = _all[e.Unit]; bool ours = a.U.Team == 0;
                switch (e.Kind)
                {
                    case EvKind.Shot: case EvKind.Melee: case EvKind.ShellFired:
                        if (!ours) { if (e.Kind == EvKind.ShellFired) { Fly(a).Fired++; a.Ahead = w.Shells.FindLast(s => s.From == e.Unit) is { Ahead: true }; } break; }
                        if (!a.U.Kind.IsSoldier()) break; var shot = At(Of(a, BandOf(e.Other, a.U.Tag))); if (a.Shot) { shot.Gaps++; if (a.Walked < w.T.RecoilClearDistance) shot.Planted++; } a.Shot = true; a.Walked = 0; a.LastFire = now; shot.Shots++; FirstShot.TryAdd(a.U.Tag, now); break;
                    case EvKind.ShellLanded: case EvKind.Blast:
                    {
                        if (ours) { FirstShot.TryAdd(a.U.Tag, now); break; } int caught = 0; foreach (var h in w.Events) if (h.Kind == EvKind.Hit && h.Other == e.Unit && h.Unit < _all.Count && _all[h.Unit].U.Team == 0) caught++; var fl = Fly(a); if (e.Kind == EvKind.Blast) { fl.Blast = Math.Max(fl.Blast, caught); break; }
                        if (caught > 0) { fl.Hit++; if (a.Ahead) fl.Ahead++; } fl.Most = Math.Max(fl.Most, caught); break;
                    }
                    case EvKind.HookThrown: if (ours) FirstShot.TryAdd(a.U.Tag, now); break;
                    case EvKind.Hooked: if (ours) { a.HookedAt = now; At(Of(a, Facing(a.U.Tag))).Hooked++; } break;
                    case EvKind.Hit: case EvKind.Blocked:
                    {
                        var by = e.Other > 0 && e.Other < _all.Count ? _all[e.Other] : null;
                        if (ours)
                        {
                            a.LastHit = now; a.HitBy = e.Other; if (a.Way != null && WardHit < 0) WardHit = now; if (a.Way != null) foreach (int g in Tags) { float off = float.MaxValue; foreach (var u in w.Units) if (u.Team == 0 && u.Tag == g && u.Kind.IsSoldier()) off = MathF.Min(off, World.Gap(u, a.U)); if (off < float.MaxValue) Off[g] = Off.GetValueOrDefault(g) is var o ? (o.Sum + off, o.Count + 1) : default; }
                            if (!a.U.Kind.IsSoldier()) break; int band = by is { Band: >= 0 } ? by.Band : Facing(a.U.Tag); var x = At(Of(a, band)); x.Taken += e.Value; Blow(a.U.Tag, band, now);
                            if (Stood(a.U)) x.Still += e.Value; else if (a.U.Vel.LengthSquared() > .3f && a.U.Order.Kind == OrderKind.Move && a.U.RuleIndex < 0) x.Walked += e.Value; if (by == null) break; var st = by.U.S;
                            if (st.ShellSpeed > 0) x.Shell += e.Value; else if (by.U.Kind == UnitKind.Keg) x.Blast += e.Value; else { float plain = st.Damage * (1 + st.SurroundBonus * Math.Max(0, w.Sides(a.U) - 1)) * (e.Kind == EvKind.Blocked ? 1 - a.U.S.FrontBlock : 1); if (st.ChaseBonus > 0 && e.Value > plain * (1 + st.ChaseBonus / 2)) x.Chased += e.Value; if (st.Range < 2 && a.U.S.Range >= 2) x.Close += e.Value; }
                        }
                        else if (by is { U.Team: 0 } && by.U.Kind.IsSoldier()) { int g = by.U.Tag; Hits[g] = Hits.GetValueOrDefault(g) + 1; if (a.Way != null || w.IsTarget(e.Unit)) OnGoal[g] = OnGoal.GetValueOrDefault(g) + 1; var k = Of(by, a.Band); var x = At(k); x.Dealt += e.Value; x.Hits++; if (e.Kind == EvKind.Blocked) x.Blocked++; x.HitKind[(int)a.U.Kind]++; if (w.Units.Exists(o => o.Team == 1 && o.Alive && o.Kind != a.U.Kind && o.Kind != UnitKind.Decoy && _all[o.Id].Band == a.Band)) { x.Choices++; x.Chosen[(int)a.U.Kind]++; } a.By = k; a.HitBy = e.Other; Blow(by.U.Tag, a.Band, now); }
                        else a.HitBy = 0;
                        break;
                    }
                    case EvKind.Death:
                        if (!ours) { if (a.Raider) _raidersDown += a.U.S.Cost; if (a.Way != null) Caught++; if (a.HitBy > 0 && a.By.Band >= 0) At(a.By).Killed++; break; } if (!a.U.Kind.IsSoldier()) break;
                        var dead = At(Of(a, a.HitBy > 0 && a.HitBy < _all.Count && _all[a.HitBy].Band >= 0 ? _all[a.HitBy].Band : Facing(a.U.Tag))); dead.Lost++; if (now - a.HookedAt < 4 * World.Rate) dead.HookedDead++; break;
                }
            }
            // Who has an enemy near enough to matter, and which rule each of them is following.
            if (now % 3 == 0) foreach (var u in w.Units)
            {
                if (u.Team != 0 || !u.Kind.IsSoldier()) continue; bool close = HitLately(u); float reach = u.S.Range + 3; if (!close) foreach (var e in w.Units) if (e.Team == 1 && World.Gap(u, e) < reach) { close = true; break; }
                if (!close) continue; var x = At(Of(_all[u.Id], Facing(u.Tag))); x.Ticks += 3; if (u.Order.Kind == OrderKind.Idle) x.Alone += 3; if (u.Jammed) x.Jammed += 3; if (u.RuleIndex >= 0) { var r = (u.RulePart, u.RuleIndex); x.Ran[r] = x.Ran.GetValueOrDefault(r) + 3; }
            }
            foreach (int tag in Tags)
            {
                int idle = 0, all = 0; bool hit = false; foreach (var u in w.Units) if (u.Team == 0 && u.Tag == tag && u.Kind.IsSoldier()) { all++; if (Stood(u)) idle++; hit |= now - _all[u.Id].LastHit < UnderFire; }
                int run = hit && idle * 2 >= all ? _run.GetValueOrDefault(tag) + 1 : 0; _run[tag] = run; var at = (tag, Facing(tag)); if (run > _stood.GetValueOrDefault(at)) _stood[at] = run;
            }
        }
        Flown Fly(Track by) => _flown[by.Band >= 0 ? by.Band : _flown.Length - 1];
        int BandOf(int id, int tag) => id > 0 && id < _all.Count && _all[id].Band >= 0 ? _all[id].Band : Facing(tag);
        void Blow(int tag, int band, int now) { if (band >= 0) Clash[(tag, band)] = Clash.TryGetValue((tag, band), out var c) ? (c.From, now) : (now, now); }
    }
}

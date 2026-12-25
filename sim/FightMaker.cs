using System.Collections; using System.Numerics; using System.Reflection;
namespace Macrocraft.Sim;

/// <summary>What an enemy squad is there to do.</summary>
public enum Errand { Attack, Stay, Escape }

/// <summary>What the player does to a fight of their own: starting one, putting things on its table, and keeping it within bounds. A fight is an ordinary <see cref="Scenario"/>.</summary>
public static class FightMaker
{
    public const string Id = "own-fight"; public const int NameLength = 28;
    public const float MinWidth = 24, MaxWidth = 98, MinHeight = 16, MaxHeight = 66;
    public const int MostSquads = 40, MostUnits = 30, MostWalls = 40, MostGates = 4, MostSpots = 4, MostGiven = 4, MostTogether = 300; /* Units of both sides. More than that and the fight crawls. */ public const float LongestWait = 300, LongestFight = 600;
    static readonly UnitKind[] Learned = [UnitKind.Rifle, UnitKind.Brawler, UnitKind.Lobber, UnitKind.Runner, UnitKind.Shieldbearer, UnitKind.Decoy, UnitKind.Keg, UnitKind.Harpooner, UnitKind.Medic, UnitKind.Jammer];
    /// <summary>Everything a player may put on the table, in the order they learn them.</summary>
    public static readonly UnitKind[] Kinds = [.. Learned, .. Enum.GetValues<UnitKind>().Where(k => k.IsSoldier() && !Learned.Contains(k))]; // A new unit is in the tray by itself.

    static readonly FieldInfo[] Fields = typeof(Scenario).GetFields(BindingFlags.Instance | BindingFlags.Public);
    /// <summary>A copy to change without touching the first. Squads, walls and packages are never changed in place, only replaced, so the two may share them.</summary>
    public static Scenario Copy(Scenario s)
    {
        var c = new Scenario();
        foreach (var f in Fields) { var v = f.GetValue(s); if (v is IList list and not Array) { var own = (IList)Activator.CreateInstance(f.FieldType)!; foreach (var x in list) own.Add(x); v = own; } f.SetValue(c, v); }
        return c;
    }

    /// <summary>What a newcomer finds on the table: a whole small fight, so that everything there is to do can be seen at once.</summary>
    public static Scenario Fresh()
    {
        var s = new Scenario { Id = Id, Title = "My first fight", Width = 44, Height = 28, TimeLimit = 120, CanEdit = true, Walls = [new(20, 5, 3, 6), new(20, 17, 3, 6)], Given = { Packages.Kite(), Packages.HoldTheLine() } };
        s.Squads.Add(new(0, UnitKind.Rifle, 8, 9, 14) { Group = 1, PerRow = 4 });
        s.Squads.Add(new(1, UnitKind.Brawler, 6, 37, 14) { Package = Packages.Usual(UnitKind.Brawler, true), Attack = new(9, 14), PerRow = 3 });
        s.Squads.Add(new(1, UnitKind.Runner, 5, 40, 8) { Package = Packages.Usual(UnitKind.Runner, true), Attack = new(9, 14), PerRow = 5, At = 12 });
        return s;
    }
    /// <summary>A bare table.</summary>
    public static Scenario Empty() => new() { Id = Id, Title = "New fight", Width = 44, Height = 28, TimeLimit = 120, CanEdit = true, Given = { Packages.Kite() } };

    /// <summary>One of the game's own fights to start from. What it said about itself stays behind, because it stops being true with the first change.</summary>
    public static Scenario From(Scenario s) { var c = Copy(s); c.Brief = c.Lesson = c.Hint = ""; c.Answers = []; c.About = null; c.HandsFirst = c.OwnRule = false; return Tidy(c); }

    /// <summary>
    /// A fight keeps its own copies of packages, so it is the same fight wherever it goes. But when the player changes a package of theirs, or its name, the copies that were just like it change along.
    /// One from a friend that only has the same name stays as it came.
    /// </summary>
    /// <param name="was">The package before the change, as <see cref="ShareText"/> writes it.</param>
    /// <returns>The fight with the package as it is now, or nothing if no copy in it was like that.</returns>
    public static Scenario? Follow(Scenario s, string was, Package now)
    {
        bool Old(Package? p) => p != null && ShareText.Write(p) == was; if (!s.Given.Exists(Old) && !s.Squads.Exists(q => Old(q.Package))) return null;
        var c = Copy(s); c.Given = c.Given.Select(p => Old(p) ? now.Clone() : p).DistinctBy(p => p.Name).ToList(); c.Squads = c.Squads.Select(q => Old(q.Package) ? q with { Package = now.Clone() } : q).ToList(); return c;
    }

    // ------------------------------------------------------------------ within bounds

    static float In(float v, float lo, float hi, float other) => float.IsFinite(v) ? Math.Clamp(v, lo, Math.Max(lo, hi)) : other;
    static Vector2 On(Scenario s, Vector2 p, float edge = 0) => new(In(p.X, edge, s.Width - edge, s.Width / 2), In(p.Y, edge, s.Height - edge, s.Height / 2));
    /// <summary>Puts right whatever could not be played: things off the table, numbers out of range, too much of everything. Works on the fight itself.</summary>
    public static Scenario Tidy(Scenario s)
    {
        s.Id = Id; s.Title = Name(s.Title); s.FullBase = false; s.EnemyPlan = null; s.Sites = new(); s.NodeSize = 0; s.Width = In(s.Width, MinWidth, MaxWidth, 44); s.Height = In(s.Height, MinHeight, MaxHeight, 28); if (!Enum.IsDefined(s.Table)) s.Table = default;
        s.Walls = (s.Walls ?? []).Select(w => Put(s, w)).OfType<Wall>().Take(MostWalls).ToArray(); s.Gates = (s.Gates ?? []).Select(g => Put(s, new Wall(g.X, g.Y, g.W, g.H))).OfType<Wall>().Select(w => new Gate(w.X, w.Y, w.W, w.H)).Take(MostGates).ToArray();
        s.Spots = (s.Spots ?? []).Take(MostSpots).Select(p => On(s, p)).ToArray(); s.SpotSize = In(s.SpotSize, 2, 14, 5); s.SpotEvery = In(s.SpotEvery, 5, 120, 20); s.SpotShare = In(s.SpotShare, .05f, 1, .5f); s.HoldFor = s.Spots.Length == 0 ? 0 : In(s.HoldFor, 0, LongestFight, 30); if (s.HoldFor <= 0) s.Spots = [];
        s.TimeLimit = In(s.TimeLimit, 10, LongestFight, 120); s.SurviveFor = In(s.SurviveFor, 0, LongestFight, 0); s.LetPast = Math.Clamp(s.LetPast, 0, 99); s.StartMinerals = In(s.StartMinerals, 0, 5000, 0); s.Minerals = (s.Minerals ?? new()).Take(40).Select(p => On(s, p)).ToList(); s.StandingOrders = (s.StandingOrders ?? new()).Where(x => x != null).Take(12).ToList(); if (s.Rally is { } r) s.Rally = On(s, r);
        s.Given = (s.Given ?? new()).Where(p => p != null).DistinctBy(p => p.Name).ToList(); s.Squads = (s.Squads ?? new()).Where(q => q != null && Enum.IsDefined(q.Kind) && q.Team is 0 or 1).Take(MostSquads).Select(q => Put(s, q)).ToList(); int room = MostTogether; s.Squads = s.Squads.Select(q => { int n = Math.Min(q.Count, room); room -= n; return q.Count == n ? q : q with { Count = n }; }).Where(q => q.Count > 0).ToList(); s.BringHome = Math.Clamp(s.BringHome, 0, s.Squads.Where(q => q.Team == 0 && q.March != null).Sum(q => q.Count)); if (string.IsNullOrWhiteSpace(s.One)) s.One = "porter"; if (string.IsNullOrWhiteSpace(s.Many)) s.Many = "porters";
        return s;
    }
    static Squad Put(Scenario s, Squad q)
    {
        var at = On(s, new(q.X, q.Y), .5f); return q with { X = at.X, Y = at.Y, Count = Math.Clamp(q.Count, 1, MostUnits), PerRow = Math.Clamp(q.PerRow, 1, MostUnits), At = In(q.At, 0, LongestWait, 0), Delay = In(q.Delay, 0, LongestWait, 0), Facing = In(q.Facing, -7, 7, 0), Group = Math.Clamp(q.Group, 0, 9), Band = Math.Clamp(q.Band, 0, 99), Captain = Enum.IsDefined(q.Captain) ? q.Captain : Flag.None, Attack = q.Attack is { } a ? On(s, a) : null, March = q.March is { Length: > 0 } m ? m.Take(12).Select(p => On(s, p)).ToArray() : null };
    }
    static Wall? Put(Scenario s, Wall w)
    {
        if (!float.IsFinite(w.X + w.Y + w.W + w.H) || w.W < .4f || w.H < .4f) return null; float x = Math.Clamp(w.X, 0, s.Width - .5f), y = Math.Clamp(w.Y, 0, s.Height - .5f), x2 = Math.Clamp(w.X + w.W, .5f, s.Width), y2 = Math.Clamp(w.Y + w.H, .5f, s.Height);
        // One that fits is left exactly as it is: adding and taking away again would shift it by a hair.
        return x == w.X && y == w.Y && x2 == w.X + w.W && y2 == w.Y + w.H ? w : x2 - x < .4f || y2 - y < .4f ? null : new(x, y, x2 - x, y2 - y);
    }
    public static string Name(string? s) { s = new string((s ?? "").Where(c => !char.IsControl(c) && c is not ('[' or ']')).ToArray()).Trim(); s = s.Length > NameLength ? s[..NameLength].TrimEnd() : s; return s == "" ? "New fight" : s; }

    public static int Total(Scenario s) => s.Squads.Sum(q => q.Count);
    /// <summary>What still keeps a fight from being played, in words for the player, or nothing.</summary>
    public static string? Missing(Scenario s) =>
        !s.Squads.Any(q => q.Team == 0 && q.Kind.IsSoldier()) ? "Nobody is on your side yet. Drag one of yours onto the table." :
        !s.Squads.Any(q => q.Team == 1) ? "There is nobody to fight yet. Drag one of theirs onto the table." :
        // Such a side has lost before anybody moves. A ring can be held by anybody.
        !s.Holds && s.Squads.All(q => q.Team != 0 || World.CannotWin(q.Kind)) ? "Decoys, medics and jammers can't win a fight alone. Add one of yours that can." :
        !s.Holds && s.Squads.All(q => q.Team != 1 || World.CannotWin(q.Kind)) ? "Decoys, medics and jammers can't win a fight alone. Add one of theirs that can." :
        !s.Squads.Any(q => q.Team == 0 && q.At <= 0 && (s.Holds ? q.Kind.IsSoldier() : !World.CannotWin(q.Kind))) ? "Nobody of yours is there at the start, so the fight would be lost at once." : null;

    // ------------------------------------------------------------------ putting things down

    /// <summary>The lowest number no squad of yours has. Zero when all nine are taken.</summary>
    public static int FreeKey(Scenario s) { for (int k = 1; k < 10; k++) if (s.Squads.All(q => q.Team != 0 || q.Group != k)) return k; return 0; }
    static Vector2 Middle(IEnumerable<Squad> all) { Vector2 m = default; float n = 0; foreach (var q in all) { m += new Vector2(q.X, q.Y) * q.Count; n += q.Count; } return m / n; }
    /// <summary>Where the enemy would want to go from here: the gate, the ring, or else your army.</summary>
    public static Vector2 Aim(Scenario s, Vector2 from)
    {
        if (s.Gates.Length > 0) return s.Gates.MinBy(g => g.Distance(from)).Middle; if (s.Spots.Length > 0) return s.Spots[0];
        var ours = s.Squads.Where(q => q.Team == 0 && !q.Porter).ToList(); return Half(ours.Count > 0 ? Middle(ours) : new(MathF.Max(3, s.Width - from.X), from.Y));
    }
    public static Vector2 Half(Vector2 p) => new(MathF.Round(p.X * 2) / 2, MathF.Round(p.Y * 2) / 2);
    static int Usual(UnitKind k) => k switch { UnitKind.Lobber or UnitKind.Shieldbearer or UnitKind.Harpooner => 3, UnitKind.Medic or UnitKind.Decoy => 2, UnitKind.Jammer => 1, _ => 6 };
    /// <summary>A squad as it comes out of the tray: a handful, set up to do something sensible at once.</summary>
    public static Squad New(Scenario s, UnitKind kind, int team, Vector2 at) => team == 0 ? new(0, kind, Usual(kind), at.X, at.Y) { Group = FreeKey(s), PerRow = 3 } : new(1, kind, Usual(kind), at.X, at.Y) { Package = Packages.Usual(kind, true), Attack = Aim(s, at), PerRow = 3, Facing = Toward(at, Aim(s, at)) };
    /// <summary>The way a squad looks when it is sent somewhere. Zero stands for the usual way: right for yours, left for theirs.</summary>
    public static float Toward(Vector2 from, Vector2 to) { var d = to - from; return d.LengthSquared() < 1 || d.X < 0 && MathF.Abs(d.Y) < -d.X * .35f ? 0 : MathF.Atan2(d.Y, d.X) is var a && MathF.Abs(a) < .01f ? .01f : a; }

    public static bool Escapes(Scenario s) => s.Squads.Any(q => q is { Team: 1, March: not null });
    /// <summary>Gives an enemy squad something else to do.</summary>
    public static void Send(Scenario s, int i, Errand e)
    {
        var q = s.Squads[i]; var from = new Vector2(q.X, q.Y); bool first = !Escapes(s); if (e == Errand.Attack ? q.Attack != null : e == Errand.Escape ? q.March != null : q.Attack == null && q.March == null) return;
        // An escape leads to the far side of the table, past whoever stands in between.
        Vector2? to = e switch { Errand.Attack => Aim(s, from), Errand.Escape => new(q.X > s.Width / 2 ? 3 : s.Width - 3, q.Y), _ => null }; s.Squads[i] = q with { Attack = e == Errand.Attack ? to : null, March = e == Errand.Escape ? [to!.Value] : null, Facing = to is { } t ? Toward(from, t) : q.Facing };
        if (e != Errand.Escape) { if (!Escapes(s) && s.Gates.Length == 0) s.LetPast = 0; return; } if (first && s.Gates.Length == 0) s.LetPast = q.Count / 4;
        // What the line on screen calls them. A name the fight came with stays.
        if (first || s.Many == "units" || Kinds.Any(k => s.Many == RuleText.TypeNames(k))) { var kinds = s.Squads.Where(x => x is { Team: 1, March: not null }).Select(x => x.Kind).Distinct().ToList(); (s.One, s.Many) = kinds.Count == 1 ? (RuleText.TypeNoun(kinds[0]), RuleText.TypeNames(kinds[0])) : ("unit", "units"); }
    }

    /// <summary>A wall, gate or ring dropped without drawing it.</summary>
    public static Wall NewWall(Vector2 at) => new(at.X - 1, at.Y - 3, 2, 6);
    public static Gate NewGate(Vector2 at) => new(at.X - 1, at.Y - 4, 2, 8);
    /// <summary>A gate changes what the fight is about, so whoever was coming for your army now comes for the gate.</summary>
    public static void AddGate(Scenario s, Gate g) { bool first = s.Gates.Length == 0; s.Gates = [.. s.Gates, g]; if (first) Turn(s, g.Middle); }
    public static void AddRing(Scenario s, Vector2 at) { bool first = s.Spots.Length == 0; s.Spots = [.. s.Spots, at]; if (!first) return; s.HoldFor = MathF.Min(30, s.TimeLimit / 2); Turn(s, at); }
    /// <summary>Whoever was coming for a gate or a ring that is taken away goes for the next one, or for your army.</summary>
    public static void DropGate(Scenario s, int i) { var was = s.Gates[i].Middle; s.Gates = s.Gates.Where((_, n) => n != i).ToArray(); if (s.Gates.Length == 0) s.LetPast = 0; Lost(s, was); }
    public static void DropRing(Scenario s, int i) { var was = s.Spots[i]; s.Spots = s.Spots.Where((_, n) => n != i).ToArray(); if (s.Spots.Length == 0) s.HoldFor = 0; Lost(s, was); }
    static void Lost(Scenario s, Vector2 was) { for (int i = 0; i < s.Squads.Count; i++) if (s.Squads[i] is { Team: 1, Attack: { } a } q && Vector2.Distance(a, was) < .6f) { var from = new Vector2(q.X, q.Y); var to = Aim(s, from); s.Squads[i] = q with { Attack = to, Facing = Toward(from, to) }; } }
    static void Turn(Scenario s, Vector2 to) { for (int i = 0; i < s.Squads.Count; i++) if (s.Squads[i] is { Team: 1, Attack: not null } q) s.Squads[i] = q with { Attack = to, Facing = Toward(new(q.X, q.Y), to) }; }

    /// <summary>The kind of soldier the enemy has most of, by what they cost, or nothing.</summary>
    public static UnitKind? Most(Scenario s, Tuning t, int team = 1) => s.Squads.Where(q => q.Team == team && q.Kind.IsSoldier() && q.March == null && t[q.Kind].Damage > 0).GroupBy(q => q.Kind).OrderByDescending(g => g.Sum(q => q.Count) * t[g.Key].Cost).Select(g => (UnitKind?)g.Key).FirstOrDefault();
    /// <summary>The same fight with a few more of one kind on one side, or fewer when the number is below zero. Nothing if there is no room for them, or not that many to take.</summary>
    public static Scenario? More(Scenario s, UnitKind kind, int n, int team = 1)
    {
        if (n > 0 && Total(s) + n > MostTogether) return null; var c = Copy(s); for (int left = Math.Abs(n), way = Math.Sign(n); left > 0; left--)
        {
            // More go to the smallest squad and fewer come from the biggest, so waves stay in proportion.
            var all = Enumerable.Range(0, c.Squads.Count).Where(i => c.Squads[i] is var q && q.Team == team && q.Kind == kind && q.March == null && (way > 0 ? q.Count < MostUnits : q.Count > 1)).ToList(); if (all.Count == 0) return null;
            int at = way > 0 ? all.MinBy(i => c.Squads[i].Count) : all.MaxBy(i => c.Squads[i].Count); c.Squads[at] = c.Squads[at] with { Count = c.Squads[at].Count + way };
        }
        return c;
    }
}

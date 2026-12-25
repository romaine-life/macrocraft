namespace Macrocraft.Sim;

/// <summary>The one thing a package is about, for a flag or a call that has room for only one. Manual is no package at all, Nothing a package without rules.</summary>
public enum Sign { Manual, Nothing, Stands, Back, In, Around, Place, Keg, Hook, Beam, Field, Horn }

/// <summary>
/// What a package makes its units do, read from its rules and never from its name. Its flag (game/PackageFlag.cs) and its call are both made from
/// this, so whoever changes a rule changes them too. Two packages that do the same have equal signs.
/// </summary>
/// <remarks>It goes by what the package does when told to attack. Only a package with nothing to say about that is read by what it does left alone, and then by its reflexes.</remarks>
public readonly record struct PackageSign
{
    /// <summary>What it is about: the ability it uses, and otherwise the first thing in its rules that moves a unit.</summary>
    public Sign Main { get; init; }
    /// <summary>How far it steps back from an enemy: 0 never, 1 only a step (up to 2.5), 2 a good way (up to 5, as far as a rifle shoots), 3 farther than that.</summary>
    public int Back { get; init; }
    /// <summary>How near it goes to its target between shots: 0 no nearer than it has to, 1 a little nearer, 2 close (2.5 or less), 3 right up to it (less than 1).</summary>
    public int In { get; init; }
    /// <summary>Everyone takes another side of the target, or goes round behind it. Behind is only the second.</summary>
    public bool Around { get; init; } public bool Behind { get; init; }
    /// <summary>Goes back to where it was sent: 0 never, 1 when it has strayed a little, 2 only from far away (more than 8).</summary>
    public int Place { get; init; }
    /// <summary>Keeps its own people apart from each other.</summary>
    public bool Apart { get; init; }
    /// <summary>The abilities it uses.</summary>
    public bool Keg { get; init; } public bool Hook { get; init; } public bool Beam { get; init; } public bool Field { get; init; }
    /// <summary>It has a reflex, so it may act in the middle of a move.</summary>
    public bool Reflex { get; init; }
    /// <summary>Its rules are the player's own work: no package that comes with the game has the same ones.</summary>
    public bool Own { get; init; }

    /// <summary>It never steps back, closes in, goes round or walks home. It goes as far as its weapon needs and stays there.</summary>
    public bool Stands => Main > Sign.Nothing && Back == 0 && In == 0 && !Around && Place == 0;

    public static PackageSign Of(Package? p)
    {
        if (p == null) return default; var s = Read(Works(p.Attack) ? p.Attack : Works(p.LeftAlone) ? p.LeftAlone : p.Reflexes); s = s with { Reflex = Works(p.Reflexes), Own = !Shipped.Value.Contains(Print(p)) };
        // An ability counts wherever it is used.
        foreach (var part in new[] { p.Attack, p.LeftAlone, p.Reflexes }) for (int i = 0; i < part.Count; i++) if (part[i].On && Uses(part[i].Do) is var a && a != Sign.Manual && RuleText.Reached(part, i))
            s = s with { Main = s.Main >= Sign.Keg ? s.Main : a, Keg = s.Keg || a == Sign.Keg, Hook = s.Hook || a == Sign.Hook, Beam = s.Beam || a == Sign.Beam, Field = s.Field || a == Sign.Field };
        return s;
    }

    /// <summary>Whether a list of rules makes a unit do anything. Choosing a target alone does not.</summary>
    static bool Works(List<Rule> part) { foreach (var r in part) if (r.On && !r.IsAim) return true; return false; }
    static Sign Uses(Act a) => a switch { Act.LightFuse => Sign.Keg, Act.ThrowHook or Act.ThrowHookAhead => Sign.Hook, Act.MendWorst or Act.MendNearest or Act.MendType or Act.MendSame => Sign.Beam, Act.RaiseField or Act.LowerField => Sign.Field, Act.BlowHorn => Sign.Horn, _ => Sign.Manual };

    static PackageSign Read(List<Rule> part)
    {
        if (!Works(part)) return new() { Main = Sign.Nothing };
        // What it does all the time comes before what it does now and then, such as running when hurt.
        Sign always = default, sometimes = default; int back = 0, backs = 0, near = 0, nears = 0, place = 0; bool around = false, behind = false, apart = false;
        foreach (var r in part)
        {
            if (!r.On || r.IsAim) continue; bool often = r.When.All(c => Everyday(c.Kind)); var what = Sign.Manual;
            switch (r.Do)
            {
                case Act.BackAway: case Act.BackToSquad: case Act.BackToStart:
                    what = Sign.Back; int b = r.Do == Act.BackToSquad ? 1 : r.Do == Act.BackToStart ? 3 : Away(Until(r)); if (often) back = Math.Max(back, b); else backs = Math.Max(backs, b); break;
                case Act.Chase: case Act.GetInFront: case Act.Continue:
                    what = Sign.In; int n = r.Do == Act.GetInFront ? 2 : r.Do == Act.Continue ? 1 : Close(Until(r)); if (often) near = Math.Max(near, n); else nears = Math.Max(nears, n); break;
                case Act.Surround: what = Sign.Around; around = true; break;
                case Act.Flank: what = Sign.Around; around = behind = true; break;
                case Act.BackToSpot: what = Sign.Place; float far = 0; foreach (var c in r.When) if (c.Kind == Cond.FarFromSpot) far = MathF.Max(far, c.Value); place = Math.Max(place, far > 8 ? 2 : 1); break;
                case Act.HoldStill: what = Sign.Stands; break;
                case Act.Spread: apart = true; break;
            }
            if (what != Sign.Manual) { if (often && always == Sign.Manual) always = what; if (sometimes == Sign.Manual) sometimes = what; }
            if (RuleText.Closes(r)) break; // No rule after this one is ever reached.
        }
        return new() { Main = always != Sign.Manual ? always : sometimes != Sign.Manual ? sometimes : Sign.Stands, Back = back > 0 ? back : backs, In = near > 0 ? near : nears, Around = around, Behind = behind, Place = place, Apart = apart };
    }

    static int Away(float v) => v <= 2.5f ? 1 : v <= 5 ? 2 : 3;
    static int Close(float v) => v < 1 ? 3 : v <= 2.5f ? 2 : 1;
    /// <summary>The distance at which a rule about distance lets go. Its own conditions can end it sooner, unless it is kept up.</summary>
    static float Until(Rule r)
    {
        float v = r.Value; if (r.For <= 0) foreach (var c in r.When) if (r.Do == Act.BackAway ? c.Kind is Cond.EnemyWithin or Cond.TargetWithin : c.Kind == Cond.TargetBeyond) v = r.Do == Act.BackAway ? MathF.Min(v, c.Value) : MathF.Max(v, c.Value); return v;
    }
    /// <summary>True again and again in any fight, because of the rhythm of a weapon or of how far apart people are.</summary>
    static bool Everyday(Cond c) => c is Cond.Always or Cond.WeaponReady or Cond.Reloading or Cond.MovedSinceShot or Cond.HealthAbove or Cond.EnemyWithin or Cond.NoEnemyWithin or Cond.TargetWithin or Cond.TargetBeyond or Cond.TargetIs or Cond.TargetHealthBelow or Cond.TargetComingAtMe
        or Cond.EnemiesSeen or Cond.AlliesNear or Cond.FightingFor or Cond.AbilityReady or Cond.TargetClear or Cond.FarFromSpot or Cond.FriendWithin;

    // ---------------------------------------------------------------- whose it is

    /// <summary>Everything the player can be handed. The answers to drills are not in it: whoever writes one has written it.</summary>
    static readonly Lazy<HashSet<ulong>> Shipped = new(() => Packages.Starter().Concat([Skirmish.Veteran(), Skirmish.Raider()]).Concat(Enum.GetValues<UnitKind>().SelectMany(k => new[] { Packages.Usual(k, false), Packages.Usual(k, true) }))
        .Concat(Campaign.All.Concat(Challenges.All).Concat(Drills.All.Select(d => d.Scenario)).SelectMany(f => f.Given.Concat(f.Squads.Select(q => q.Package).OfType<Package>()))).Concat(Drills.All.Select(d => d.Starter)).Select(Print).ToHashSet());

    /// <summary>A number that stands for its rules alone. Another name or note does not change it.</summary>
    static ulong Print(Package p)
    {
        ulong h = 14695981039346656037; void Add(int v) { h = (h ^ (uint)v) * 1099511628211; h ^= h >> 29; } Add(BitConverter.SingleToInt32Bits(p.AloneWithin));
        foreach (var part in new[] { p.Attack, p.LeftAlone, p.Reflexes })
        {
            Add(-1); foreach (var r in part)
            {
                Add((int)r.Do); Add(BitConverter.SingleToInt32Bits(r.Value)); Add(r.Type is { } t ? (int)t + 1 : 0); Add(BitConverter.SingleToInt32Bits(r.For)); Add(r.On ? 1 : 0);
                foreach (var c in r.When) { Add(1000 + (int)c.Kind); Add(BitConverter.SingleToInt32Bits(c.Value)); Add(BitConverter.SingleToInt32Bits(c.Within)); Add(c.Type is { } k ? (int)k + 1 : 0); }
            }
        }
        return h;
    }
}

using System.Numerics;
namespace Macrocraft.Sim;

// Gunners who remember what you do. Turn back often enough and they stop believing that you will ever come: they rest, and that is the moment to come.
// The habit itself is counted in MoreRules.cs, for either side and any package. Here is the package built on it, and what the screen shows of it.

public sealed partial class World
{
    /// <summary>A watcher's rule: rest for a while, because the others always turn back (or always follow).</summary>
    static bool IsRest(Rule r) => r.On && r.Do == Act.HoldStill && r.For > 0 && r.When.Exists(c => c.Kind is Cond.TheyBackedOff or Cond.TheyChased);
    /// <summary>Whether whoever carries this watches what the other side does, and rests when it has seen enough.</summary>
    public static bool Watches(Package? p) => p != null && (p.Attack.Exists(IsRest) || p.LeftAlone.Exists(IsRest));
    static Rule? RestRule(Unit u) => RestRule(u, out _, out _);
    static Rule? RestRule(Unit u, out Part part, out int at)
    {
        (part, at) = (u.Order.Kind == OrderKind.Idle ? Part.LeftAlone : Part.Attack, 0); if (u.Package is not { } p) return null;
        for (int k = 0; k < 2; k++, part = part == Part.Attack ? Part.LeftAlone : Part.Attack) { var l = p[part]; for (at = 0; at < l.Count; at++) if (IsRest(l[at])) return l[at]; } return null;
    }
    /// <summary>Seconds this unit is an easy target: worn out by a charge, or resting because it has stopped believing somebody.</summary>
    public static float OffGuard(Unit u) => u.Worn > 0 ? u.Worn : u.Keep.Rule is { } r && IsRest(r) ? MathF.Max(0, u.Keep.Left) : 0;
    /// <summary>How much a watcher still believes that they are coming: 1 at first, less each time they turn back, 0 while it rests. Null for anybody else.</summary>
    public float? Belief(Unit u)
    {
        if (RestRule(u) is not { } r) return null; if (u.Worn <= 0 && OffGuard(u) > 0) return 0;
        var c = r.When.Find(x => x.Kind is Cond.TheyBackedOff or Cond.TheyChased)!; return MathF.Max(.12f, 1 - Habit(u, c.Kind == Cond.TheyChased) / MathF.Max(1, c.Value));
    }
    /// <summary>
    /// For working out what it cost to go in while they were awake. Once, from the moment somebody comes within their reach, all of one side's watchers rest as if they had seen
    /// the habit. With <paramref name="on"/>, whoever rests because of what it has seen does not wake up again.
    /// </summary>
    public void Lull(int team, bool on)
    {
        if (on) { foreach (var u in Units) if (u.Team == team && OffGuard(u) > 0) u.Keep.Left = MathF.Max(u.Keep.Left, .5f); return; }
        bool near = false; foreach (var u in Units) if (u.Team == team && !u.Lulled && RestRule(u) != null) foreach (var e in Units) if (e.Team != team && !e.S.Building && Gap(u, e) <= u.S.Range) { near = true; break; } if (!near) return;
        foreach (var u in Units) if (u.Team == team && !u.Lulled && RestRule(u, out var part, out int at) is { } r) { u.Lulled = true; u.Fire = null; KeepAt(u, r, part, at); }
    }
}

public sealed partial class Unit
{
    /// <summary>Put to rest once by <see cref="World.Lull"/>.</summary>
    public bool Lulled;
}

public partial struct UnitFrame
{
    /// <summary>It has a rule that makes it rest once it has seen a habit.</summary>
    public bool Watches;
    /// <summary>How much a watcher still believes that they are coming, from 1 down to 0. At 0 it rests.</summary>
    public float Belief;
    internal void FillEyes(Unit u, World w) { if (w.Belief(u) is { } b) (Watches, Belief) = (true, b); }
}

public static partial class Packages
{
    /// <summary>
    /// Shells whoever comes near, half of them where you stand and half where you would run to, so there is no dodging it. But it learns:
    /// somebody who always turns back is not worth a shell.
    /// </summary>
    /// <param name="times">How often in a row you have to turn back before it stops believing you.</param>
    /// <param name="rest">Seconds it rests then, whatever happens around it.</param>
    public static Package Watcher(int times = 3, float rest = 10) => new()
    {
        Name = "Watchful gunner", Note = "Shells whoever comes near, until it stops believing that they mean it.",
        Attack = Watch(times, rest), AloneWithin = RuleText.Alone.Max,
    };
    static List<Rule> Watch(int times, float rest) =>
    [
        R(Act.AimNearest), Keep(rest, R(Act.HoldStill, C(Cond.TheyBackedOff, times), C(Cond.NoEnemyWithin, 5))),
        // One time less, and half of them no longer bother to fire.
        R(Act.HoldStill, C(Cond.TheyBackedOff, times - 1), C(Cond.NoEnemyWithin, 5), C(Cond.Chance, 50)),
        R(Act.ShootAhead, C(Cond.EnemyWithin, 10), C(Cond.Chance, 50)), R(Act.ShootStraight, C(Cond.EnemyWithin, 10)), R(Act.HoldStill),
    ];
}

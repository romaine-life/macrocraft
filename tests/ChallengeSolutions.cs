using System.Numerics; using Macrocraft.Sim;
/// <summary>A worked answer for each of the later fights. Kept out of the game so it gives nothing away.</summary>
public static class ChallengeSolutions
{
    static Condition C(Cond k, float v = 0, UnitKind? t = null, float w = 0) => new(k, v, t, w);
    static Rule R(Act a, params Condition[] w) => new(a, w);
    static Rule V(Act a, float v, params Condition[] w) => new(a, w) { Value = v };
    static Rule T(Act a, UnitKind k, params Condition[] w) => new(a, w) { Type = k };
    static Package P(params Rule[] r) => new() { Name = "Answer", Attack = r.ToList(), LeftAlone = r.Select(x => x.Clone()).ToList() };
    static Package Dodging(Package p) { p = p.Clone(); p.Name += ", dodging"; p.Reflexes = [R(Act.Dodge, C(Cond.ShellComing))]; return p; }

    // Fields, so the plan search can find them by name.
    public static readonly Package Plant = P(R(Act.AimNearest), V(Act.Chase, 3f, C(Cond.Reloading)), R(Act.Shoot));
    /// <summary>Backs away from brawlers, stands up to runners.</summary>
    public static readonly Package Smart = P(R(Act.AimNearest), V(Act.Chase, 0.1f, C(Cond.Reloading), C(Cond.EnemyWithin, 5, UnitKind.Runner)), V(Act.BackAway, 4.5f, C(Cond.Reloading), C(Cond.NoEnemyWithin, 5, UnitKind.Runner)), R(Act.Shoot));
    public static readonly Package ThiefCatcher = P(T(Act.AimType, UnitKind.Worker), R(Act.Shoot));
    public static readonly Package LobberKiller = Dodging(P(T(Act.AimType, UnitKind.Lobber), V(Act.Chase, 1, C(Cond.Reloading)), R(Act.Shoot)));
    public static readonly Package JammerFirst = P(T(Act.AimType, UnitKind.Jammer), R(Act.ShootStraight, C(Cond.TargetIs, 0, UnitKind.Jammer)), V(Act.BackAway, 6, C(Cond.Reloading)), R(Act.AimNearest), R(Act.ShootStraight));
    /// <summary>Keeps to its post and shoots what comes into reach.</summary>
    public static readonly Package Post = P(R(Act.AimNearest), R(Act.Shoot, C(Cond.TargetWithin, 5)), R(Act.HoldStill));
    /// <summary>The same, but nothing distracts it from the runners.</summary>
    public static readonly Package Gatekeeper = P(T(Act.AimType, UnitKind.Runner), R(Act.AimNearest), V(Act.Chase, 0.5f, C(Cond.Reloading), C(Cond.TargetWithin, 6)), R(Act.Shoot, C(Cond.TargetWithin, 7)), R(Act.HoldStill));
    public static readonly Package FarPost = P(R(Act.AimNearest), R(Act.ShootStraight, C(Cond.TargetWithin, 10)), R(Act.HoldStill));
    /// <summary>Fills a gap: hits whoever is right in front of it and takes no step for anyone.</summary>
    public static readonly Package Cork = P(R(Act.AimNearest), R(Act.Shoot, C(Cond.TargetWithin, 1.2f)), R(Act.HoldStill));
    /// <summary>Goes for whoever can hurt the porter and walks on past the bait.</summary>
    public static readonly Package Bodyguard = P(T(Act.AimType, UnitKind.Runner, C(Cond.EnemyWithin, 9, UnitKind.Runner)), T(Act.AimType, UnitKind.Brawler, C(Cond.EnemyWithin, 9, UnitKind.Brawler)), V(Act.Chase, 3f, C(Cond.Reloading), C(Cond.TargetWithin, 8)), R(Act.Shoot, C(Cond.TargetIs, 0, UnitKind.Runner)), R(Act.Shoot, C(Cond.TargetIs, 0, UnitKind.Brawler)), R(Act.Continue));

    /// <summary>One moment of the plan. A squad that is told to stay is not sent after the next enemy when it runs out of orders. With means it walks beside the porter, that far from it. Ring means it is steered back into the ring whenever too many have drifted out. Kill means clicking the nearest enemy of that kind, as soon as one can be seen. Hook means its harpooners throw by hand at that kind whenever the line is clear, and Captain that they throw only at whoever carries the flag. Blow means their captain blows his horn by hand once two in five of them are nearly in reach of somebody of that kind. Lead means it is walked away from whoever is close, twice a second, without going far from the other squads. Hound and Ram mean reading the nearest captain's flag and pressing the key for it, every time it changes.</summary>
    public sealed record Step(float At, int Group, Package? Package = null, Vector2? Attack = null, Vector2? Move = null, bool Stay = false, Vector2? With = null, bool Ring = false, UnitKind? Kill = null, bool Lead = false, UnitKind? Hook = null, bool Captain = false, UnitKind? Blow = null, Package? Hound = null, Package? Ram = null);

    public static readonly Dictionary<string, Step[]> For = new()
    {
        ["follow-the-ring"] = [new(0, 1, Packages.FireAsYouGo(), Ring: true)],
        ["you-know-this-one"] = [new(0, 1, Packages.Kite(), Move: new(40, 6)), new(38, 1, Dodging(Packages.Headhunter()), Move: new(17, 29), Stay: true), new(49, 1, Dodging(Packages.Headhunter()))],
        ["nobody-gets-past"] = [new(0, 1, Gatekeeper, Move: new(9, 18), Stay: true), new(0, 2, Gatekeeper, Move: new(9, 22), Stay: true), new(0, 3, Gatekeeper, Move: new(6.5f, 20), Stay: true), .. new[] { 15, 24, 34 }.SelectMany(t => new Step[] { new(t, 1, Gatekeeper, Move: new(9, 18), Stay: true), new(t, 2, Gatekeeper, Move: new(9, 22), Stay: true) })],
        ["stop-thief"] = [new(0, 1, Packages.Kite()), new(0, 2, ThiefCatcher, Move: new(47, 22))],
        ["the-stopper"] = [new(0, 1, Cork, Move: new(27.5f, 17), Stay: true), new(0, 2, Post, Move: new(23.5f, 17), Stay: true), new(0, 3, FarPost, Move: new(19, 17), Stay: true), .. new[] { 20, 33 }.Select(t => new Step(t, 1, Cork, Move: new(27.5f, 17), Stay: true))],
        ["mind-the-corners"] = [new(0, 1, Packages.Press(), Stay: true), new(0, 2, null, Move: new(23, 14), Stay: true), new(0, 3, null, Move: new(8, 15), Stay: true), new(0, 4, null, Stay: true), new(11, 3, null, Move: new(38, 16), Stay: true), new(13, 1, Packages.Press(), Move: new(17, 15), Stay: true), new(14, 4, null, Move: new(21, 15), Stay: true), new(25, 4, null, Move: new(53, 14), Stay: true), new(27, 1, Packages.Press(), Move: new(30, 15), Stay: true), new(39, 1, Packages.LooseOrder())],
        ["the-slow-walk"] = [new(0, 1, Bodyguard, With: new(2, 0)), new(0, 2, Bodyguard, With: new(-2, 0))],
        ["before-the-bell"] = [new(0, 1, Packages.Sidestep(), Move: new(46, 29), Stay: true), new(0, 2, Packages.Encircle(), Move: new(33, 37), Stay: true), new(9, 2, Packages.Encircle(), Move: new(64, 30), Stay: true), new(14, 1, Packages.Sidestep(), Attack: new(44, 29)), new(19, 2, Packages.Encircle(), Kill: UnitKind.Depot)],
        ["dead-air"] = [new(0, 1, Packages.Kite(), Stay: true), new(0, 2, null, Stay: true), new(11.5f, 2, null, Kill: UnitKind.Jammer), new(12.3f, 1, Packages.Kite(), Move: new(6, 28), Stay: true), new(17, 1, Packages.Kite())],
        ["second-thoughts"] = [new(0, 1, Packages.HoldTheLine(), Hound: Packages.HoldTheLine(), Ram: Packages.Kite())],
        ["save-your-breath"] = [new(0, 1, null, Blow: UnitKind.Rifle)],
        ["save-some"] = [new(0, 1, Packages.Kite(), Stay: true), new(0, 2, null, Move: new(9, 12), Stay: true), new(0, 3, null, Stay: true), new(0, 4, null, Move: new(9, 28), Stay: true), new(3.5f, 3, Packages.RollIn(), Attack: new(30, 20)), new(16.5f, 2, Packages.RollIn(), Attack: new(30, 20)), new(29.5f, 4, Packages.RollIn(), Attack: new(30, 20))],
        ["chase-me"] = [new(0, 1, Packages.Press(), Stay: true), new(0, 2, null, Stay: true, Lead: true)],
        ["the-flag"] = [new(0, 1, ThiefCatcher, Move: new(28, 28), Stay: true), new(0, 2, null, Move: new(45, 1), Stay: true), new(11, 1, Packages.Bait(), Attack: new(2, 31), Stay: true), new(13.4f, 2, Packages.TimidKite(), Hook: UnitKind.Rifle, Captain: true), new(19, 2, Packages.MedicsFirst(), Stay: true, Hook: UnitKind.Brawler), new(20, 1, Packages.CatchBreath(), Attack: new(70, 11))],
        ["the-way-out"] = [new(0, 1, Smart, Attack: new(32, 52), Stay: true), new(0, 2, Packages.Encircle(), Attack: new(32, 52), Stay: true), new(0, 3, Packages.Press(), Attack: new(32, 52), Stay: true),
            new(10, 1, Smart, Move: new(32, 44), Stay: true), new(10, 2, Packages.Encircle(), Move: new(32, 41), Stay: true), new(10, 3, Packages.Press(), Move: new(32, 39), Stay: true), new(30, 1, Smart), new(30, 2, Packages.Encircle()), new(30, 3, Packages.Press())],
        ["four-gates"] = [new(0, 1, Smart), new(0, 2, Packages.Kite()), new(0, 3, LobberKiller), new(0, 4, Packages.Encircle())],
        ["the-big-one"] = [new(0, 1, null, Attack: new(24, 24), Stay: true), new(0, 2, Packages.Encircle(), Move: new(20, 24), Stay: true), new(0, 3, Packages.Kite(), Move: new(18, 24), Stay: true), new(0, 4, Packages.Bombard(), Move: new(13, 24), Stay: true), new(0, 5, Packages.Headhunter(), Stay: true), new(0, 6, null, Move: new(16, 24), Stay: true),
            new(3, 5, Packages.Headhunter(), Move: new(24, 53), Stay: true), new(5.3f, 5, Packages.Headhunter(), Move: new(60, 53), Stay: true), new(12, 5, Packages.Headhunter(), Attack: new(55, 28), Stay: true), new(18, 1), new(18, 2, Packages.Encircle()), new(18, 3, Packages.Kite()), new(18, 4, Packages.Bombard()), new(18, 6), new(20, 5, Packages.Headhunter())],
    };

    public static World Run(Scenario s, Step[] steps, ulong seed = 1, float jitter = 0, Tuning? tuning = null, Action<World>? watch = null)
    {
        var w = s.Build(tuning ?? new Tuning(), seed, jitter, q => q.Team == 0 ? null : q.Package); var todo = steps.ToList(); var stay = new HashSet<int>(); var with = new Dictionary<int, Vector2>(); var ring = new HashSet<int>(); var lead = new HashSet<int>(); var hook = new Dictionary<int, (UnitKind Kind, bool Captain)>(); var hooked = new Dictionary<int, int>(); var blow = new Dictionary<int, UnitKind>(); var reads = new Dictionary<int, (Package Hound, Package Ram)>(); var up = new Dictionary<int, (Flag Flag, float Since, bool Done)>(); Vector2? was = null;
        while (w.Winner < 0)
        {
            foreach (var st in todo.Where(x => x.At <= w.Time).ToList())
            {
                if (!w.StartGroups.TryGetValue(st.Group, out var g)) { todo.Remove(st); continue; } var ids = g.ToArray();
                // A click needs something to click: the step waits until the squad's side can see one.
                Unit? prey = null; if (st.Kill is { } kind) { var one = g.Select(w.Get).FirstOrDefault(u => u != null); if (one == null) { todo.Remove(st); continue; } prey = w.SeenBy(0).Where(u => u.Kind == kind).MinBy(u => Vector2.Distance(u.Pos, one.Pos)); if (prey == null) continue; }
                todo.Remove(st); if (st.Stay) stay.Add(st.Group); else stay.Remove(st.Group); with.Remove(st.Group); if (st.Ring) ring.Add(st.Group); else ring.Remove(st.Group); if (st.Lead) lead.Add(st.Group); else lead.Remove(st.Group); if (st.Hook is { } fish) hook[st.Group] = (fish, st.Captain); else hook.Remove(st.Group); if (st.Blow is { } at0) blow[st.Group] = at0; else blow.Remove(st.Group); if (st.Hound is { } vh && st.Ram is { } vr) reads[st.Group] = (vh, vr); else reads.Remove(st.Group); up.Remove(st.Group);
                w.Issue(new(0, OrderKind.Idle, ids, SetsPackage: true, Package: st.Package)); if (st.With is { } off) with[st.Group] = off;
                if (st.Move is { } mv) w.Issue(new(0, OrderKind.Move, ids, mv));
                if (prey != null) w.Issue(new(0, OrderKind.AttackUnit, ids, prey.Pos, prey.Id));
                if (st.Attack is { } at) w.Issue(new(0, OrderKind.Attack, ids, at, Queue: st.Move != null));
            }
            if (s.Holds)
            {
                // Steered: two or three orders a second at most, as a hand would. Not steered: one attack order each time the ring moves.
                var spot = s.SpotAt(w.Time); bool moved = spot != was; was = spot;
                foreach (var (n, g) in w.StartGroups)
                {
                    var us = g.Select(w.Get).Where(u => u != null).ToList(); if (us.Count == 0) continue; var ids = us.Select(u => u!.Id).ToArray();
                    if (!ring.Contains(n)) { if (moved && !todo.Any(x => x.At <= w.Time)) w.Issue(new(0, OrderKind.Attack, ids, spot)); continue; }
                    if (w.Tick % 21 != 1) continue; int off = us.Count(u => Vector2.Distance(u!.Pos, spot) > s.SpotSize * .9f); if (off * 3 >= us.Count) w.Issue(new(0, OrderKind.Move, ids, spot)); else if (us.All(u => u!.Order.Kind != OrderKind.Attack)) w.Issue(new(0, OrderKind.Attack, ids, spot));
                }
            }
            if (w.Tick % 8 == 1) foreach (var (n, k) in hook) ThrowByHand(w, w.StartGroups[n], u => u.Kind == k.Kind && (!k.Captain || u.IsCaptain), hooked);
            if (w.Tick % 8 == 1) foreach (var (n, k) in blow) if (w.StartGroups[n].Select(w.Get).Where(u => u != null).ToList() is { Count: > 0 } men && men.Exists(u => w.HornReady(u!)) && men.Count(u => w.SeenBy(0).Any(e => e.Kind == k && World.Gap(u!, e) < 3)) * 5 >= men.Count * 2) w.Issue(new(0, OrderKind.Ability, men.Select(u => u!.Id).ToArray(), men[0]!.Pos));
            if (w.Tick % 4 == 1) foreach (var (n, k) in reads) ReadFlag(w, n, k, up);
            if (w.Tick % 15 == 1) foreach (int n in lead) LeadAway(w, w.StartGroups[n]);
            // About as often as a player would look back at the porter.
            if (w.Tick % 45 == 1 && w.Units.FirstOrDefault(u => u.Team == 0 && w.IsMarching(u.Id)) is { } porter) foreach (var (n, off) in with) w.Issue(new(0, OrderKind.Attack, w.StartGroups[n].ToArray(), porter.Pos + off));
            if (w.Tick % 30 == 1)
                foreach (var (n, g) in w.StartGroups)
                {
                    if (stay.Contains(n) || with.ContainsKey(n) || ring.Contains(n) || s.Holds) continue; var us = g.Select(w.Get).Where(u => u != null && u.Order.Kind == OrderKind.Idle).ToList(); if (us.Count == 0) continue;
                    var mid = us.Aggregate(Vector2.Zero, (a, u) => a + u!.Pos) / us.Count; var e = w.Units.Where(u => u.Team == 1).OrderBy(u => Vector2.Distance(u.Pos, mid)).FirstOrDefault();
                    if (e != null) w.Issue(new(0, OrderKind.Attack, us.Select(u => u!.Id).ToArray(), e.Pos));
                }
            w.Step(); watch?.Invoke(w);
        }
        return w;
    }

    /// <summary>Looks at the flag of the captain nearest to a squad, and presses the key that answers it 0.6 seconds after that flag went up.</summary>
    static void ReadFlag(World w, int n, (Package Hound, Package Ram) keys, Dictionary<int, (Flag Flag, float Since, bool Done)> up)
    {
        var us = w.StartGroups[n].Select(w.Get).Where(u => u != null).Select(u => u!).ToList(); if (us.Count == 0) return; var mid = us.Aggregate(Vector2.Zero, (a, u) => a + u.Pos) / us.Count;
        if (w.SeenBy(0).Where(u => u.Team == 1 && u.IsCaptain).MinBy(u => Vector2.Distance(u.Pos, mid)) is not { } c || Vector2.Distance(c.Pos, mid) > 16) return; var flag = c.Horn!.Flag;
        if (!up.TryGetValue(n, out var was) || was.Flag != flag) { up[n] = (flag, w.Time, false); return; } if (was.Done || w.Time - was.Since < .6f) return;
        up[n] = was with { Done = true }; w.Issue(new(0, OrderKind.Idle, us.Select(u => u.Id).ToArray(), SetsPackage: true, Package: flag == Flag.Hound ? keys.Hound : keys.Ram));
    }

    /// <summary>One press of F with the mouse a little ahead of somebody walking: only down a clear line, and never at somebody who is already on a hook. Aimed a quarter of a second late, as a hand would.</summary>
    internal static void ThrowByHand(World w, List<int> squad, Func<Unit, bool> wanted, Dictionary<int, int> hooked)
    {
        var foes = w.SeenBy(0).Where(u => u.Team == 1 && u.HookedBy == 0).ToList(); Unit? by = null, pick = null; float bs = float.MaxValue;
        foreach (var h in squad.Select(w.Get)) if (h is { Kind: UnitKind.Harpooner, AbilityLeft: <= 0, HookAim: <= 0, Helpless: false }) foreach (var f in foes.Where(f => wanted(f) && hooked.GetValueOrDefault(f.Id) <= w.Tick))
        {
            var d = f.Pos - h.Pos; float len = d.Length(); if (len > h.S.Reach - .5f || len < 2) continue; var dir = d / len;
            if (foes.Any(o => o != f && Vector2.Dot(o.Pos - h.Pos, dir) is var al && al > 0 && al < len && MathF.Abs((o.Pos - h.Pos).X * dir.Y - (o.Pos - h.Pos).Y * dir.X) < o.S.Radius + w.T.HookWidth + .1f) || !w.Map.Clear(h.Pos, f.Pos, .2f)) continue;
            if (len < bs) { bs = len; by = h; pick = f; }
        }
        if (pick == null) return; float fly = by!.S.Prepare + Vector2.Distance(by.Pos, pick.Pos) / w.T.HookSpeed; const float late = .25f;
        w.Issue(new(0, OrderKind.Ability, [by.Id], pick.Pos - pick.Vel * late + pick.Vel * (late + fly))); hooked[pick.Id] = w.Tick + 45;
    }

    /// <summary>One right-click on open ground: of sixteen ways to go, the one that keeps the most room from everybody in sight, clear of walls and edges, and not too far from the rest of the army.</summary>
    static void LeadAway(World w, List<int> squad)
    {
        var us = squad.Select(w.Get).Where(u => u != null).Select(u => u!).ToList(); var foes = w.SeenBy(0).Where(u => u.Team == 1).ToList(); if (us.Count == 0 || foes.Count == 0) return;
        var at = us.Aggregate(Vector2.Zero, (a, u) => a + u.Pos) / us.Count; if (foes.Min(e => Vector2.Distance(e.Pos, at)) > 9) return;
        var rest = w.Units.Where(u => u.Team == 0 && !squad.Contains(u.Id)).ToList(); var middle = rest.Count == 0 ? at : rest.Aggregate(Vector2.Zero, (a, u) => a + u.Pos) / rest.Count; Vector2? best = null; float most = float.MinValue;
        for (int i = 0; i < 16; i++)
        {
            var dir = new Vector2(MathF.Cos(i * MathF.PI / 8), MathF.Sin(i * MathF.PI / 8)); var to = at + dir * 5; if (to.X < 2 || to.Y < 2 || to.X > w.Map.Width - 2 || to.Y > w.Map.Height - 2 || !w.Map.Clear(at, to, .8f)) continue;
            // Room now, halfway there and at the end, with everyone after the squad coming closer all the while.
            float room = MathF.Min(foes.Min(e => Vector2.Distance(e.Pos, at + dir * 1.5f)), foes.Min(e => Vector2.Distance(e.Pos, to)) - 2.5f), far = Vector2.Distance(to, middle), score = MathF.Min(room, 7) - MathF.Max(0, far - 9) * .5f - MathF.Max(0, 4 - far) * .8f; if (score > most) { most = score; best = to; }
        }
        if (best is { } go) w.Issue(new(0, OrderKind.Move, us.Select(u => u.Id).ToArray(), go));
    }
}

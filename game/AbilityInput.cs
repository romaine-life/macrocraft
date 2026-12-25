using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

public partial class BattleScreen
{
    /// <summary>One key press, aimed at the mouse: no second click, because the timing is the hard part.</summary>
    public void UseAbility()
    {
        if (Replaying || Over || Waits()) return; var own = OwnKind(); if (own.Length == 0) { Nobody(); return; }
        // A captain of your own comes before everything else in the selection. While he gets his breath back the key says so, and never falls through to the kegs.
        if (own.Where(id => World.Get(id)!.Horn is { Flag: Flag.Own } h && World.Get(h.Captain) != null).ToArray() is { Length: > 0 } led)
        {
            if (!led.Any(id => World.HornReady(World.Get(id)!))) { var h = World.Get(led[0])!.Horn!; No(h.Raised ? "He's lifting it now." : h.Rest > 0 ? $"He needs {MathF.Ceiling(h.Rest):0} more seconds to blow it again." : "He can't blow it right now."); return; }
            if (!Started) Begin(); _acted = true; Give(new(0, OrderKind.Ability, led, View.Ground(_mouse), 0)); Stamp(); return;
        }
        var kind = AbilityBar.Active(own.Select(id => World.Get(id)!.Kind)); if (kind == null) { No("Nobody you selected has an ability."); return; }
        var ids = own.Where(id => World.Get(id)!.Kind == kind).ToArray(); var at = AimedAt(); int friend = 0; // or, for a keg, the enemy to go after
        // A press that cannot do anything says so, instead of sounding like an order that was taken.
        if (kind == UnitKind.Medic && (friend = Patient(ids, at)) == 0) { No("Point at the friend they should stay with."); return; }
        if (kind == UnitKind.Keg && Under(_mouse, 1) is { } prey) friend = prey;
        int free = ids.Count(id => World.Get(id) is { } u && (kind == UnitKind.Harpooner ? u.AbilityLeft <= 0 && !u.Helpless : kind == UnitKind.Keg && u.Fuse <= 0 && !World.OnItsWay(u.Order.Kind))) - (_asked.Tick == World.Tick ? _asked.N : 0);
        if (kind == UnitKind.Harpooner && free <= 0) { No("No hook is ready yet."); return; }
        if (!Started) Begin(); if (Running) _asked = (World.Tick, 1 + (_asked.Tick == World.Tick ? _asked.N : 0));
        _acted = true; Give(new(0, OrderKind.Ability, ids, at, friend)); Stamp(); if (kind == UnitKind.Keg) View.Ping(at, Ui.Bad); else if (friend != 0 && World.Get(friend) is { } f) View.Ping(f.Pos, Models.Healing); Sfx.Answer(kind.Value, true, 1);
        // One press spends one of them, and how many are left matters most while the next one is being aimed.
        if (ids.Length > 1 && free > 0) _note.Say(kind == UnitKind.Keg ? free == 1 ? "The last keg" : $"{free - 1} more to send" : free == 1 ? "The last hook" : $"{free - 1} more ready");
    }
    /// <summary>Presses of the ability key that the battle has not carried out yet. A quick hand fits two of them between two steps.</summary>
    (int Tick, int N) _asked;
    void No(string why) { _hud.Say(why); Sfx.Play("manual", .6f); }

    /// <summary>Pointing at somebody's chest means the spot they stand on, not the ground behind them. Pointing just ahead of them still counts as ahead.</summary>
    V2 AimedAt()
    {
        if (Under(_mouse, 1) is not { } id || View.At(id) is not { } at) return View.Ground(_mouse);
        var foot = View.Cam.UnprojectPosition(at); var head = foot - new Vector2(0, .6f * View.PixelsPerUnit); return View.Ground(_mouse - (Geometry2D.GetClosestPointToSegment(_mouse, foot, head) - foot));
    }

    /// <summary>The friend under the mouse, or else the nearest within a few steps: in a brawl nobody can point exactly.</summary>
    int Patient(int[] medics, V2 at)
    {
        if (Under(_mouse, 0) is { } id && !medics.Contains(id) && World.Get(id) is { } on && World.CanBeMended(on.Kind)) return id;
        int best = 0; float near = 3 * 3; foreach (var f in World.Units) if (f.Team == 0 && World.CanBeMended(f.Kind) && !medics.Contains(f.Id) && V2.DistanceSquared(f.Pos, at) is var d && d < near) { near = d; best = f.Id; } return best;
    }
}

/// <summary>What the ability key would do for the units selected, and whether it can do it now. Shown in the selection panel.</summary>
public static class AbilityBar
{
    static readonly UnitKind[] Order = [UnitKind.Harpooner, UnitKind.Jammer, UnitKind.Medic, UnitKind.Keg];
    /// <summary>In a mixed selection the key belongs to one kind. Kegs come last, so choosing the whole army and pressing it never blows it up.</summary>
    public static UnitKind? Active(IEnumerable<UnitKind> kinds) { var have = kinds.ToHashSet(); foreach (var k in Order) if (have.Contains(k)) return k; return null; }

    /// <summary>Most of these units have a package, and a jammer's field has switched it off.</summary>
    public static bool Off(IReadOnlyCollection<UnitFrame> us) => us.Count > 0 && us.Count(u => u.Jammed && u.Package != null) * 2 >= us.Count;

    public static List<string> Lines(IEnumerable<UnitFrame> selected, UnitKind? only = null)
    {
        var sel = selected.Where(u => u.Team == 0 && (only == null || u.Kind == only)).ToList(); if (sel.Find(u => u.Flag == Flag.Own) is { Flag: Flag.Own } man) return [Horn(man)];
        if (Active(sel.Select(u => u.Kind)) is not { } k) return [];
        var us = sel.Where(u => u.Kind == k).ToList(); string who = RuleText.TypeNames(k), s = Says(k, us); return [us.Count == sel.Count ? s : char.ToUpperInvariant(who[0]) + who[1..] + ": " + char.ToLowerInvariant(s[0]) + s[1..]];
    }
    /// <summary>What the key does for a squad with a captain of its own, and what he is doing now.</summary>
    static string Horn(in UnitFrame u)
    {
        var t = Profile.Tuning; int rest = (int)MathF.Ceiling(u.HornRest);
        return u.Horn > 0 ? "He lifts the horn" : u.Charging > 0 ? $"Charging, {u.Charging:0.0} s left" : u.WornOut > 0 ? $"Worn out. The horn is ready in {rest} s" : rest > 0 ? $"The horn is ready in {rest} s" : $"Blow the horn: charge for {t.ChargeTime:0.#} s, then worn out for {t.WornTime:0.#} s";
    }
    static string Says(UnitKind k, List<UnitFrame> us)
    {
        int ready = us.Count(u => u.AbilityLeft <= 0 && u.HookAim <= 0 && !u.Thrown && !u.Dazed);
        return k switch
        {
            UnitKind.Keg => us.Count == 1 ? "Roll to the mouse and go off there" : $"Send one keg to the mouse, to go off there ({us.Count(u => !World.OnItsWay(u.Order) && u.Fuse <= 0)} left)",
            UnitKind.Harpooner => us.Any(u => u.HookAim > 0) ? $"Throwing{(us.Count == 1 ? "" : ready == 0 ? ", and nobody else is ready" : $", {ready} more ready")}. Move to call it off" : ready == 0 ? $"Hook ready in {MathF.Max(1, MathF.Ceiling(us.Min(u => u.AbilityLeft > 0 ? u.AbilityLeft : 1) * us[0].Rest)):0} s" : us.Count == 1 ? "Throw a hook at the mouse" : $"Throw a hook at the mouse ({ready} ready)",
            UnitKind.Medic => us.All(u => u.Bandages <= 0) ? "Out of bandages. A few come back every second" : $"Stay with the friend nearest the mouse (bandages {us.Average(u => u.Bandages) * 100:0}%)",
            _ => us.Any(u => u.Field > 0) ? "Lower the field" : "Raise the field",
        };
    }
}

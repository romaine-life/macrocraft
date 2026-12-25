using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

public partial class BattleScreen
{
    /// <summary>One key press, aimed at the mouse: no second click, because the timing is the hard part.</summary>
    public void UseAbility()
    {
        if (Replaying || Over) return; var own = OwnKind(); var kind = AbilityBar.Active(own.Select(id => World.Get(id)!.Kind)); if (kind == null) return;
        var ids = own.Where(id => World.Get(id)!.Kind == kind).ToArray(); if (!Started) Begin();
        // A medic needs a friend under the mouse; the others only need a place.
        int friend = kind == UnitKind.Medic ? Under(_mouse, 0) ?? 0 : 0; var at = View.Ground(_mouse);
        _acted = true; Give(new(0, OrderKind.Ability, ids, at, friend)); Stamp(); if (friend != 0 && World.Get(friend) is { } f) View.Ping(f.Pos, Models.Healing); Sfx.Play("order", .5f);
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
        var sel = selected.Where(u => u.Team == 0 && (only == null || u.Kind == only)).ToList(); if (Active(sel.Select(u => u.Kind)) is not { } k) return [];
        var us = sel.Where(u => u.Kind == k).ToList(); string who = RuleText.TypeNames(k), s = Says(k, us); return [us.Count == sel.Count ? s : char.ToUpperInvariant(who[0]) + who[1..] + ": " + char.ToLowerInvariant(s[0]) + s[1..]];
    }
    static string Says(UnitKind k, List<UnitFrame> us)
    {
        int ready = us.Count(u => u.AbilityLeft <= 0);
        return k switch
        {
            UnitKind.Keg => us.Count == 1 ? "Light the fuse" : $"Light all {us.Count} fuses",
            UnitKind.Harpooner => us.Any(u => u.HookAim > 0) ? "Throwing. Move to call it off" : ready == 0 ? $"Hook ready in {MathF.Ceiling(us.Min(u => u.AbilityLeft) * us[0].Rest):0} s" : us.Count == 1 ? "Throw a hook at the mouse" : $"Throw a hook at the mouse ({ready} ready)",
            UnitKind.Medic => "Stay with the friend under the mouse",
            _ => us.Any(u => u.Field > 0) ? "Lower the field" : "Raise the field",
        };
    }
}

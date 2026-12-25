using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

public partial class BattleScreen
{
    /// <summary>One key press, aimed at the mouse: no second click, because the timing is the hard part.</summary>
    public void UseAbility()
    {
        var ids = Own().Where(id => World.Get(id) is { } u && AbilityBar.Has(u.Kind)).ToArray(); if (ids.Length == 0 || Replaying || Over) return; if (!Started) Begin();
        // A medic needs a friend under the mouse; the others only need a place.
        int friend = ids.Any(id => World.Get(id)!.Kind == UnitKind.Medic) ? Under(_mouse, 0) ?? 0 : 0; var at = View.Ground(_mouse);
        World.Issue(new(0, OrderKind.Ability, ids, at, friend)); if (friend != 0 && World.Get(friend) is { } f) View.Ping(f.Pos, Models.Healing); Sfx.Play("order", .5f);
    }
}

/// <summary>What the ability key does for the units selected, and how many can do it now.</summary>
public partial class AbilityBar : PanelContainer
{
    public static bool Has(UnitKind k) => k is UnitKind.Keg or UnitKind.Harpooner or UnitKind.Medic or UnitKind.Jammer;
    readonly BattleScreen _b; readonly VBoxContainer _rows = new(); string _shown = "";
    public AbilityBar(BattleScreen b) { _b = b; MouseFilter = MouseFilterEnum.Ignore; Theme = Ui.Theme; AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel with { A = .88f }, 9, 5, Ui.Line)); AddChild(_rows); _rows.AddThemeConstantOverride("separation", 0); Visible = false; }
    public override void _Ready() { SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom); GrowHorizontal = GrowDirection.Both; GrowVertical = GrowDirection.Begin; OffsetBottom = OffsetTop = -92; }
    public override void _Process(double dt)
    {
        var us = _b.Replaying || _b.Over ? [] : _b.Now.Units.Where(u => u.Team == 0 && Has(u.Kind) && _b.Sel.Contains(u.Id)).GroupBy(u => u.Kind).Select(g => Says(g.Key, g.ToList())).ToList(); Visible = us.Count > 0; string all = string.Join("\n", us); if (all == _shown) return; _shown = all;
        _rows.Clear(); foreach (var s in us) _rows.AddChild(new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }.With(Ui.Label("F", 22, Ui.Accent), Ui.Label(s, 17))); ResetSize();
    }
    static string Says(UnitKind k, List<UnitFrame> us)
    {
        int ready = us.Count(u => u.AbilityLeft <= 0);
        return k switch
        {
            UnitKind.Keg => us.Count == 1 ? "Light the fuse" : $"Light all {us.Count} fuses",
            UnitKind.Harpooner => ready == 0 ? $"Hook ready in {us.Min(u => u.AbilityLeft) * us[0].Rest:0} s" : us.Any(u => u.HookAim > 0) ? "Throwing. Move to call it off" : us.Count == 1 ? "Throw a hook at the mouse" : $"Throw a hook at the mouse ({ready} ready)",
            UnitKind.Medic => "Stay with the friend under the mouse",
            _ => us.Any(u => u.Field > 0) ? "Lower the field" : "Raise the field",
        };
    }
}

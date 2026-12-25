using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

// A fight has one key for what it lends. If it lends two packages, the other one is a click away, on a small tile under that key.
public partial class BattleScreen
{
    /// <summary>What this fight lends that is on no key.</summary>
    public List<Package> Spare = new();

    /// <summary>Puts on the keys what belongs there now. A package that has not changed stays the very one the units are on.</summary>
    void DealKeys()
    {
        // The small tile and the fourth key can change places, so each is looked for in the other as well.
        var d = Profile.Keyed(Sc); var (keys, was) = (Slots, Spare); Slots = d.Keys.Select((p, i) => Same(p, [keys[i], .. was])).ToArray(); Spare = d.Spare.Select(p => Same(p, [.. was, keys[HomeKeys.Lent]])!).ToList();
        if (World == null && Sc.FullBase) Sc.Suited = Profile.Suited(Sc, [.. Slots.OfType<Package>(), .. Spare]);
        static Package? Same(Package? now, Package?[] had) => now?.ToJson() is not { } json ? null : had.FirstOrDefault(h => h?.ToJson() == json) ?? now.Clone();
    }
    /// <summary>Which of the four keys a package is on, or a place after them if it is a click away, or -1. For finding it again in the next try.</summary>
    public int PlaceOf(Package p) => SlotOf(p) is var i and >= 0 ? i : Spare.FindIndex(x => x.Name == p.Name) is var j and >= 0 ? HomeKeys.Count + j : -1;
    /// <summary>The package in one of those places, and giving it to whoever is selected. Below zero is no package.</summary>
    public Package? At(int place) => place < 0 ? null : place < HomeKeys.Count ? Slots[place] : Spare.ElementAtOrDefault(place - HomeKeys.Count);
    public void UseAt(int place) { if (place >= HomeKeys.Count) UseSpare(Spare[place - HomeKeys.Count], false); else UsePackage(place); }
    /// <summary>With more than one left over, the one that suits whoever is selected.</summary>
    public Package SpareFor(List<UnitFrame> sel) => Spare.Count == 1 || sel.Count == 0 ? Spare[0] : Spare.MaxBy(p => (LabFight.Fit(p, sel[0].Kind), -Spare.IndexOf(p)))!;

    /// <summary>Gives it to whoever is selected, just as a key would.</summary>
    public void UseSpare(Package p, bool queue)
    {
        if (Replaying || Over || Waits()) return; var ids = OwnKind(); if (ids.Length == 0) { if (Own().Length == 0) Nobody(); else _hud.Say("Packages are for soldiers. Give one to a barracks and its new soldiers start with it.", 3); return; }
        _acted = true; bool waits = queue && ids.Any(id => World.Get(id)!.Order.Kind != OrderKind.Idle); Give(new(0, OrderKind.Idle, ids, Queue: queue, SetsPackage: true, Package: p)); if (waits) Sfx.Play("order", .6f); else { Stamp(); Call(p, ids, null); }
    }
    /// <summary>Before the fight: it goes on the key, and what was there is a click away instead. Every squad keeps the package it has.</summary>
    public void SwapSpare(Package p) { Profile.SetSlot(Sc, HomeKeys.Lent, p); DealKeys(); Sfx.Play("click"); }
}

public partial class CommandCard
{
    /// <summary>How much of the fourth key's tile the small one takes.</summary>
    const float Small = 34;
    void SpareTile(Rect2 r, List<UnitFrame> sel)
    {
        var p = B.SpareFor(sel); bool on = sel.Count > 0 && sel.TrueForAll(u => u.Package?.Name == p.Name), ready = B.Sc.CanEdit && !B.Started; string cap = Keys.Map.Cap("package" + (HomeKeys.Lent + 1)); Cell(r, on); if (on) DrawRect(r.Grow(-1), Ui.Accent, false, 1);
        int size = Grid.Small; while (size > 13 && Wide(p.Name, size) > r.Size.X - 18) size--; Text(r.Position + new Vector2(10, 21), p.Name, size, on || Over(r) ? Colors.White : Grid.Soft, r.Size.X - 18); Glow(r, "spare");
        Spots.Add((r, b => { B.Touch("spare"); if (b.ButtonIndex == MouseButton.Right && ready) B.SwapSpare(p); else B.UseSpare(p, b.ShiftPressed); }, !Over(r) ? null : new(p.Name, $"{p.Note}\n{(ready ? $"Click to give it, right-click to have it on {cap}." : "Click to give it to whoever is selected.")}", "", p)));
    }
}

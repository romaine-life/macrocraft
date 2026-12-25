using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

// A fight has one key for what it lends. If it lends two packages they share that key, each on half a tile: a press gives the upper one, and another press the lower.
public partial class BattleScreen
{
    /// <summary>What this fight lends that has no key of its own. The fourth key gives it on a second press.</summary>
    public List<Package> Spare = new();

    /// <summary>Puts on the keys what belongs there now. A package that has not changed stays the very one the units are on.</summary>
    void DealKeys()
    {
        // The small tile and the fourth key can change places, so each is looked for in the other as well.
        var d = Profile.Keyed(Sc); var (keys, was) = (Slots, Spare); Slots = d.Keys.Select((p, i) => Same(p, [keys[i], .. was])).ToArray(); Spare = d.Spare.Select(p => Same(p, [.. was, keys[HomeKeys.Lent]])!).ToList();
        if (World == null && Sc.FullBase) Sc.Suited = Profile.Suited(Sc, [.. Slots.OfType<Package>(), .. Spare]);
        static Package? Same(Package? now, Package?[] had) => now?.ToJson() is not { } json ? null : had.FirstOrDefault(h => h?.ToJson() == json) ?? now.Clone();
    }
    /// <summary>Which of the four keys a package is on, or a place after them if it shares the fourth, or -1. For finding it again in the next try.</summary>
    public int PlaceOf(Package p) => SlotOf(p) is var i and >= 0 ? i : Spare.FindIndex(x => x.Name == p.Name) is var j and >= 0 ? HomeKeys.Count + j : -1;
    /// <summary>The package in one of those places, and giving it to whoever is selected. Below zero is no package.</summary>
    public Package? At(int place) => place < 0 ? null : place < HomeKeys.Count ? Slots[place] : Spare.ElementAtOrDefault(place - HomeKeys.Count);
    public void UseAt(int place) { if (place >= HomeKeys.Count) UseSpare(Spare[place - HomeKeys.Count], false); else UsePackage(place); }
    /// <summary>With more than one left over, the one that suits whoever is selected.</summary>
    public Package SpareFor(List<UnitFrame> sel) => Spare.Count == 1 || sel.Count == 0 ? Spare[0] : Spare.MaxBy(p => (LabFight.Fit(p, sel[0].Kind), -Spare.IndexOf(p)))!;

    /// <summary>How to get this package from the keyboard, as short as it fits on a tile. Nothing for one that is on no key.</summary>
    public string KeyFor(Package? p) => p == null ? Keys.Map.Cap("manual") : SlotOf(p) is var i and >= 0 ? Keys.Map.Cap("package" + (i + 1)) : Spare.Exists(x => x.Name == p.Name) ? Keys.Map.Cap("package" + (HomeKeys.Lent + 1)) + " again" : "";

    readonly SharedKey _shared = new();
    /// <summary>What this press of a package key means if it is not what is on the upper tile. Pressed in a pause, or with nobody who could take it, it means nothing.</summary>
    Package? OtherOn(int slot, bool queue)
    {
        if (slot != HomeKeys.Lent || Spare.Count == 0 || Replaying || Over || Frozen) return null; var ids = OwnKind(); if (ids.Length == 0) return null;
        var p = _shared.Press(Clock, ids, Slots[slot], SpareFor(Now.Units.Where(u => ids.Contains(u.Id)).ToList()), queue ? RunsInTheEnd : Runs); return ReferenceEquals(p, Slots[slot]) ? null : p;
    }
    /// <summary>The package a unit will be on once every order that waits is done.</summary>
    Package? RunsInTheEnd(int unit) => World.Get(unit)?.Queue.FindLast(o => o.Kind == OrderKind.Swap) is { Kind: OrderKind.Swap } last ? last.Package : Runs(unit);
    /// <summary>The next press of the key gives the lower one.</summary>
    public bool SpareIsNext(List<UnitFrame> sel, Package lower) => SharedKey.Next(sel.ConvertAll(u => u.Id), Slots[HomeKeys.Lent], lower, Runs) == lower;
    void TouchSpare(string key) { _touched.Remove(key); Touch("spare"); }

    /// <summary>Gives it to whoever is selected, just as a key would.</summary>
    public void UseSpare(Package p, bool queue) => UsePackage(HomeKeys.Lent, queue, null, p);
    /// <summary>Before the fight: the two change places, so that this one takes one press and the other two. Every squad keeps the package it has.</summary>
    public void SwapSpare(Package p) { Profile.SetSlot(Sc, HomeKeys.Lent, p); DealKeys(); Sfx.Play("click"); }
}

public partial class CommandCard
{
    /// <summary>Two packages on one key: each gets half of its tile.</summary>
    const float Half = 50;
    void SpareTile(Rect2 r, List<UnitFrame> sel, string id)
    {
        var p = B.SpareFor(sel); int using_ = sel.Count(u => u.Package?.Name == p.Name); bool on = sel.Count > 0 && using_ == sel.Count, ready = B.Sc.CanEdit && !B.Started, held = B.Lent(id, p); string cap = Keys.Map.Cap(id); var upper = B.Slots[HomeKeys.Lent]; var tint = BattleScreen.SlotTint(HomeKeys.Lent);
        Cell(r, on); if (on) DrawRect(r.Grow(-1), Ui.Accent, false, 1); float w = Text(r.Position + new Vector2(10, 20), held ? "held" : upper == null ? cap : $"{cap} again", Grid.Small, held ? Ui.Accent : tint with { A = B.SpareIsNext(sel, p) ? 1 : .75f });
        float flag = PackageFlag.Size(20).X; if (10 + w + 6 + flag <= r.Size.X - 6) PackageFlag.Draw(this, r.Position + new Vector2(r.Size.X - 8 - flag, 5), PackageFlag.Sign(p), 20, tint);
        Named(r, p.Name, on ? Colors.White : Ui.Text); if (using_ > 0) DrawRect(new(r.Position + new Vector2(0, r.Size.Y - 4), new(r.Size.X * using_ / sel.Count, 4)), tint); Glow(r, "spare"); Asked(r, p, on);
        Spots.Add((r, b => { B.Touch("spare"); if (b.ButtonIndex == MouseButton.Right && ready) B.SwapSpare(p); else B.UseSpare(p, b.ShiftPressed); }, !Over(r) ? null : new(p.Name, p.Note + (upper == null ? "" : $"\n{cap} gives {upper.Name}. Press {cap} again for this one, and once more to go back. Quick presses in a row count as one.") + (ready && upper != null ? " Right-click to have them change places." : ""), cap, p)));
    }
    /// <summary>The name along the bottom of half a tile, on one line.</summary>
    void Named(Rect2 r, string name, Color c) { int size = 17; while (size > 13 && Wide(name, size) > r.Size.X - 14) size--; Text(r.Position + new Vector2(10, r.Size.Y - 9), name, size, c, r.Size.X - 13); }
    /// <summary>While the clock waits for one key: which it may be, and which have been tried.</summary>
    void Asked(Rect2 r, Package? p, bool on)
    {
        if (!B.Asks) return; if (!B.HasTried(p)) { if (!on) DrawRect(r, Ui.Accent with { A = .35f + .65f * Options.Beat(.006f) }, false, 2); return; }
        DrawRect(r.Grow(-1), Ui.Panel with { A = .7f }); Text(r.Position + new Vector2(10, r.Size.Y < 90 ? 20 : 60), "Tried", Grid.Small, Ui.Text, -1);
    }
}

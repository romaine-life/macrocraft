using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>What a captain waits for, in one sentence over his head: when he or one of his men is pointed at or selected, and by itself while his horn is up.</summary>
public partial class FlagWords : Control
{
    readonly IStage _b; readonly float _top, _foot; readonly int _size; readonly Dictionary<int, (int Tick, bool Up)> _was = new(); readonly Dictionary<int, int> _lowered = new(), _changed = new();
    /// <param name="top">How much of the screen above and below belongs to panels.</param>
    public FlagWords(IStage b, float top = 80, float foot = 270, int size = 18) { _b = b; _top = top; _foot = foot; _size = size; MouseFilter = MouseFilterEnum.Ignore; this.Full(); }
    static Font Font => Ui.Theme.DefaultFont ?? ThemeDB.FallbackFont;
    int _drawn = -1; bool _shown;
    /// <summary>Where its words stand now, so that others keep clear of them.</summary>
    public readonly List<Rect2> Plates = new();

    /// <summary>One line about this unit's captain.</summary>
    public static string Of(UnitFrame u) => u.Flag == Flag.None ? "" : (u.Captain ? "Captain. " : "Follows a captain. ") + Flags.Says(u.Flag, u.Team == 0);
    /// <summary>For whoever wonders why a rule did nothing about a captain.</summary>
    public static string? Note(Frame f, UnitFrame u, Tuning t)
    {
        if (u.Flag != Flag.None) return Of(u); if (u.Team != 0) return null; float reach = t.HornReach + 5;
        foreach (var h in f.Horns) if (h.Team != u.Team) foreach (var m in f.Units) if (m.Leader == h.Captain && V2.Distance(m.Pos, u.Pos) < reach) return "Their captain's flag and his horn are for you to watch. No rule can see them."; return null;
    }

    public override void _Process(double dt)
    {
        if (_b.Now is not { } f || f.Horns.Length == 0 && !_shown) return; if (f.Tick == _drawn && _b.Pointed == 0 && !_shown) return; _drawn = f.Tick; Lowered(f); QueueRedraw();
    }

    /// <summary>A horn that comes down without a charge: somebody changed their stance in time, and should be told that it worked.</summary>
    void Lowered(Frame f)
    {
        foreach (var h in f.Horns)
        {
            bool up = h.Raise > 0; if (_was.TryGetValue(h.Captain, out var was) && was.Up && !up && h.Charge <= 0 && f.Tick - was.Tick is > 0 and < 10) _lowered[h.Captain] = f.Tick; _was[h.Captain] = (f.Tick, up);
        }
    }

    public override void _Draw()
    {
        _shown = false; Plates.Clear(); if (_b.Now is not { Horns.Length: > 0 } f) return; int under = _b.Pointed; var hover = under == 0 ? default : f.Units.FirstOrDefault(u => u.Id == under);
        foreach (var h in f.Horns)
        {
            int at = Array.FindIndex(f.Units, u => u.Id == h.Captain); if (at < 0 || !(_b.View.ShowsAll || f.Seen[at])) continue; bool asked = hover.Leader == h.Captain; if (!asked) foreach (var u in f.Units) if (u.Leader == h.Captain && (u.Captain && h.Flag != Flag.Own || u.Team == 1) && _b.Chosen(u.Id)) { asked = true; break; }
            bool down = _lowered.TryGetValue(h.Captain, out int since) && f.Tick - since is >= 0 and < 45, up = h.Raise > 0, off = h.Charge > 0 && h.Charged < 1.2f; if (h.Flag == Flag.Own) down = up = off = false; /* You gave the word, so you know. */ if (h.Turning > 0) _changed[h.Captain] = f.Tick; bool other = _changed.TryGetValue(h.Captain, out int turned) && f.Tick - turned is >= 0 and < 60; if (!asked && !down && !up && !off && !other) continue;
            string says = h.Turning > 0 ? "He changes his flag." : down ? "He lowers his horn." : Flags.Says(h.Flag, h.Team == 0); _shown = true;
            if (_b.View.FlagAt(h.Captain) is { } flag && new Rect2(Vector2.Zero, Size).Intersects(flag)) Plate(flag, true, h.Team == 1, says, up || off || other);
            // He is out of the picture, so the man the player asked about answers for him.
            else if (asked && hover.Id != 0 && _b.View.At(hover.Id) is { } p) Plate(new(_b.View.Cam.UnprojectPosition(p + new Vector3(0, 1.7f, 0)), Vector2.One), false, h.Team == 1, says, up || off || other);
        }
    }

    /// <summary>Beside the flag, on whichever side has room, and never on top of it. Without a flag to stand by, over the man.</summary>
    void Plate(Rect2 by, bool beside, bool theirs, string says, bool loud)
    {
        float tall = _size + 12, w = Font.GetStringSize(says, HorizontalAlignment.Left, -1, _size).X + 24; var safe = new Rect2(14, _top, Size.X - 28, Size.Y - _top - _foot); if (!safe.Grow(60).Intersects(by)) return; var mid = by.GetCenter();
        Rect2 At(float x, float y) => new(Math.Clamp(x, safe.Position.X, Math.Max(safe.Position.X, safe.End.X - w)), Math.Clamp(y, safe.Position.Y, Math.Max(safe.Position.Y, safe.End.Y - tall)), w, tall);
        var spots = new List<Rect2>(); if (beside) { spots.Add(At(by.Position.X - w - 14, mid.Y - tall / 2)); spots.Add(At(by.End.X + 14, mid.Y - tall / 2)); } spots.Add(At(mid.X - w / 2, by.Position.Y - tall - 8));
        int k = spots.FindIndex(r => !r.Grow(4).Intersects(by) && !Plates.Any(p => p.Grow(3).Intersects(r))); var box = spots[k < 0 ? ^1 : k]; if (k < 0) while (Plates.Any(p => p.Grow(3).Intersects(box)) && box.End.Y < safe.End.Y) box.Position += new Vector2(0, tall + 4); Plates.Add(box);
        var tint = loud ? Ui.Accent : theirs ? Ui.Theirs : Ui.Mine; DrawRect(box, Ui.Panel with { A = .94f }); DrawRect(box, tint, false, loud ? 2 : 1.5f);
        // A small arrow towards whoever it is about.
        float x = Math.Clamp(mid.X, box.Position.X + 10, box.End.X - 10), y = Math.Clamp(mid.Y, box.Position.Y + 8, box.End.Y - 8); DrawColoredPolygon(box.End.X < by.Position.X ? [new(box.End.X, y - 6), new(box.End.X + 8, y), new(box.End.X, y + 6)] : box.Position.X > by.End.X ? [new(box.Position.X, y + 6), new(box.Position.X - 8, y), new(box.Position.X, y - 6)] : [new(x - 6, box.End.Y), new(x + 6, box.End.Y), new(x, box.End.Y + 7)], tint);
        DrawString(Font, box.Position + new Vector2(12, tall - 9), says, HorizontalAlignment.Left, -1, _size, loud ? Ui.Accent : Ui.Text);
    }
}

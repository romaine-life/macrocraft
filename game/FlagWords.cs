using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>What a captain waits for, in one sentence over his head: when he or one of his men is pointed at or selected, and by itself while his horn is up.</summary>
public partial class FlagWords : Control
{
    readonly BattleScreen _b; readonly Dictionary<int, (int Tick, bool Up)> _was = new(); readonly Dictionary<int, int> _lowered = new(), _changed = new();
    public FlagWords(BattleScreen b) { _b = b; MouseFilter = MouseFilterEnum.Ignore; this.Full(); }
    static Font Font => Ui.Theme.DefaultFont ?? ThemeDB.FallbackFont;
    int _drawn = -1; bool _shown;

    /// <summary>One line about this unit's captain.</summary>
    public static string Of(UnitFrame u) => u.Flag == Flag.None ? "" : (u.Captain ? "Captain. " : "Follows a captain. ") + Flags.Says(u.Flag, u.Team == 0);
    /// <summary>For whoever wonders why a rule did nothing about a captain.</summary>
    public static string? Note(BattleScreen b, UnitFrame u)
    {
        if (u.Flag != Flag.None) return Of(u); if (u.Team != 0) return null; float reach = b.World.T.HornReach + 5;
        foreach (var h in b.Now.Horns) if (h.Team != u.Team) foreach (var m in b.Now.Units) if (m.Leader == h.Captain && V2.Distance(m.Pos, u.Pos) < reach) return "Their captain's flag and his horn are for you to watch. No rule can see them."; return null;
    }

    public override void _Process(double dt)
    {
        var f = _b.Now; if (f.Horns.Length == 0 && !_shown) return; if (f.Tick == _drawn && _b.Hovered == 0 && !_shown) return; _drawn = f.Tick; Lowered(f); QueueRedraw();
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
        var f = _b.Now; _shown = false; if (f.Horns.Length == 0) return; var hover = f.Units.FirstOrDefault(u => u.Id == _b.Hovered && _b.Hovered != 0);
        foreach (var h in f.Horns)
        {
            int at = Array.FindIndex(f.Units, u => u.Id == h.Captain); if (at < 0 || !(_b.View.ShowsAll || f.Seen[at])) continue; bool asked = hover.Leader == h.Captain; if (!asked) foreach (var u in f.Units) if (u.Leader == h.Captain && _b.Sel.Contains(u.Id) && (u.Captain && h.Flag != Flag.Own || u.Team == 1)) { asked = true; break; }
            bool down = _lowered.TryGetValue(h.Captain, out int since) && f.Tick - since is >= 0 and < 45, up = h.Raise > 0, off = h.Charge > _b.World.T.ChargeTime - 1.2f; if (h.Flag == Flag.Own) down = up = off = false; /* You gave the word, so you know. */ if (h.Turning > 0) _changed[h.Captain] = f.Tick; bool other = _changed.TryGetValue(h.Captain, out int turned) && f.Tick - turned is >= 0 and < 60; if (!asked && !down && !up && !off && !other) continue;
            var over = f.Units[at]; if (!_b.OnScreen(over.Pos) && asked && hover.Id != 0) over = hover; if (_b.View.At(over.Id) is not { } p) continue;
            // Above the flag, and above the sign that stands over it while the horn is up.
            Plate(_b.View.Cam.UnprojectPosition(p + new Vector3(0, over.Id != h.Captain ? 1.7f : up || down || off || other ? 5.7f : 4.8f, 0)), h.Team == 1, h.Turning > 0 ? "He changes his flag." : down ? "He lowers his horn." : Flags.Says(h.Flag, h.Team == 0), up || off || other); _shown = true;
        }
    }

    void Plate(Vector2 at, bool theirs, string says, bool loud)
    {
        const int size = 18; float w = Font.GetStringSize(says, HorizontalAlignment.Left, -1, size).X + 24; var safe = new Rect2(14, 80, Size.X - 28, Size.Y - 80 - 270); if (!safe.Grow(60).HasPoint(at)) return;
        var box = new Rect2(Math.Clamp(at.X - w / 2, safe.Position.X, safe.End.X - w), Math.Clamp(at.Y - 30, safe.Position.Y, safe.End.Y - 30), w, 30); var tint = loud ? Ui.Accent : theirs ? Ui.Theirs : Ui.Mine;
        DrawRect(box, Ui.Panel with { A = .94f }); DrawRect(box, tint, false, loud ? 2 : 1.5f); float foot = Math.Clamp(at.X, box.Position.X + 10, box.End.X - 10); DrawColoredPolygon([new(foot - 6, box.End.Y), new(foot + 6, box.End.Y), new(foot, box.End.Y + 7)], tint);
        DrawString(Font, box.Position + new Vector2(12, 21), says, HorizontalAlignment.Left, -1, size, loud ? Ui.Accent : Ui.Text);
    }
}

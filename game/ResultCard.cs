using Godot;
namespace Macrocraft.Game;

/// <summary>
/// The result of a fight. It stands at the right side of the table, so whoever is left stays in the picture beside it, and it slides in once the last blow has been seen.
/// Every kind of fight puts its own words in it.
/// </summary>
public partial class ResultCard : Control
{
    /// <summary>How wide the words are.</summary>
    public const float Wide = 500;
    const float Top = 58; readonly BattleScreen _b; readonly PanelContainer _box; float _in, _y = -1;
    public ResultCard(BattleScreen b, PanelContainer box)
    {
        _b = b; _box = box; MouseFilter = MouseFilterEnum.Ignore; Theme = Ui.Theme; box.Position = new(9999, 0); AddChild(box);
        // New words get their size after this frame's _Process, and right after that they are drawn.
        box.Resized += () => { if (_in > 0) _Process(0); };
    }
    public static ResultCard Of(BattleScreen b, Control words) { var box = new PanelContainer(); box.AddThemeStyleboxOverride("panel", Skin.Plate(22)); return new(b, box.With(words)); }

    /// <summary>The middle of the table left free beside the card.</summary>
    public static Vector2 Free(Vector2 screen) => new((screen.X - Wide - 50 - Grid.Edge) / 2, Top + (screen.Y - Top) * .5f);

    public override void _Ready() => this.Full();
    public override void _Process(double d)
    {
        // Laid out beside the screen while it waits, so it is whole when it comes. It shrinks a little rather than run over the edge of a small screen.
        var v = Size; var z = _box.GetCombinedMinimumSize(); if (_box.Size != z) _box.Size = z; float room = v.Y - Top - Grid.Edge, s = Math.Min(1, room / Math.Max(1, z.Y)), dt = (float)Math.Min(d, .05); _box.Scale = new(s, s);
        _in = !_b.Told ? 0 : _b.Hurried ? 1 : Math.Min(1, _in + dt / .34f); float to = Top + (room - z.Y * s) / 2; _y = _in <= 0 || _y < 0 ? to : Mathf.Lerp(_y, to, 1 - MathF.Exp(-dt * 12)); _y = Math.Min(_y, Top + room - z.Y * s); // Words that come in late make it longer, and its keys stay on the screen.
        float k = 1 - _in; k *= k * k; _box.Position = new(MathF.Round(v.X - Grid.Edge - z.X * s + k * (z.X * s + Grid.Edge + 6)), MathF.Round(_y));
    }

    /// <summary>What Enter does, large, and everything else in a row under it, or in two when there is no room.</summary>
    public static Control Buttons(string? enter, Action? go, params Button?[] rest)
    {
        var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 9); if (enter != null) { var b = MenuParts.Go(go!, 0, 62, () => (enter, "Enter", true, 0), 32); b.SetMeta("says", enter); v.AddChild(b.Fill()); }
        var row = new HFlowContainer(); row.AddThemeConstantOverride("h_separation", 8); row.AddThemeConstantOverride("v_separation", 8); foreach (var b in rest) if (b != null) row.AddChild(b.Fill()); return v.With(row);
    }
}

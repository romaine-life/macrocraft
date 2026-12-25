using Godot;
namespace Macrocraft.Game;

/// <summary>What a button says when the mouse or the keyboard rests on it, on the same steel plate as the tips in a fight. It waits a moment; once one has shown, the next comes at once.</summary>
public partial class PageTips : CanvasLayer
{
    const float Wait = .35f, Most = 440, Pad = 14; const int Size = 17; readonly Plate _plate = new(); Control? _on; string _text = ""; float _for, _warm, _from; bool _done;
    public override void _Ready() { Layer = 121; ProcessMode = ProcessModeEnum.Always; AddChild(_plate); }
    // Once it has been pressed there is nothing more to explain.
    public override void _Input(InputEvent e) { if (e is InputEventMouseButton { Pressed: true } or InputEventKey { Pressed: true }) { _done = true; _plate.Visible = false; } }

    /// <summary>The nearest thing upwards that has something to say.</summary>
    static (Control C, string Says)? Under(Control? c, Vector2 mouse) { for (; c != null; c = c.GetParent() as Control) { if (c.GetTooltip(c.GetGlobalTransform().AffineInverse() * mouse) is { Length: > 0 } s) return (c, s); if (c.MouseFilter == Control.MouseFilterEnum.Stop) return null; } return null; }

    public override void _Process(double d)
    {
        var view = GetViewport(); var mouse = Main.Auto == null || AutoPlay.Real ? view.GetMousePosition() : AutoPlay.Mouse; bool keys = KeyWalk.At != null; var now = Under(KeyWalk.At ?? view.GuiGetHoveredControl(), mouse);
        if (now is not { } n) { _on = null; _done = false; _for = 0; _warm -= (float)d; _plate.Visible = false; return; }
        if (_on != n.C) { _on = n.C; _done = false; if (_warm <= 0) _for = 0; } if (_done && !keys) return; _for += (float)d; if (_for < Wait && _warm <= 0) return; _warm = .4f;
        var r = n.C.GetGlobalRect(); if (_plate.Visible && _text == n.Says && (keys || r.Size.X <= 420 || MathF.Abs(mouse.X - _from) < 4)) return; _from = mouse.X; _text = n.Says; _plate.Say(_text, Most, Size, Pad); var all = _plate.GetViewportRect().Size;
        // Close by, but never over what it is about. Something large is explained where the mouse is.
        float x = r.Size.X > 420 && !keys ? mouse.X - 24 : r.Position.X, y = r.Size.Y > 110 && !keys ? mouse.Y + 26 : r.End.Y + 8; if (y + _plate.Size.Y > all.Y - 8) y = (r.Size.Y > 110 && !keys ? mouse.Y - 14 : r.Position.Y - 8) - _plate.Size.Y;
        _plate.Position = new(Math.Clamp(x, 8, MathF.Max(8, all.X - _plate.Size.X - 8)), MathF.Max(8, y)); _plate.Visible = true;
    }

    sealed partial class Plate : Control
    {
        readonly List<string> _lines = new(); int _size; float _pad; public Plate() { MouseFilter = MouseFilterEnum.Ignore; Visible = false; Theme = Ui.Theme; } static Font Face => ThemeDB.FallbackFont;
        public void Say(string s, float most, int size, float pad)
        {
            _lines.Clear(); (_size, _pad) = (size, pad); float room = most - pad * 2, wide = 0; foreach (var part in s.Split('\n')) { string line = ""; foreach (var word in part.Split(' ')) { string next = line == "" ? word : line + " " + word; if (line != "" && MenuParts.Width(Face, next, size) > room) { _lines.Add(line); line = word; } else line = next; } _lines.Add(line); }
            foreach (var l in _lines) wide = MathF.Max(wide, MenuParts.Width(Face, l, size)); Size = new(wide + pad * 2, _lines.Count * 23 + pad + 5); QueueRedraw();
        }
        public override void _Draw() { DrawStyleBox(Ui.Theme.GetStylebox("panel", "PanelContainer"), new(Vector2.Zero, Size)); for (int i = 0; i < _lines.Count; i++) DrawString(Face, new(_pad, 26 + i * 23), _lines[i], HorizontalAlignment.Left, -1, _size, Ui.Text); }
    }
}

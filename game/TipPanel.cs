using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>What the tile under the mouse does, always in the same place: just above the panel it belongs to. It waits a moment, so sweeping across the tiles shows nothing.</summary>
public partial class TipPanel : Drawn
{
    const float Wait = .28f, Line = 23; readonly Drawn[] _over; Tip? _tip; Rect2 _spot; Drawn? _from; float _for, _warm; readonly List<(string Text, int Size, Color Tint, float In, float Down)> _lines = new();
    public TipPanel(BattleScreen b, params Drawn[] over) : base(b) { _over = over; MouseFilter = MouseFilterEnum.Ignore; Visible = false; ZIndex = 1; /* In front of the briefing, which reaches down to the card. */ }
    /// <summary>The package whose tip is up, if it is one.</summary>
    public Package? Reading => Visible ? _tip?.Rules : null;

    public void Tick(float dt)
    {
        (Tip T, Rect2 R)? now = null; foreach (var d in _over.Concat(BasePanel.Now?.Tiles ?? [])) if (d.Resting is { } r) { now = r; _from = d; }
        if (now is not { } n || Input.IsMouseButtonPressed(MouseButton.Left)) { _for = 0; _warm -= dt; Visible = false; if (now == null) _tip = null; return; }
        // Once one tip is up, the next tile's comes at once.
        if (n.R.Position != _spot.Position) { _spot = n.R; if (_warm <= 0) _for = 0; } _for += dt; if (_for < Wait && _warm <= 0) return; _warm = .5f; if (_tip != n.T || !Visible) { _tip = n.T; Lay(); } Visible = true;
    }

    void Lay()
    {
        var t = _tip!; bool card = _from is CommandCard or BaseCard; float wide = card ? Grid.CardWide : 460, room = wide - 28; _lines.Clear(); void Put(string s, int size, Color c, float into = 0, float gap = 0) { foreach (string one in Lines(s, size, room - into)) { _lines.Add((one, size, c, into, Line + gap)); gap = 0; } }
        foreach (string s in t.Body.Split('\n')) if (s != "") Put(s, 17, Ui.Text);
        if (t.Rules is { } p) foreach (var part in Enum.GetValues<Part>())
        {
            if (part == Part.LeftAlone && p.AloneLikeAttack) { Put(RuleGuide.PartTitle(part), 16, B.Tint(p), 0, 6); Put(RuleText.DescribeAlone(p), 16, Grid.Soft, 12); continue; }
            if (p[part].All(r => !r.On)) continue; Put(RuleGuide.PartTitle(part), 16, B.Tint(p), 0, 6); bool first = true;
            foreach (var r in p[part]) if (r.On) { string s = RuleText.Describe(r); if (!r.IsAim && first && s.StartsWith("Otherwise, ")) s = "Always " + s[11..]; first &= r.IsAim; Put(s, 16, Grid.Soft, 12); }
        }
        float high = 40 + _lines.Sum(l => l.Down) + 10, top = _from!.GlobalPosition.Y - Grid.Rail - (_from is SelectionPanel or BaseInfo ? Grid.TabTall + Grid.Gap : 0);
        Size = new(wide, high); GlobalPosition = new(card ? _from.GlobalPosition.X : Math.Clamp(_spot.Position.X, Grid.Edge, GetViewportRect().Size.X - wide - Grid.Edge), top - high);
    }

    public override void _Draw()
    {
        if (_tip is not { } t) return; var tint = t.Rules != null ? B.Tint(t.Rules) : Colors.White; Back(new(Vector2.Zero, Size)); if (t.Rules != null) DrawRect(new(0, 0, 3, Size.Y), tint);
        Text(new(14, 30), t.Title, 20, tint); if (t.Key != "") Text(new(Size.X - 14, 30), t.Key, 20, Ui.Accent, -1, HorizontalAlignment.Right); float y = 34; foreach (var (s, size, c, into, down) in _lines) { y += down; Text(new(14 + into, y), s, size, c); }
    }
}

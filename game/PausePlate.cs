using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// Stays up for as long as the clock of a fight stands still, and says whose turn it is. There are two kinds of standing still, and nobody may take one for the other.
/// A pause is grey as steel and takes no order at all: whatever is pressed, the plate jumps. When the clock waits for the player, after taking over, the plate is amber and every order counts.
/// </summary>
public partial class PausePlate : Drawn
{
    /// <summary>Under the balance of strength, the waves and the line that says what the fight is about.</summary>
    public const float Top = 118, Tall = 54; const float Hop = .42f;
    static readonly Color Steel = new("33414d"), Edge = new("a9b8c4");
    readonly BriefPanel _brief; float _jump;
    public PausePlate(BattleScreen b, BriefPanel brief) : base(b) { _brief = brief; SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide); OffsetTop = Top; OffsetBottom = Top + 130; MouseFilter = MouseFilterEnum.Ignore; }
    protected override bool EveryFrame => _jump > 0;
    public override void _Process(double d) { bool moves = _jump > 0; _jump = B.Frozen ? Math.Max(0, _jump - (float)d) : 0; if (moves && _jump <= 0) QueueRedraw(); base._Process(d); }

    /// <summary>Somebody has tried to give an order in the pause.</summary>
    public void Jump() { _jump = Hop; QueueRedraw(); }

    public override void _Draw() { if (B.Frozen) Shut(); else if (B.Planning && !B.Over && !B.Replaying) Open(); }

    /// <summary>In the middle, but clear of the words of the briefing, which come back in a pause and reach far in when the letters are large.</summary>
    float Left(float wide) => MathF.Round(MathF.Max(Grid.Edge, MathF.Min(Size.X / 2 - wide / 2, _brief.HeldFrom - Grid.Gap - wide)));

    void Shut()
    {
        const string head = "Paused", rest = "No orders until you go on:"; string key = Keys.Map.Cap("pause"); float cap = MathF.Max(34, Wide(key, 20) + 20), wide = 22 + 20 + 14 + Wide(head, 26) + 18 + Wide(rest, 20) + 12 + cap + 18;
        // Two hops, the second one smaller, and the edge turns white meanwhile.
        float t = _jump / Hop, high = Profile.I.Set.Calm ? 4 : 13, up = t <= 0 ? 0 : high * t * MathF.Abs(MathF.Sin((1 - t) * MathF.Tau)); var r = new Rect2(Left(wide), -up, wide, Tall);
        Back(r); DrawRect(r.Grow(-1), Steel.Lerp(Colors.White, .3f * t * Options.Flash)); DrawRect(r, Edge.Lerp(Colors.White, t), false, t > 0 ? 3 : 2);
        float x = r.Position.X + 22, y = r.Position.Y; foreach (float at in new[] { 0f, 12f }) DrawRect(new(x + at, y + 16, 7, 22), Colors.White); x += 34; x += Text(new(x, y + 36), head, 26, Colors.White) + 18; x += Text(new(x, y + 34), rest, 20, Ui.Text) + 12;
        var box = new Rect2(x, y + 11, cap, 32); DrawRect(box, Ui.Ink); DrawRect(box, Edge, false, 1); Text(new(box.GetCenter().X, y + 34), key, 20, Colors.White, -1, HorizontalAlignment.Center);
    }

    void Open()
    {
        string head = B.Asks ? "Your move. The clock waits for one key." : $"Your move. Give your orders, then press {Keys.Map.Cap("pause")}."; string? more = B.Asks ? B.WhatIsAsked : null, tried = B.Asks ? B.TriedSoFar : null;
        float a = Wide(head, 24) + 56, b = Math.Max(more == null ? 0 : Wide(more, 17), tried == null ? 0 : Wide(tried, 17)) + 40, high = 8 + (more == null ? 0 : 23) + (tried == null ? 0 : 23), wide = MathF.Max(a, b), x = Left(wide), mid = x + wide / 2;
        if (more != null) { Back(new(mid - b / 2, 40, b, high + 10)); Text(new(mid, 68), more, 17, Ui.Text, -1, HorizontalAlignment.Center); if (tried != null) Text(new(mid, 91), tried, 17, Grid.Soft, -1, HorizontalAlignment.Center); }
        var r = new Rect2(mid - a / 2, 0, a, 46); Back(r); DrawRect(r, Ui.Accent); DrawRect(r.Grow(-3), Ui.Ink with { A = .5f }, false, 1); Text(new(mid, 31), head, 24, Ui.Ink, -1, HorizontalAlignment.Center);
    }
}

using Godot;
namespace Macrocraft.Game;

/// <summary>
/// The way from one page to the next: the last picture of the old one stays for a moment and fades. Whatever both pages share, like the bar along the top, stands still.
/// It is only a picture. The new page has the keys and the mouse from the start.
/// </summary>
public partial class PageTurn : CanvasLayer
{
    const float Lasts = .14f; static PageTurn? _now; readonly TextureRect _old = new() { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore }; int _drawn; float _left = 1;

    public static bool On => _now != null && IsInstanceValid(_now);
    /// <summary>Call it just before the page changes.</summary>
    public static void Keep()
    {
        long t = AutoPlay.Clock; using var img = Main.I.GetViewport().GetTexture()?.GetImage(); if (img == null || img.IsEmpty()) return;
        if (!On) Main.I.Shared.AddChild(_now = new PageTurn()); _now!._old.Texture = ImageTexture.CreateFromImage(img); _now._drawn = 0; _now._left = 1; _now._old.Modulate = Colors.White; AutoPlay.Cost("picture of the old page", t);
    }
    /// <summary>A card, a sheet or a panel comes up quickly over what is there. It listens to keys and clicks from the first moment. Call it once the thing is on the screen.</summary>
    public static void In(CanvasItem c) { c.Modulate = new(1, 1, 1, .25f); c.CreateTween().TweenProperty(c, "modulate:a", 1f, .1).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad); }
    public override void _Ready() { Layer = 110; ProcessMode = ProcessModeEnum.Always; AddChild(_old.Full()); }
    public override void _Process(double d)
    {
        // The frame in which the new page is built takes longer than any other. Starting after it lets the fade be seen at all.
        if (_drawn++ < 2) return; _left -= (float)Math.Min(d, .034) / Lasts; if (_left <= 0) { _now = null; QueueFree(); return; } _old.Modulate = new(1, 1, 1, _left * _left * (3 - 2 * _left));
    }
}

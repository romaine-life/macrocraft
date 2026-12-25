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
        var t = AutoPlay.Clock; if (Copy() is not { } copy) return; if (!On) Main.I.Shared.AddChild(_now = new PageTurn());
        _now!.Drop(); _now._copy = copy; _now._old.Texture = new Texture2Drd { TextureRdRid = copy }; _now._drawn = 0; _now._left = 1; _now._old.Modulate = Colors.White; AutoPlay.Cost("picture of the old page", t);
    }
    Rid _copy; void Drop() { if (_old.Texture is Texture2Drd t) { _old.Texture = null; t.TextureRdRid = default; } if (_copy.IsValid) RenderingServer.GetRenderingDevice()?.FreeRid(_copy); _copy = default; }
    public override void _ExitTree() => Drop();
    /// <summary>What is on the screen now, copied by the graphics card itself. Bringing it over here and back again took up to a fifth of a second on a busy PC. Without such a card the page changes at once.</summary>
    static Rid? Copy()
    {
        if (RenderingServer.GetRenderingDevice() is not { } card || RenderingServer.TextureGetRdTexture(Main.I.GetViewport().GetTexture().GetRid()) is not { IsValid: true } from) return null; var f = card.TextureGetFormat(from); if (f.Format != RenderingDevice.DataFormat.R8G8B8A8Unorm) return null;
        using var to = new RDTextureFormat { Format = f.Format, Width = f.Width, Height = f.Height, UsageBits = RenderingDevice.TextureUsageBits.SamplingBit | RenderingDevice.TextureUsageBits.CanCopyToBit }; to.AddShareableFormat(RenderingDevice.DataFormat.R8G8B8A8Unorm); to.AddShareableFormat(RenderingDevice.DataFormat.R8G8B8A8Srgb);
        using var view = new RDTextureView(); var made = card.TextureCreate(to, view); if (!made.IsValid) return null; if (card.TextureCopy(from, made, Vector3.Zero, Vector3.Zero, new(f.Width, f.Height, 1), 0, 0, 0, 0) == Error.Ok) return made; card.FreeRid(made); return null;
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

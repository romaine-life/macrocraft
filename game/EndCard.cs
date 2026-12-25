using Godot;
namespace Macrocraft.Game;

/// <summary>What the cards after a fight share, whatever kind of fight it was: how it went in one big word, the facts beside it, and one steel plate at the foot of the screen.</summary>
public static class EndCard
{
    public static VBoxContainer Column() { var v = new VBoxContainer { CustomMinimumSize = new(900, 0) }; v.AddThemeConstantOverride("separation", 12); return v; }
    public static HBoxContainer Head(string word, Color c, string facts)
    {
        var head = new HBoxContainer(); head.AddThemeConstantOverride("separation", 18); var l = Ui.Label(facts, 17, Ui.Dim).Fill(); l.HorizontalAlignment = HorizontalAlignment.Right; l.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; return head.With(Ui.Label(word, 44, c), l);
    }
    /// <summary>What to do now. The first is the amber one.</summary>
    public static HBoxContainer Keys(params Button[] all) { var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 10); foreach (var b in all) row.AddChild(b); return row; }
    public static MarginContainer Put(Node on, Control all)
    {
        var m = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = Ui.Theme }; m.AddThemeConstantOverride("margin_bottom", (int)Grid.Edge); on.AddChild(m.Full()); var box = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, SizeFlagsVertical = Control.SizeFlags.ShrinkEnd }; box.AddThemeStyleboxOverride("panel", Skin.Plate(24)); m.AddChild(box.With(all)); return m;
    }
}

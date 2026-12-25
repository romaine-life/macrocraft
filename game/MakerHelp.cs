using Godot;
namespace Macrocraft.Game;

public partial class MakerScreen
{
    /// <summary>What F1 shows over this page: everything the mouse and the keys do here.</summary>
    public static Sheet Help()
    {
        var cols = new HBoxContainer(); cols.AddThemeConstantOverride("separation", 48);
        cols.With(Block("Put down", ("Drag from the left", "A squad, a wall, a gate or a ring"), ("Click on the left, then the table", "The same. With Shift you can place several"), ("Drag back to the left", "Take it away again"), ("‹Delete›", "Take away what is picked")),
            Block("Change", ("Click", "Pick it. Its card shows all there is to change"), ("Drag", "Move it. With Ctrl held you drag a copy"), ("Drag the end of an arrow", "Send them somewhere else"), ("‹+› and ‹-›", "One more, or one fewer"), ("Arrow keys", "Move what is picked a little")),
            Block("Several squads", ("Drag a box", "Pick every squad in it"), ("‹Shift› and click", "Add one, or take one out"), ("Double-click", "Pick all squads of that kind on that side"), ("‹1› to ‹9›", "Pick your squad on that key. With Ctrl, give it that key"), ("‹Ctrl› ‹C› then ‹Ctrl› ‹V›", "Copy them, into another fight too")),
            Block("The fight", ("‹Space›", "Play it. Escape brings you back here"), ("‹F›", "Is it fair? The game plays it many times and tells you"), ("‹L›", "Watch it in the lab"), ("‹O›", "Your other fights, and the game's to start from"), ("‹Ctrl› ‹Z› and ‹Ctrl› ‹Y›", "Undo and redo"), ("Wheel, right or middle button", "Zoom, and drag the view")));
        return new Sheet("Your own fights", cols);
        static VBoxContainer Block(string name, params (string K, string T)[] rows)
        {
            var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 9); v.AddChild(Skin.Cap(name)); foreach (var (k, t) in rows) { var l = Ui.Label(t, 17, Ui.Dim, true); l.CustomMinimumSize = new(290, 0); l.AddThemeConstantOverride("line_spacing", 0); var r = new VBoxContainer(); r.AddThemeConstantOverride("separation", 2); v.AddChild(r.With(MenuParts.WithKeys(k), l)); }
            return v;
        }
    }
}

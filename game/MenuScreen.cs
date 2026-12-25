using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

public partial class MenuScreen : Control
{
    public override void _Ready()
    {
        this.Full(); Theme = Ui.Theme; AddChild(new ColorRect { Color = Ui.Ink }.Full());
        var list = new VBoxContainer { CustomMinimumSize = new(620, 0), Position = new(120, 90) }; AddChild(list);
        list.AddChild(Ui.Label("Macrocraft", 64)); list.AddChild(Ui.Label("Write how your army fights. Then be somewhere else.", 20, Ui.Dim));
        for (int i = 0; i < Campaign.All.Count; i++) { var s = Campaign.All[i]; list.AddChild(Ui.Btn($"{i + 1}.  {s.Title}", () => Main.I.Fight(s), 22)); }
    }
}

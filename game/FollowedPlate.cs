using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// The one line of a package that a squad was following when a lost fight went wrong, word for word. It is what happened and never advice. It looks as it does in the editor, so it is known again there,
/// and a click, or the key that opens the packages anyway, goes to that very line.
/// </summary>
public partial class FollowedPlate : Button
{
    const float Wide = ResultCard.Wide, Left = 17, Right = 14, Words = 32; const int Size1 = 16, Size2 = 20;

    public FollowedPlate(BattleScreen b, FollowedLine l)
    {
        var f = Ui.Theme.DefaultFont ?? ThemeDB.FallbackFont; float room = Wide - Left - Right, tall = f.GetMultilineStringSize(l.Words, HorizontalAlignment.Left, room, Size2).Y; CustomMinimumSize = new(0, Words + tall + 10); FocusMode = FocusModeEnum.None; MouseDefaultCursorShape = CursorShape.PointingHand; TooltipText = "Open the package at this line";
        SetMeta("says", l.Words); Pressed += () => { Sfx.Play("click"); PackagesScreen.Toggle(); }; Dress(this, l.Package[l.Part][l.Rule]);
        var p = l.Package; var face = new Control { MouseFilter = MouseFilterEnum.Ignore }; AddChild(face.Full()); face.Draw += () =>
        {
            float w = face.Size.X, key = MenuParts.Width(f, "F4", 14) + 14, from = MenuParts.Width(f, l.Who + " following", Size1) + Left + 16, right = w - Right - key - 10, flag = PackageFlag.Size(19).X + 6; string name = p.Name; while (name.Length > 4 && MenuParts.Width(f, name, Size1) > right - from - flag) name = name[..^2].TrimEnd() + "…";
            face.DrawString(f, new(Left, 22), l.Who + " following", HorizontalAlignment.Left, -1, Size1, Ui.Dim); float x = right - MenuParts.Width(f, name, Size1); face.DrawString(f, new(x, 22), name, HorizontalAlignment.Left, -1, Size1, Ui.Dim); PackageFlag.Draw(face, new(x - flag, 7), PackageFlag.Sign(p), 19); MenuParts.Cap(face, new(w - Right, 17), "F4", IsHovered() ? Ui.Accent : Ui.Dim, 14);
        };
        MouseEntered += face.QueueRedraw; MouseExited += face.QueueRedraw; var say = Ui.Label(l.Words, Size2, Colors.White, true); say.AddThemeConstantOverride("line_spacing", 0); say.MouseFilter = MouseFilterEnum.Ignore; AddChild(say); say.Position = new(Left, Words - 4); say.Size = new(room, tall);
    }

    /// <summary>The look of a rule in the editor: a steel edge if it says what to do, and a blue one if it says whom to aim at.</summary>
    public static void Dress(Button b, Rule r)
    {
        StyleBoxFlat Box(Color bg, Color edge) { var x = Ui.Box(bg, 0, 5, edge); x.BorderWidthLeft = 5; x.BorderWidthTop = x.BorderWidthRight = x.BorderWidthBottom = 0; x.BorderColor = edge; return x; }
        var edge = r.IsAim ? PackageEditor.AimTint : Ui.Quiet; b.AddThemeStyleboxOverride("normal", Box(Ui.Raised, edge)); b.AddThemeStyleboxOverride("hover", Box(Ui.Hover, Ui.Accent)); b.AddThemeStyleboxOverride("pressed", Box(Ui.Ink, Ui.Accent)); b.AddThemeStyleboxOverride("hover_pressed", Box(Ui.Ink, Ui.Accent));
    }
}

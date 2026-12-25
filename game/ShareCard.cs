using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Copying a package as text, and turning such text back into a package.</summary>
public static class ShareCard
{
    // Scripted runs keep their own clipboard, so checking the game never replaces what the player had copied.
    static string _own = ""; static string Clip { get => Main.Auto != null ? _own : DisplayServer.ClipboardGet(); set { if (Main.Auto != null) _own = value; else DisplayServer.ClipboardSet(value); } }

    public static void Copy(Package p) => Clip = ShareText.Write(p);

    /// <summary>Asks for a package's text and shows what is in it before it is kept. Hands over the player's new package.</summary>
    public static void Paste(Node host, Action<Package> got)
    {
        var m = new Modal("Paste a package", "Copy a package as text with the arrow next to its name, or get one from a friend, and paste the text here.", 860); Package? found = null; string start = Clip; if (ShareText.Read(start).Package == null) start = "";
        var line = new LineEdit { PlaceholderText = "Kite [M1:...]", Text = start, ClearButtonEnabled = true, MaxLength = 4000 }.Fill(); var body = new VBoxContainer(); body.AddThemeConstantOverride("separation", 6); var keep = Ui.Btn("Keep it", Keep, 19); keep.AddThemeColorOverride("font_color", Ui.Accent);
        m.Body.AddChild(line); m.Tall(body); m.Body.AddChild(new HBoxContainer().With(keep, Ui.Btn("Cancel", m.Close, 19))); line.TextChanged += _ => Look(); line.TextSubmitted += _ => { if (found != null) Keep(); }; m.On(host); Look(); line.GrabFocus(); line.CaretColumn = line.Text.Length;
        void Look()
        {
            body.Clear(); (found, string problem) = ShareText.Read(line.Text); keep.Disabled = found == null; if (found == null) { body.AddChild(Ui.Label(problem, 18, null, true)); return; }
            body.AddChild(Ui.Label(found.Name, 24)); PackagePicker.Lines(body, found);
        }
        void Keep()
        {
            if (found is not { } p) return; m.Close(); string name = p.Name; p.Name = PackageEditor.FreeName(p.Name); p.Note = "Pasted from text."; Profile.Mine.Add(p); Profile.Save(); got(p);
        }
    }
}

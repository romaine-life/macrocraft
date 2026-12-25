using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Tells the player when something is wrong with the save: it could not be opened or read at the start, or nothing can be written now.</summary>
public static class SaveCards
{
    static bool _watching, _told;

    /// <summary>What became of the save when the game started, if there is anything to say about it.</summary>
    public static void AtStart()
    {
        const string kept = "The damaged one is kept, in case it can be repaired:"; string copy = Profile.Found.Copy ?? "";
        switch (Profile.Found.How)
        {
            case Opened.Locked: Card("Your save can't be opened", "Another program may be using it, such as a backup or a virus scanner. The save itself is safe. You can play without it, but then nothing you do is kept.", Profile.File, ("Try again", Again), ("Play without it", null), ("Quit", () => Main.I.Quit())); break;
            case Opened.Busy: Card("The game is already open", "The copy that was opened first keeps your progress. You can play in this one, but nothing you do here is saved. To go on here, close the other one and try again.", "", ("Try again", Again), ("Play without saving", null), ("Quit", () => Main.I.Quit())); break;
            case Opened.Older: Card("Your save was damaged", $"You're back to how things were when you last started the game. What you did after that is missing. {kept}", copy, ("OK", null), ("Show the file", () => Show(copy))); break;
            case Opened.Damaged: Card("Your save was damaged", $"Nothing in it could be read, so you start fresh. {kept}", copy, ("OK", null), ("Show the file", () => Show(copy))); break;
            case Opened.Partly: Card("Part of your save couldn't be read", "That part starts fresh, and everything else is as you left it. This can happen when you go back to an older version of the game. The save as it was is kept:", copy, ("OK", null), ("Show the file", () => Show(copy))); break;
        }
    }
    static void Again() { RivalScreen.Forget(); Profile.Load(); Options.Read(); Main.I.ShowMenu(); AtStart(); }

    /// <summary>
    /// Keeps trying after a save failed. Virus scanners and cloud folders let go of a file within moments, so the player only hears about it when it goes on.
    /// </summary>
    public static void Watch()
    {
        if (_watching) return; _watching = true; Main.I.GetTree().CreateTimer(_told ? 20 : 2).Timeout += () =>
        {
            _watching = false; Profile.Save(); if (Profile.Unsaved == null) { _told = false; return; } Watch(); if (!_told) Tell(); _told = true;
        };
    }
    static void Tell() => Card("Your progress isn't being saved", $"{Profile.Unsaved} The game keeps trying while you play. If you close it before that works, you lose what you did since the last save.", Profile.File, ("Try again", () => { Profile.Save(); if (Profile.Unsaved != null) Tell(); }), ("Keep playing", null), ("Show the folder", () => Show(Profile.File)));

    /// <summary>What quitting now means for the player's progress.</summary>
    public static string OnQuit => Profile.Found.How == Opened.Busy ? "Nothing from this time is saved, because the game is open twice. The other copy keeps your progress." : !Profile.Kept ? "Nothing from this time is kept, because your save couldn't be opened. The save itself is safe." : Profile.Unsaved is { } why ? $"Your progress isn't being saved. {why} If you quit now, you lose what you did since the last save." : "Your progress is saved.";

    static void Show(string file) => OS.ShellShowInFileManager(file);
    static void Card(string title, string words, string file, params (string Text, Action? Go)[] all)
    {
        var m = new Modal(title, words, 640); if (file != "") m.Body.AddChild(Ui.Label(file, 16, Ui.Text, true)); var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 10);
        foreach (var (text, go) in all) row.AddChild(Ui.Btn(row.GetChildCount() == 0 ? $"{text} (Enter)" : text, () => { m.Close(); go?.Invoke(); }, 19)); m.Body.AddChild(row); m.On(Main.I);
    }
}

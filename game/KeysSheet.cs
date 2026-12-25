using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Every key in the game. Click one, press another. Anything used twice is called out at once, with a way to swap.</summary>
public partial class KeysSheet : VBoxContainer
{
    readonly Label _note = Ui.Label("", 17, Ui.Dim, true); readonly HBoxContainer _fix = new(); readonly Dictionary<string, Button> _keys = new(); string? _waiting;
    public static Sheet Open() => new("Keys", new KeysSheet());

    public override void _Ready()
    {
        CustomMinimumSize = new(1500, 0); AddThemeConstantOverride("separation", 14); var cols = new HBoxContainer(); cols.AddThemeConstantOverride("separation", 40); var foot = new HBoxContainer { CustomMinimumSize = new(0, 48) }; foot.AddThemeConstantOverride("separation", 14); _note.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        this.With(cols, new HSeparator(), foot.With(_note.Fill(), _fix, _craft = Ui.Btn("Keys as in StarCraft 2", () => { Keys.Map.Changed = new(KeyMap.StarCraft); Profile.Save(); _waiting = null; Show_(); }, 16), Ui.Btn("Put every key back to normal", () => { Keys.Map.Changed.Clear(); Profile.Save(); _waiting = null; Show_(); }, 16)));
        string[][] split = [["Orders", "Packages"], ["Squads"], ["View", "Choosing units"], ["Replay", "Fight", "Always the same"], ["Base"]];
        foreach (var names in split)
        {
            var v = new VBoxContainer().Fill(); v.AddThemeConstantOverride("separation", 5); cols.AddChild(v);
            foreach (string name in names)
            {
                v.AddChild(Skin.Cap(name)); foreach (var a in KeyMap.Actions.Where(a => a.Group == name))
                {
                    var b = Ui.Btn("", () => { _waiting = a.Id; Show_(); }, 16, a.Fixed ? "This one can't be changed." : ""); b.CustomMinimumSize = new(84, 0); b.Disabled = a.Fixed; _keys[a.Id] = b; v.AddChild(new HBoxContainer().With(Ui.Label(a.Label, 16).Fill(), b));
                }
                if (name is "Squads" or "Packages") v.AddChild(Ui.Label(name == "Squads" ? "Ctrl and the key makes the selection that squad. Shift adds to it. Alt also takes the units out of their old squad." : "Hold a key to borrow the package. Shift and the key switches once the orders you gave are done. Where a fight lends you two, the fourth key has both: press it again for the second.", 16, Grid.Soft, true)); v.AddChild(new Control { CustomMinimumSize = new(0, 8) });
            }
        }
        Show_();
    }

    void Show_()
    {
        _fix.Clear(); _craft.Disabled = Keys.Map.IsStarCraft; var bad = new List<(string A, KeyAction B)>();
        foreach (var (id, b) in _keys) { var c = Keys.Map.Clashes(id); if (c.Count > 0) bad.Add((id, c[0])); b.Text = id == _waiting ? "Press…" : Keys.Map.Cap(id); if (id == _waiting) b.AddThemeColorOverride("font_color", Ui.Accent); else if (c.Count > 0) b.AddThemeColorOverride("font_color", Ui.Bad); else b.RemoveThemeColorOverride("font_color"); }
        string Name(string id) => KeyMap.Actions.First(a => a.Id == id).Label; _note.RemoveThemeColorOverride("font_color");
        if (_waiting != null) { _note.Text = $"Press the new key for \"{Name(_waiting)}\". Esc leaves it as it was."; return; }
        if (bad.Count == 0) { _note.Text = Keys.Map.IsStarCraft ? "P patrols, Pause stops the clock, F1 goes to the next idle worker, and F10 opens the menu, as Esc does." : _last != null && KeyMap.Actions.FirstOrDefault(a => a.Fixed && Keys.Map[a.Id] == Keys.Map[_last]) is { } panel ? $"In a fight, {Keys.Map.Cap(_last)} is now for \"{Name(_last)}\". The menu on Esc still leads to \"{panel.Label}\"." : "Click a key to change it."; _note.AddThemeColorOverride("font_color", Ui.Dim); return; }
        var (x, y) = bad.FirstOrDefault(p => p.A == _last, bad[0]); _note.AddThemeColorOverride("font_color", Ui.Bad); _note.Text = $"{Keys.Map.Cap(x)} is used for both \"{Name(x)}\" and \"{y.Label}\". Only one of them will work."; if (!y.Fixed && _old != null && x == _last) { string old = _old; _fix.AddChild(Ui.Btn($"Give \"{y.Label}\" the old key, {KeyMap.Show(old)}", () => { Keys.Map.Put(y.Id, old); Profile.Save(); Show_(); }, 16)); }
    }
    string? _last, _old; Button _craft = null!;

    public override void _Input(InputEvent e)
    {
        if (_waiting == null || e is not InputEventKey { Pressed: true, Echo: false } k || k.Keycode is Key.Ctrl or Key.Shift or Key.Alt or Key.Meta) return; GetViewport().SetInputAsHandled();
        if (k.Keycode != Key.Escape) { _last = _waiting; _old = Keys.Map[_waiting]; string mod = k.CtrlPressed ? "Ctrl+" : k.AltPressed ? "Alt+" : k.ShiftPressed ? "Shift+" : ""; bool plain = KeyMap.Actions.First(a => a.Id == _waiting).Mods || _waiting is "left" or "right" or "up" or "down"; string key = (plain ? "" : mod) + Keys.Name(k); if (!KeyMap.Fits(_waiting, key)) { _note.Text = "Enter starts a fight and leads on after it, so it can't do anything else there. Press another key, or Esc."; return; } Keys.Map.Put(_waiting, key); Profile.Save(); Sfx.Play("click"); }
        _waiting = null; Show_();
    }
}

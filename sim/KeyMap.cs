using System.Text.RegularExpressions;
namespace Macrocraft.Sim;

/// <summary>When a key does something. Two actions may share a key if they are never listening at the same time.</summary>
[Flags] public enum KeyWhen { Fight = 1, Replay = 2, Base = 4, Both = Fight | Replay }

/// <param name="Mods">The same key with Ctrl, Shift or Alt also does something, so those are taken too.</param>
/// <param name="Exact">Does nothing while Ctrl, Shift or Alt is down, because too much is lost if it goes off by accident.</param>
public sealed record KeyAction(string Id, string Group, string Label, string Default, KeyWhen When = KeyWhen.Fight, bool Mods = false, bool Fixed = false, bool Exact = false);

/// <summary>Which key does what. Keys are written like "Q" or "Ctrl+F6".</summary>
public sealed class KeyMap
{
    public static readonly KeyAction[] Actions = Build().ToArray();
    static IEnumerable<KeyAction> Build()
    {
        yield return new("attack", "Orders", "Attack, then click", "A"); yield return new("move", "Orders", "Move, then click", "M");
        yield return new("patrol", "Orders", "Patrol, then click", "D"); yield return new("stop", "Orders", "Stop", "S"); yield return new("hold", "Orders", "Hold position", "H"); yield return new("ability", "Orders", "Use ability, at the mouse", "F");
        // What each of them is for never changes. See HomeKeys.cs.
        string[] ways = ["Give ground", "Stand and fight", "Go round the enemy", "What the fight lends you"]; for (int i = 0; i < 4; i++) yield return new("package" + (i + 1), "Packages", ways[i], "QWER"[i].ToString(), Mods: true);
        yield return new("manual", "Packages", "Manual", "T", Mods: true); yield return new("rules", "Packages", "Show every unit's rule", "G", KeyWhen.Both);
        yield return new("army", "Choosing units", "Whole army", "F2"); yield return new("kind", "Choosing units", "Next kind in the selection", "Tab");
        for (int i = 1; i <= 10; i++) yield return new("squad" + i % 10, "Squads", "Squad " + i % 10, (i % 10).ToString(), KeyWhen.Both, Mods: true);
        yield return new("centre", "View", "Look at the selection", "L", KeyWhen.Both); yield return new("alert", "View", "Look where you're being hit", "Space");
        for (int i = 1; i <= 4; i++) yield return new("spot" + i, "View", "Saved view " + i, "F" + (i + 4), KeyWhen.Both, Mods: true);
        yield return new("left", "View", "Move view left", "Left", KeyWhen.Both); yield return new("right", "View", "Move view right", "Right", KeyWhen.Both); yield return new("up", "View", "Move view up", "Up", KeyWhen.Both); yield return new("down", "View", "Move view down", "Down", KeyWhen.Both);
        yield return new("pause", "Fight", "Pause", "P", KeyWhen.Both); yield return new("restart", "Fight", "Start over", "F11", KeyWhen.Both, Exact: true); yield return new("menu2", "Fight", "Menu, a second key", "", KeyWhen.Both);
        yield return new("play", "Replay", "Play or pause", "Space", KeyWhen.Replay); yield return new("back", "Replay", "Step back", "Comma", KeyWhen.Replay, Mods: true); yield return new("on", "Replay", "Step forward", "Period", KeyWhen.Replay, Mods: true);
        yield return new("slower", "Replay", "Slower", "Minus", KeyWhen.Replay); yield return new("faster", "Replay", "Faster", "Equal", KeyWhen.Replay); yield return new("turned", "Replay", "Where it turned", "J", KeyWhen.Replay); yield return new("takeover", "Replay", "Take over from here", "Enter", KeyWhen.Replay);
        yield return new("controls", "Always the same", "Controls", "F1", KeyWhen.Both, Fixed: true); yield return new("packages", "Always the same", "Edit packages", "F4", KeyWhen.Both, Fixed: true); yield return new("guide", "Always the same", "Field guide", "F9", KeyWhen.Both, Fixed: true); yield return new("tuning", "Always the same", "Tuning", "F10", KeyWhen.Both, Fixed: true); yield return new("menu", "Always the same", "Menu, or cancel", "Escape", KeyWhen.Both, Fixed: true);
        yield return new("orders", "Base", "Build plan", "F3", KeyWhen.Base); for (int i = 0; i < 3; i++) yield return new("plan" + (i + 1), "Base", "Start plan " + (i + 1), "YUI"[i].ToString(), KeyWhen.Base); yield return new("byhand", "Base", "Stop the plan, run the base by hand", "J", KeyWhen.Base);
        for (int i = 0; i < 5; i++) yield return new("train" + (i + 1), "Base", "Base card, button " + (i + 1), "ZXCVB"[i].ToString(), KeyWhen.Base);
        yield return new("build", "Base", "New building", "N", KeyWhen.Base); yield return new("overtime", "Base", "Overtime", "O", KeyWhen.Base); yield return new("cancel", "Base", "Cancel the last order", "Backspace", KeyWhen.Base); yield return new("idle", "Base", "Next idle worker", "K", KeyWhen.Base);
    }
    static readonly Dictionary<string, KeyAction> ById = Actions.ToDictionary(a => a.Id);

    /// <summary>What StarCraft 2 has on other keys than this game. Orders, squads, the whole army, Tab, Space and F5 to F8 are the same in both.</summary>
    public static readonly IReadOnlyDictionary<string, string> StarCraft = new Dictionary<string, string> { ["patrol"] = "P", ["pause"] = "Pause", ["idle"] = "F1", ["menu2"] = "F10" };
    public bool IsStarCraft => Changed.Count == StarCraft.Count && StarCraft.All(k => this[k.Key] == k.Value);

    /// <summary>Only what the player changed.</summary>
    public Dictionary<string, string> Changed = new();
    public string this[string id] => Changed.TryGetValue(id, out var k) ? k : ById[id].Default;

    public void Put(string id, string key) { if (!Fits(id, key)) return; if (key == ById[id].Default) Changed.Remove(id); else Changed[id] = key; }
    /// <summary>Whether this action can have this key. In a fight Enter starts it and leads on after it, so an order on it would never be heard, or would skip the result.</summary>
    public static bool Fits(string id, string key) => ById[id] is { Fixed: false } a && (a.When == KeyWhen.Replay || Bare(key) is not ("Enter" or "Kp Enter"));
    /// <summary>Whatever names keys on screen is out of date once this is another.</summary>
    public string Print => Changed.Count == 0 ? "" : string.Join(' ', Changed.Select(c => $"{c.Key}={c.Value}"));
    /// <summary>This is something the base does.</summary>
    public static bool ForBase(string id) => ById[id].When == KeyWhen.Base;
    /// <summary>Gives the action this key, and whatever had the key gets this action's old one.</summary>
    public void Swap(string id, string other) { string a = this[id], b = this[other]; Put(id, b); Put(other, a); }

    static readonly string[] AllMods = ["", "Ctrl+", "Shift+", "Alt+"];
    IEnumerable<string> Taken(KeyAction a) => a.Mods ? AllMods.Select(m => m + Bare(this[a.Id])) : [this[a.Id]];
    static string Bare(string key) => key[(key.LastIndexOf('+') + 1)..];
    // A base is only ever run during a fight.
    static KeyWhen Whole(KeyWhen w) => w == KeyWhen.Base ? KeyWhen.Fight | KeyWhen.Base : w;

    /// <summary>Other actions listening for the same key at the same time. The panels are not among them: a key the player puts something else on belongs to that during a fight, and the menu still leads to them.</summary>
    public List<KeyAction> Clashes(string id)
    {
        var a = ById[id]; var mine = Taken(a).ToHashSet(); if (this[id] == "") return [];
        return Actions.Where(b => b.Id != id && (Whole(a.When) & Whole(b.When)) != 0 && Taken(b).Any(mine.Contains) && !(Gives(a) || Gives(b))).ToList();
    }
    static bool Gives(KeyAction a) => a.Fixed && a.Id != "menu";
    public bool AnyClash => Actions.Any(a => Clashes(a.Id).Count > 0);

    /// <summary>The action for a key press, given what is going on. A bare key still works with Ctrl, Shift or Alt held, so a finger left on a modifier never eats an order. Only starting over wants exactly its own key.</summary>
    public (string? Id, string Mod) Find(string key, bool ctrl, bool shift, bool alt, KeyWhen now)
    {
        string mod = ctrl ? "Ctrl+" : alt ? "Alt+" : shift ? "Shift+" : "";
        if (key == "") return (null, mod); // A key without a name must not count as the one of an action that has none.
        foreach (string want in mod == "" ? [key] : new[] { mod + key, key })
            foreach (var a in Actions) if (!a.Fixed && (a.When & now) != 0 && this[a.Id] == want && (!a.Exact || want == mod + key)) return (a.Id, mod);
        return (null, mod);
    }

    /// <summary>Short text for a key cap.</summary>
    public string Cap(string id) => Show(this[id]);
    // A and I are words too, and so are numbers, so those are keys only right after "press".
    static readonly Regex Named = new(@"(?<=\b[Pp]ress (?:\w(?:,| or| and) )*)[A-Z0-9]\b|\b(?:[B-HK-Z]|F\d\d?|Space|Tab)\b", RegexOptions.Compiled);
    /// <summary>Texts name keys as they come out of the box. This puts in the ones the player has now.</summary>
    public string InWords(string text) => Changed.Count == 0 ? text : Named.Replace(text, m => Actions.FirstOrDefault(a => !a.Fixed && a.Default == m.Value && (Whole(a.When) & KeyWhen.Fight) != 0) is { } a ? Cap(a.Id) : m.Value);
    public static string Show(string key) => key == "" ? "None" : key.Replace("Comma", ",").Replace("Period", ".").Replace("Minus", "-").Replace("Equal", "=").Replace("Escape", "Esc");
}

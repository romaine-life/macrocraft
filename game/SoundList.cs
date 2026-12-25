namespace Macrocraft.Game;

/// <summary>The groups the Listen page shows.</summary>
public enum SoundGroup { Weapons, Hits, Alarms, Orders, Interface, Music }

public static partial class Synth
{
    /// <param name="Name">What the code calls it.</param>
    /// <param name="Says">What the player reads on the Listen page.</param>
    /// <param name="Battle">It follows the setting for the battle. The others follow the one for buttons and warnings.</param>
    /// <param name="Gain">How loud it is in the game at its loudest, so the page plays it as it is.</param>
    public sealed record Listed(string Name, SoundGroup On, string Says, bool Battle, float Gain);
    static readonly Listed[] Most =
    [
        W("shot", "Rifle", .34f), W("cannon", "Tower gun", .42f), W("melee", "Hammer", .5f), W("bash", "Shield blow", .42f), W("slash", "Blade", .32f), W("pick", "Pick", .3f), W("lob", "Mortar", .5f), W("fuse", "Fuse", .5f), W("creak", "Hook, drawn", .45f), W("throw", "Hook, thrown", .55f), W("hooked", "Hook, caught", .65f), W("fieldup", "Field goes up", .6f), W("fielddown", "Field goes down", .5f),
        H("hit", "Hit", .36f), H("block", "Hit on a shield", .32f), H("boom", "Shell lands", .8f), H("death", "Death", .5f), H("lastfall", "The last one falls", .95f), H("mend", "Healing", .2f), H("spent", "Out of breath", .35f), H("mine", "Mining", .14f), H("roar", "Shout of a charge", .5f), H("flagdown", "Captain falls", .8f),
        A("trouble", "Squad in trouble", .8f, false), A("besieged", "Base attacked", .85f, false), A("notice", "Captain seen, spare minerals", .75f, false), A("horn", "Enemy horn goes up", .95f), A("hound", "Hounds charge", .52f), A("ram", "Rams charge", .52f), A("onward", "Your captain's charge", .6f), A("gate", "Through the gate", .95f), A("flagup", "Flag goes up", .7f), A("flagdip", "Flag goes down", .5f), A("doubt", "Gunners doubt you", .55f), A("wake", "Gunners are awake", .7f),
        O("order", "Order, repeated", .6f), O("stroke", "Package key", 1), O("loose", "Package key, Manual", 1), O("package", "Kept, or ready", 1), O("manual", "Manual, or a plan stopped", 1),
        I("click", "Click", 1), I("hover", "Pointer over a button", 1), I("error", "Not possible, or not now", 1), I("built", "Good news from the base", 1), I("badnews", "Bad news from the base", 1), I("win", "Won, without music", 1), I("lose", "Lost, without music", 1),
    ];
    static Listed W(string n, string says, float g) => new(n, SoundGroup.Weapons, says, true, g); static Listed H(string n, string says, float g) => new(n, SoundGroup.Hits, says, true, g); static Listed A(string n, string says, float g, bool battle = true) => new(n, SoundGroup.Alarms, says, battle, g);
    static Listed O(string n, string says, float g) => new(n, SoundGroup.Orders, says, false, g); static Listed I(string n, string says, float g) => new(n, SoundGroup.Interface, says, false, g);

    /// <summary>Every sound there is, under the name a player would give it.</summary>
    public static Listed[] List => _list ??= [.. Most, .. Speaks.SelectMany(k => new[] { O(AnswerOf(k, false), k + ", picked", 1), O(AnswerOf(k, true), k + ", sent off", 1) })]; static Listed[]? _list;
    public static bool OfBattle(string name) => (_battle ??= [.. Most.Where(x => x.Battle).Select(x => x.Name)]).Contains(name); static HashSet<string>? _battle;
}

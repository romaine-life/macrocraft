// Written by the balance tool, so don't edit it by hand: Balance.dll lazy <fight> keep

/// <summary>
/// What came closest to winning a fight that asks for a rule of the player's own, without ever opening the package editor, when it was last searched.
/// A number that changes somewhere in the game opens such a fight for one of these first, so OwnRuleTests tries them all, which takes a hundredth of the fights that a search takes.
/// Every line is a <see cref="LazyPlayer.Plan"/> as <see cref="LazyPlayer.Write"/> puts it.
/// </summary>
public static class LazyBook
{
    public static readonly Dictionary<string, string[]> Best = new()
    {
        // Short leash
        ["short-leash"] = [],
        // Pick your target
        ["pick-your-target"] = [],
        // Dodge or hold
        ["the-bet"] = [],
        // Stop running
        ["stop-running"] = [],
    };
}

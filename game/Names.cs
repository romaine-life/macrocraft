using Godot;
namespace Macrocraft.Game;

/// <summary>
/// What the shaders call the numbers they are told in every picture. Written as plain text at the call, each would become a new object every time,
/// and the memory's cleaning has to carry all of those over once more to bury them: several thousand a second in a big fight.
/// </summary>
public static class Names
{
    public static readonly StringName Phase = "phase", Limp = "limp", Shown = "shown", Open = "open", Gust = "gust", Fallen = "fallen", Lit = "lit", Thin = "thin", Amount = "amount", Dark = "dark", Zones = "zones", Light = "light";
}

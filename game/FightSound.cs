using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Which sound a moment of a fight makes, how loud it is beside the rest, and how high. It has no Godot in it, so tools/sfxcheck and the Listen page can use it too.</summary>
public static class FightSound
{
    /// <summary>No sound comes later than this after its moment, in seconds.</summary>
    public const float Latest = .06f;
    /// <param name="Late">Seconds after the moment itself: a bullet needs a moment to arrive.</param>
    public readonly record struct Cue(string Name, float Gain, float Pitch = 1, float Late = 0);

    /// <param name="by">Who did it. For a hit and a death, whom it happened to.</param>
    /// <param name="from">For a hit, who dealt it.</param>
    /// <param name="wide">For a death, how big the body is.</param>
    /// <returns>Null for a moment that makes no sound here. Captains, their flags and their horns are heard through <see cref="CaptainView"/>.</returns>
    public static Cue? Of(EvKind what, UnitKind by, int team, UnitKind from = UnitKind.Rifle, float wide = .4f)
    {
        // The enemy's weapons are a little lower than yours.
        float deep = team == 0 ? 1 : .9f; return what switch
        {
            EvKind.Shot => by == UnitKind.Tower ? new("cannon", .42f, deep) : new("shot", .34f, deep),
            EvKind.Melee => by switch { UnitKind.Shieldbearer => new("bash", .42f, deep), UnitKind.Brawler or UnitKind.Harpooner => new("melee", .5f, deep), UnitKind.Worker => new("pick", .3f, deep), _ => new("slash", .32f, deep) },
            // Your own men being hit sound deeper: that is the one worth noticing.
            EvKind.Hit => from is UnitKind.Rifle or UnitKind.Tower ? new("hit", team == 0 ? .36f : .28f, team == 0 ? .84f : 1.1f, .045f) : new("hit", team == 0 ? .26f : .2f, team == 0 ? .74f : .95f, .012f),
            EvKind.Blocked => new("block", .32f), EvKind.ShellFired => new("lob", .5f, deep), EvKind.ShellLanded => new("boom", .8f), EvKind.Mined => new("mine", .14f), EvKind.Death => new("death", .5f, wide > .42f ? .85f : 1.05f),
            EvKind.Blast => new("boom", .85f, 1.18f), EvKind.FuseLit => new("fuse", .5f), EvKind.HookAimed => new("creak", .45f), EvKind.HookThrown => new("throw", .55f), EvKind.Hooked => new("hooked", .65f), EvKind.HookMissed => new("pick", .4f, .7f),
            EvKind.FieldUp => new("fieldup", .6f), EvKind.FieldDown => new("fielddown", .5f), EvKind.MendOut => new("spent", .3f), EvKind.MendStart => new("mend", .2f), _ => null,
        };
    }
}

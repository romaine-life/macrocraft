using Macrocraft.Sim;
namespace Macrocraft.Game;

public static partial class Synth
{
    static readonly UnitKind[] Speaks = [UnitKind.Rifle, UnitKind.Brawler, UnitKind.Lobber, UnitKind.Runner, UnitKind.Shieldbearer, UnitKind.Worker, UnitKind.Keg, UnitKind.Harpooner, UnitKind.Medic, UnitKind.Jammer];
    /// <summary>The name of the sound with which a kind of soldier answers. Buildings and dummies only click.</summary>
    /// <param name="told">He has been given an order, and not only been picked.</param>
    public static string AnswerOf(UnitKind who, bool told) => Speaks.Contains(who) ? (told ? "go" : "ready") + who.ToString().ToLowerInvariant() : "click";

    /// <summary>
    /// Soldiers do not talk here: they answer with what they carry, and each kind can be told by it. Picked, they get it ready. Given an order, they do it once, firmly, and set off:
    /// their feet come after it, and those tell the kind too. Short and quiet, but each has a clear ring somewhere between 1 and 4 kHz, where a battle leaves room.
    /// </summary>
    static IEnumerable<Sound> Answers() => (from who in Speaks from told in new[] { false, true } from i in new[] { 0, 1, 2 } select (who, told, i)).AsParallel().AsOrdered().Select(x => Answer(x.who, x.told, x.i));
    static Sound Answer(UnitKind who, bool told, int i)
    {
        var t = new Take(told ? .42f : .46f, 400 + (int)who * 10 + (told ? 5 : 0) + i); float q = new[] { 1f, 1.045f, .96f }[i], late = new[] { 0, .012f, -.008f }[i]; Gear(t, who, told, q, late);
        if (told) { int n = 0; foreach (var (s, g, high) in Feet(who)) { float at = s + late * ++n, quick = MathF.Sqrt(high); t.Tone(at, 150 * q * high, 74 * high, 44, 34 * MathF.Max(.8f, quick), g, .001f, .35f).Hiss(at, 260 * high, 1500 * high, 75 * quick, g * .55f, .002f); } }
        // Heavy gear is low, and low sounds drown first.
        return t.Drive(1.1f).Done(AnswerOf(who, told) + (i == 0 ? "" : i + 1), new[] { .15f, .14f, .145f }[i] * (who is UnitKind.Brawler or UnitKind.Lobber or UnitKind.Shieldbearer or UnitKind.Keg ? 1.2f : 1));
    }

    /// <summary>The first steps of a kind that sets off: when each lands, how loud it is, and how high. Heavy men step late and low.</summary>
    static (float At, float Loud, float High)[] Feet(UnitKind who) => who switch
    {
        UnitKind.Brawler => [(.17f, 1.05f, .8f), (.31f, .8f, .78f)], UnitKind.Lobber => [(.19f, .75f, .86f), (.32f, .6f, .84f)], UnitKind.Harpooner => [(.185f, .8f, .95f), (.31f, .55f, .92f)],
        // Quick feet of a runner, two and two, one step behind a big shield, a barrel that rolls off faster and faster. Evenly spaced they would sound like a machine.
        UnitKind.Runner => [(.095f, .4f, 1.7f), (.15f, .34f, 1.6f), (.232f, .34f, 1.75f), (.285f, .26f, 1.64f)], UnitKind.Shieldbearer => [(.215f, 1.15f, .68f)], UnitKind.Keg => [(.16f, .9f, .9f), (.235f, .5f, 1.05f), (.295f, .62f, .86f), (.34f, .36f, 1)],
        UnitKind.Worker => [(.2f, .42f, 1.25f), (.255f, .34f, 1.35f)], UnitKind.Medic => [(.2f, .34f, 1.45f), (.285f, .28f, 1.4f)], UnitKind.Jammer => [(.24f, .6f, 1.05f)], _ => [(.15f, .8f, 1), (.255f, .55f, 1)],
    };

    static void Gear(Take t, UnitKind who, bool told, float q, float late)
    {
        switch (who)
        {
            // A bolt drawn back and pushed home. On an order only home, hard.
            case UnitKind.Rifle: if (!told) t.Ring(0, 2050 * q, 60, .4f).Hiss(0, 1800, 6000, 210, .6f).Hiss(.02f, 2200, 6500, 40, .12f, .01f); { float at = told ? 0 : .115f + late; t.Ring(at, 1560 * q, 42, .75f).Hiss(at, 1200, 5200, 170, .9f).Tone(at, 250, 170, 50, 55, .7f, .0008f, .4f); } break;
            // A hammer dropped into the other hand, twice; on an order once, on the breastplate.
            case UnitKind.Brawler: if (!told) t.Tone(0, 230 * q, 128, 40, 38, .8f, .001f, .4f).Hiss(0, 500, 2200, 80, .8f).Ring(0, 1720 * q, 20, .55f); { float at = told ? 0 : .16f + late; t.Tone(at, 205 * q, 104, 34, 26, 1f, .001f, .45f).Hiss(at, 450, 2400, 70, .9f).Ring(at, 1130 * q, 24, .4f).Ring(at, 2090 * q, 17, .75f).Hiss(at, 1900, 5200, 190, .5f); } break;
            // A shell set down in the tube, and the tube's own hollow note.
            case UnitKind.Lobber: t.Tone(0, 520 * q, 440 * q, 26, 15, .8f, .002f, .5f).Tone(0, 1320 * q, 1250 * q, 20, 24, .4f, .001f).Hiss(0, 700, 2600, 120, .5f).Ring(0, 2480 * q, 18, .65f).Hiss(0, 2000, 5600, 210, .5f); if (!told) t.Ring(.17f + late, 2210 * q, 19, .55f).Tone(.17f + late, 392 * q, 350 * q, 26, 14, .7f, .002f, .5f).Tone(.17f + late, 1050 * q, 1000 * q, 20, 24, .3f, .001f); break;
            // A blade leaves its sheath; on an order it cuts the air.
            case UnitKind.Runner: if (told) t.Hiss(0, 2200, 8000, 32, .7f, .03f).Ring(.035f, 3000 * q, 26, .5f); else t.Tone(0, 310, 240, 30, 30, .34f, .002f, .4f).Hiss(0, 2800, 8500, 9, .3f, .12f).Ring(.13f + late, 2650 * q, 13, .5f).Ring(.135f + late, 3560 * q, 15, .26f); break;
            // A big shield, knocked on the rim. On an order it is set down on the ground first.
            case UnitKind.Shieldbearer: t.Ring(0, 610 * q, 15, .55f).Ring(0, 1430 * q, 20, .5f).Ring(0, 2760 * q, 16, .65f).Hiss(0, 1400, 5000, 180, .7f).Tone(0, 160, 96, 40, 34, .7f, .001f, .3f); if (!told) t.Ring(.18f + late, 575 * q, 13, .5f).Ring(.18f + late, 1360 * q, 18, .4f).Ring(.18f + late, 2610 * q, 17, .5f).Hiss(.18f + late, 1400, 5000, 200, .4f); break;
            // A pick on stone.
            case UnitKind.Worker: t.Ring(0, 1750 * q, 34, .6f).Tone(0, 520, 430, 40, 50, .5f, .0008f, .4f).Hiss(0, 1500, 5200, 200, .6f); if (!told) t.Ring(.15f + late, 1680 * q, 30, .45f).Tone(.15f + late, 480, 400, 40, 50, .4f, .0008f, .4f); break;
            // A full barrel, slapped with a flat hand: its hoops ring, and what is in it hisses a little.
            case UnitKind.Keg: t.Tone(0, 178 * q, 132, 30, 17, 1f, .002f, .55f).Tone(0, 415 * q, 392 * q, 20, 20, .5f, .002f).Hiss(0, 500, 1800, 90, .5f).Ring(0, 2870 * q, 18, .8f).Hiss(told ? .03f : .12f, 2600, 6800, told ? 16 : 11, .55f, .03f); if (!told) t.Tone(.15f + late, 196 * q, 147, 30, 17, .7f, .002f, .55f).Ring(.15f + late, 3130 * q, 22, .6f); break;
            // A few links of chain run through the hand.
            case UnitKind.Harpooner: { int n = told ? 4 : 7; for (int k = 0; k < n; k++) t.Ring(k * (told ? .03f : .042f) + t.R(0, .008f), (1900 + 95 * k) * q, 44, .5f - .03f * k).Hiss(k * (told ? .03f : .042f), 1800, 6000, 260, .3f); if (told) t.Ring(.005f, 900 * q, 24, .3f); break; }
            // Two little glasses that touch.
            case UnitKind.Medic: t.Tone(0, 1174.7f * q, 1174.7f * q, 0, 15, .5f, .003f, .25f).Tone(0, 3240 * q, 3240 * q, 0, 34, .12f, .002f).Hiss(0, 1800, 5000, 240, .2f).Tone(0, 587.3f * q, 587.3f * q, 0, 18, .3f, .004f, .1f); t.Tone(.11f + late, (told ? 1174.7f : 1760) * q, (told ? 1174.7f : 1760) * q, 0, 13, .5f, .003f, .25f); break;
            // A switch, and a hum that comes up behind it.
            case UnitKind.Jammer: t.Ring(0, 2320 * q, 32, .6f).Hiss(0, 1500, 5500, 230, .6f).Brass(.02f, told ? .2f : .36f, x => 220 * q * (1 + (told ? .02f : .5f) * Ease(x / .25f)), x => Ease(x / .05f) * (1 - Ease((x - (told ? .07f : .16f)) / .13f)), .5f, 5200, .85f, 58); break;
        }
    }
}

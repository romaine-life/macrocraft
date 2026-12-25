using System.Globalization;
namespace Macrocraft.Sim;

/// <summary>Which colours a player tells apart best.</summary>
public enum Eyes { Usual, RedGreen, BlueYellow }

/// <summary>What one side is painted with: shoulders and bases, cloth, lamps, the rim of the base, and the band on its flags.</summary>
public sealed record SidePaint(string Team, string Cloth, string Lamp, string Rim, string Band);

/// <summary>
/// The colours that mean something: whose it is, how it is doing, and which package key it is on. One set for each kind of eyes.
/// The tests look at every set the way its players see it, and fail if two colours that must be told apart come too close.
/// </summary>
/// <param name="Map">A little brighter, for small marks on a dark map. Yours, then theirs.</param>
/// <param name="Pale">For numbers and names in a side's colour.</param>
/// <param name="Fair">Health between good and bad.</param>
/// <param name="Alarm">Painted on the ground where it is about to hurt.</param>
/// <param name="Keys">The four package keys, in order.</param>
public sealed record Palette(string Mine, string Theirs, string[] Map, string[] Pale, string Good, string Fair, string Bad, string Alarm, string[] Keys, SidePaint Ours, SidePaint Foes)
{
    /// <summary>These stay as they are for everyone: chosen or switched on, and no package.</summary>
    public const string Accent = "f0b545", NoPackage = "93a1ac";

    static readonly Palette[] Sets =
    [
        new("3f8fe0", "dc5a34", ["5aa9f5", "ff6b45"], ["8fc4ff", "ff9d7c"], "7cc576", "d9b64a", "e8694a", "ff4a26", ["56cdb9", "b79cf2", "ee90b5", "d9cb8c"],
            new("2463bd", "26364d", "8fd6ff", "2b7de6", "3b8eea"), new("c2401a", "4c241b", "ff9a48", "e04c18", "e8501c")),
        // Red looks dark and green looks yellow, so nothing leans on either: their side turns from red to a bright orange, and good health is pale blue-green.
        new("3f86f0", "e8701a", ["5a9dff", "ff7f2a"], ["8fbcff", "ffb072"], "9defd8", "d8bd55", "e0602a", "ff6a1a", ["bbfcfa", "b99cfd", "e3b4c0", "f3ea8d"],
            new("1f5fd6", "22355a", "9ad8ff", "2f82f5", "3b8eea"), new("d4660c", "573313", "ffc04a", "f27c14", "f0791a")),
        // Blue looks green and yellow looks pink, so their side is a clear red, and good health a green that is far lighter than your blue.
        new("3f8fe0", "e04a35", ["55a4f5", "ff5a48"], ["8fc4ff", "ff9a8a"], "94f28a", "e0c45a", "e25550", "ff4a3a", ["56f1ef", "cfaefb", "c77598", "f6fcb2"],
            new("2463bd", "26364d", "8fd6ff", "2b7de6", "3b8eea"), new("c22a20", "4c1f1d", "ff8a6a", "e83628", "e83a2a")),
    ];
    public static Palette Of(Eyes e) => Sets[Math.Clamp((int)e, 0, Sets.Length - 1)];

    // ------------------------------------------------------------------ how it looks to other eyes

    /// <summary>What is missing in the eye.</summary>
    public enum Sight { Full, NoRed, NoGreen, NoBlue }
    /// <summary>Whom each set is made for. Everyone should still find it clear with full sight.</summary>
    public static Sight[] MadeFor(Eyes e) => e switch { Eyes.RedGreen => [Sight.Full, Sight.NoRed, Sight.NoGreen], Eyes.BlueYellow => [Sight.Full, Sight.NoBlue], _ => [Sight.Full] };

    // Machado, Oliveira and Fernandes 2009, for eyes that lack one kind of cone. They work on light, not on the numbers of a screen.
    static readonly double[][] Loss = [[1, 0, 0, 0, 1, 0, 0, 0, 1], [.152286, 1.052583, -.204868, .114503, .786281, .099216, -.003882, -.048116, 1.051998], [.367322, .860646, -.227968, .280085, .672501, .047413, -.011820, .042940, .968881], [1.255528, -.076749, -.178779, -.078411, .930809, .147602, .004733, .691367, .303900]];
    /// <summary>How different two colours look, about 100 from black to white. Below 5 nobody is sure at a glance.</summary>
    public static double Apart(string a, string b, Sight s)
    {
        var (p, q) = (Seen(a, s), Seen(b, s)); return 100 * Math.Sqrt((p.L - q.L) * (p.L - q.L) + (p.A - q.A) * (p.A - q.A) + (p.B - q.B) * (p.B - q.B));
    }
    static (double L, double A, double B) Seen(string hex, Sight s)
    {
        double Light(int i) { double c = int.Parse(hex.AsSpan(i * 2, 2), NumberStyles.HexNumber) / 255.0; return c <= .04045 ? c / 12.92 : Math.Pow((c + .055) / 1.055, 2.4); }
        double r = Light(0), g = Light(1), b = Light(2); var m = Loss[(int)s]; double In(int row) => Math.Clamp(m[row] * r + m[row + 1] * g + m[row + 2] * b, 0, 1); (r, g, b) = (In(0), In(3), In(6));
        double l = Math.Cbrt(.4122214708 * r + .5363325363 * g + .0514459929 * b), n = Math.Cbrt(.2119034982 * r + .6806995451 * g + .1073969566 * b), o = Math.Cbrt(.0883024619 * r + .2817188376 * g + .6299787005 * b);
        return (.2104542553 * l + .7936177850 * n - .0040720468 * o, 1.9779984951 * l - 2.4285922050 * n + .4505937099 * o, .0259040371 * l + .7827717662 * n - .8086757660 * o);
    }
}

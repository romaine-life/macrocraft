using Macrocraft.Game; using System.Numerics; using System.Text.RegularExpressions;

/// <summary>What a list of numbers per sound does not show: whether two sounds can be told apart, whether one stops as if cut off, and whether the game asks for one that does not exist.</summary>
static class SoundCheck
{
    /// <summary>Notes that stop dead: a sound that falls 15 dB or more within 6 ms while it is loud, and stays down.</summary>
    public static string Chop(float[] d)
    {
        int q = Synth.Hz / 500, w = Synth.Hz * 8 / 1000; var e = new List<double>(); for (int i = 0; i + w < d.Length; i += q) { double s = 0; for (int j = i; j < i + w; j++) s += d[j] * (double)d[j]; e.Add(Math.Sqrt(s / w)); } if (e.Count < 48) return ""; double top = Math.Max(1e-9, e.Max()); var db = e.Select(x => 20 * Math.Log10(x / top + 1e-9)).ToList();
        for (int i = 30; i < db.Count - 16; i++) { double down = db[i] - db.GetRange(i + 5, 10).Max(); if (db[i] > -12 && down >= 15) return $"stops dead after {i * 2} ms (by {down:0} dB)"; } return "";
    }

    /// <summary>The loudness in 32 bands of pitch, a hundred times a second.</summary>
    static double[][] Picture(float[] d, double gain)
    {
        const int N = 512, Hop = 441; var edges = Enumerable.Range(0, 33).Select(i => 60 * Math.Pow(16000 / 60.0, i / 32.0)).ToArray(); int frames = (d.Length + N) / Hop + 1; var r = new double[frames][]; var x = new Complex[N];
        for (int f = 0; f < frames; f++)
        {
            for (int i = 0; i < N; i++) { int at = f * Hop - N / 2 + i; x[i] = at >= 0 && at < d.Length ? d[at] * gain * (.5 - .5 * Math.Cos(Math.Tau * i / N)) / (N / 2) : 0; } Fft(x); r[f] = new double[32];
            for (int b = 0; b < 32; b++) { double p = 0; for (int k = 0; k <= N / 2; k++) { double hz = k * Synth.Hz / (double)N; if (hz >= edges[b] && hz < Math.Max(edges[b + 1], edges[b] + 90)) p += x[k].Real * x[k].Real + x[k].Imaginary * x[k].Imaginary; } r[f][b] = 10 * Math.Log10(p + 1e-12); }
        }
        return r;
    }
    static void Fft(Complex[] a)
    {
        int n = a.Length; for (int i = 1, j = 0; i < n; i++) { int bit = n >> 1; for (; (j & bit) != 0; bit >>= 1) j ^= bit; j ^= bit; if (i < j) (a[i], a[j]) = (a[j], a[i]); }
        for (int len = 2; len <= n; len <<= 1) { var step = Complex.FromPolarCoordinates(1, -Math.Tau / len); for (int i = 0; i < n; i += len) { var w = Complex.One; for (int k = 0; k < len / 2; k++) { var u = a[i + k]; var v = a[i + k + len / 2] * w; a[i + k] = u + v; a[i + k + len / 2] = u - v; w *= step; } } }
    }
    /// <summary>How far apart two sounds are with the same energy, in dB: the mean difference over every moment and pitch where either of them can be heard. Two takes of one sound are 1 to 5 apart.</summary>
    public static double Apart(float[] a, float[] b)
    {
        int n = Math.Max(a.Length, b.Length); float[] Long(float[] x) { var r = new float[n]; x.CopyTo(r, 0); return r; } double Level(float[] x) => 1 / Math.Sqrt(Math.Max(1e-12, x.Sum(v => v * (double)v))); var A = Picture(Long(a), Level(a)); var B = Picture(Long(b), Level(b)); double top = Math.Max(A.Max(f => f.Max()), B.Max(f => f.Max())), sum = 0; int m = 0;
        for (int f = 0; f < A.Length; f++) for (int k = 0; k < 32; k++) if (A[f][k] > top - 40 || B[f][k] > top - 40) { sum += Math.Abs(Math.Max(A[f][k], top - 45) - Math.Max(B[f][k], top - 45)); m++; } return sum / Math.Max(1, m);
    }

    public static readonly string[] Attacks = ["shot", "cannon", "melee", "bash", "slash", "pick", "lob", "throw", "hooked"], Warnings = ["trouble", "besieged", "notice"];
    /// <summary>Every pair of a group, and those that are closer than ten.</summary>
    static int Pairs(Dictionary<string, float[]> bank, string[] who, string what)
    {
        int bad = 0; Console.WriteLine($"\nHow far apart {what} are, in dB (two takes of one sound: 1 to 5)\n{"",-10}" + string.Concat(who.Select(n => $"{n,10}"))); for (int i = 0; i < who.Length; i++) { Console.Write($"{who[i],-10}"); for (int j = 0; j < i; j++) { double d = Apart(bank[who[i]], bank[who[j]]); if (d < 10) bad++; Console.Write($"{(d < 10 ? "!" : "") + d.ToString("0.0"),10}"); } Console.WriteLine(); }
        if (bad > 0) Console.WriteLine($"  WRONG: {bad} pairs are less than 10 dB apart"); return bad;
    }

    public static int All(List<Synth.Sound> all, string root)
    {
        int bad = 0; void Fail(string s) { bad++; Console.WriteLine("  WRONG: " + s); } var bank = all.GroupBy(s => Synth.Name(s)).ToDictionary(g => g.Key, g => g.First().Data); bad += Pairs(bank, Attacks, "the weapons") + Pairs(bank, Warnings, "the warnings"); Console.WriteLine();
        foreach (var g in all.GroupBy(s => Synth.Name(s))) { foreach (var s in g) if (Chop(s.Data) is { Length: > 0 } c) Fail($"{s.Name} {c}"); if (Synth.List.All(x => x.Name != g.Key)) Fail($"{g.Key} is missing on the Listen page (game/SoundList.cs)"); }
        foreach (var s in Synth.Strokes()) { string n = s.Name.TrimEnd('1', '2', '3', '4'); bank.TryAdd(n, s.Data); if (Synth.List.All(x => x.Name != n)) Fail($"{n} is missing on the Listen page (game/SoundList.cs)"); }
        foreach (var x in Synth.List) if (!bank.ContainsKey(x.Name)) Fail($"the Listen page has \"{x.Name}\", and there is no such sound");
        // Every name the game plays, read from its code: a sound that does not exist would only be silence.
        int asked = 0; if (Directory.Exists(root)) foreach (var file in Directory.GetFiles(root, "*.cs")) { string code = File.ReadAllText(file); bool view = code.Contains("partial class BattleView"); foreach (Match call in Regex.Matches(code, view ? @"\b(?:Sfx\.Play|Sfx\.Among|Say)\(([^;\n]*)" : @"\bSfx\.(?:Play|Among)\(([^;\n]*)")) { var arg = call.Groups[1].Value; foreach (Match name in Regex.Matches(arg.Split(',')[0], @"(?<![=!]= )""([a-z]+)""")) { asked++; if (!bank.ContainsKey(name.Groups[1].Value)) Fail($"{Path.GetFileName(file)} plays \"{name.Groups[1].Value}\", and there is no such sound"); } } }
        foreach (Macrocraft.Sim.EvKind k in Enum.GetValues<Macrocraft.Sim.EvKind>()) foreach (Macrocraft.Sim.UnitKind u in Enum.GetValues<Macrocraft.Sim.UnitKind>()) if (FightSound.Of(k, u, 0) is { } cue && !bank.ContainsKey(cue.Name)) Fail($"a {u} makes \"{cue.Name}\", and there is no such sound");
        Console.WriteLine($"The code of the game names a sound {asked} times."); if (asked < 60) Fail("the names in the code were not found: is this run from the root of the repository?"); return bad;
    }
}

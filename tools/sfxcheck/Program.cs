using Macrocraft.Game;
// Measures every generated sound: level, clipping, clicks at either end, offset, and where its energy sits.
// Usage: dotnet run --project tools/sfxcheck [folder to write .wav files to]
//        dotnet run --project tools/sfxcheck -- sounds [folder]   the same without the music, which takes the longest
//        dotnet run --project tools/sfxcheck -- mix FILE.wav   the level of a recording made with the "hear" step of tools/playtest.sh, second by second
if (args.Length == 2 && args[0] == "mix") return Mix(args[1]);
if (args.Length > 0 && args[0] == "calls") return CallCheck.Calls(args.Length > 1 ? args[1] : ""); if (args.Length == 2 && args[0] == "heard") return CallCheck.Heard(args[1]); // The calls of packages: see Calls.cs.
bool quick = args.Length > 0 && args[0] == "sounds"; if (quick) args = args[1..];
int bad = 0; Console.WriteLine($"{"sound",-15}{"ms",6}{"peak",7}{"loud",7}{"aim",6}{"start",8}{"end",8}{"offset",9}{"<150Hz",8}{"-600",6}{"-2.5k",7}{">2.5k",7}{"tail ms",9}");
var sounds = Synth.All().ToList(); foreach (var s in sounds)
{
    var d = s.Data; float peak = d.Max(MathF.Abs), loud = Synth.Loudest(d), dc = MathF.Abs(d.Average()); float start = d.Take(4).Max(MathF.Abs), end = d.TakeLast(4).Max(MathF.Abs); var why = new List<string>();
    // Share of energy per band, from one-bin transforms spread evenly over a log scale.
    var bands = new double[4]; for (double f = 40; f < 14000; f *= 1.06) { double re = 0, im = 0; for (int i = 0; i < d.Length; i++) { double a = Math.Tau * f * i / Synth.Hz; re += d[i] * Math.Cos(a); im += d[i] * Math.Sin(a); } bands[f < 150 ? 0 : f < 600 ? 1 : f < 2500 ? 2 : 3] += (re * re + im * im) * f; }
    double sum = bands.Sum();
    if (d.Any(x => !float.IsFinite(x))) why.Add("not a number"); if (peak > .9f) why.Add("too close to clipping"); if (loud < s.Loud * .8f || loud > s.Loud * 1.1f) why.Add("off its level"); if (start > .02f || end > .01f) why.Add("clicks at an end"); if (dc > .004f) why.Add("offset");
    if (bands.Max() / sum > .985) why.Add("all in one band"); if (why.Count > 0) bad++;
    Console.WriteLine($"{s.Name,-15}{d.Length * 1000 / Synth.Hz,6}{peak,7:0.00}{loud,7:0.000}{s.Loud,6:0.00}{start,8:0.0000}{end,8:0.0000}{dc,9:0.00000}{bands[0] / sum,8:P0}{bands[1] / sum,6:P0}{bands[2] / sum,7:P0}{bands[3] / sum,7:P0}{Tail(d),9}  {string.Join(", ", why)}");
    if (args.Length > 0) { Directory.CreateDirectory(args[0]); using var w = new BinaryWriter(File.Create(Path.Combine(args[0], s.Name + ".wav"))); w.Write("RIFF"u8); w.Write(36 + d.Length * 2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Synth.Hz); w.Write(Synth.Hz * 2); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(d.Length * 2); foreach (float x in d) w.Write((short)(x * 32767)); }
}
bad += SoundCheck.All(sounds, "game"); Console.WriteLine(bad == 0 ? "All sounds pass." : $"{bad} things are wrong with the sounds."); if (quick) return bad == 0 ? 0 : 1;

// The music: is it in the key it should be, is the right chord under each bar, does it join up, and does it leave room.
var clock = System.Diagnostics.Stopwatch.StartNew(); var music = Score.All().ToList(); Console.WriteLine($"\nMusic, written in {clock.Elapsed.TotalSeconds:0.0} s");
Console.WriteLine($"{"piece",-9}{"secs",6}{"peak",7}{"loud",7}{"aim",7}{"quiet",7}  {"key",-9}{"in key",7}{"chords",9}{"tune",7}{"seam",7}{"sides",7}{"<150Hz",8}{"-600",6}{"-2.5k",7}{">2.5k",7}");
string[] names = ["C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B"]; int wrong = 0;
foreach (var m in music)
{
    var why = new List<string>(); int n = m.L.Length; var mono = new float[n]; float peak = 0; double el = 0, er = 0, em = 0; for (int i = 0; i < n; i++) { mono[i] = (m.L[i] + m.R[i]) / 2; peak = Math.Max(peak, Math.Max(Math.Abs(m.L[i]), Math.Abs(m.R[i]))); el += m.L[i] * (double)m.L[i]; er += m.R[i] * (double)m.R[i]; em += mono[i] * (double)mono[i]; }
    var (loud, quiet) = Level(m); double sides = 10 * Math.Log10(el / er);
    if (m.L.Concat(m.R).Any(x => !float.IsFinite(x))) why.Add("not a number"); if (peak > .9f) why.Add("too close to clipping"); if (Math.Abs(loud / m.Loud - 1) > .08) why.Add("off its level"); if (Math.Abs(sides) > 1.5) why.Add("leans to one side"); if (em < (el + er) / 2 * .4) why.Add("thin on one speaker"); if (Math.Abs(mono.Average()) > .002) why.Add("offset");
    // Where a loop joins: the step between its last and first sample, against the biggest steps inside it, and any sudden change in level against the other bar lines.
    string seam = "-"; if (m.Loops)
    {
        float step = Math.Abs(mono[0] - mono[^1]); var steps = new List<float>(); for (int i = 1; i < n; i += 7) steps.Add(Math.Abs(mono[i] - mono[i - 1])); steps.Sort(); float usual = steps[(int)(steps.Count * .999)]; double jump = Jump(mono, 0); double worst = 0; for (double t = m.Bar; t < n / (double)Score.Hz - .5; t += m.Bar) worst = Math.Max(worst, Jump(mono, (int)(t * Score.Hz)));
        if (step > usual * 1.5f) why.Add("clicks where it joins"); if (m.Chords.Length > 0 && jump > worst + 3) why.Add("jumps where it joins"); seam = $"{step / usual:0.00}";
    }
    else if (Math.Max(Math.Abs(mono[0]), Math.Abs(mono[^1])) > .004) why.Add("clicks at an end");
    string key = "-", fits = "-", match = "-"; if (m.Chords.Length > 0)
    {
        int bars = m.Chords.Length, len = (int)(m.Bar * Score.Hz); var all = new double[12]; int right = 0, asked = 0;
        for (int b = 0; b < bars; b++)
        {
            int from = (int)Math.Round(b * m.Bar * Score.Hz); var c = Chroma(mono, from, Math.Min(len, n - from)); for (int k = 0; k < 12; k++) all[k] += c[k]; var want = m.Chords[b]; if (want.Contains(2) && want.Contains(4) && want.Contains(9)) continue; asked++;
            // The three notes that ring loudest together should be the chord that was asked for.
            var (root, minor) = Triad(c); int third = (root + (minor ? 3 : 4)) % 12, fifth = (root + 7) % 12; if (want.Contains(root) && want.Contains(third) && want.Contains(fifth)) right++;
        }
        var (kr, km) = Key(all); key = names[kr] + (km ? " minor" : " major"); double share = (km ? new[] { 0, 2, 3, 5, 7, 8, 10, 11 } : [0, 2, 4, 5, 7, 9, 11]).Sum(x => all[(2 + x) % 12]) / all.Sum(); fits = $"{share:P0}"; match = $"{right}/{asked}"; bool drums = m.Name == "battle2";
        if (!drums && (kr != 2 || km != (m.Name != "won"))) why.Add("not in D"); if (!drums && share < .9) why.Add("notes out of key"); if (!drums && right < asked * .85) why.Add("wrong chords"); if (drums) key = fits = match = "-";
    }
    // Each note of the tune should ring louder than every other note near it at that moment.
    string heard = "-"; if (m.Tune.Length > 0) { int clear = 0; foreach (var (at, len, note) in m.Tune) { int from = (int)(at * Score.Hz), l = Math.Min((int)(Math.Min(len, 1.2) * Score.Hz), n - from); double mine = Tone(mono, from, l, note), other = 0; for (int q = 55; q <= 76; q++) if (Math.Abs(q - note) > .5) other = Math.Max(other, Tone(mono, from, l, q)); if (mine > other) clear++; } heard = $"{clear}/{m.Tune.Length}"; if (clear < m.Tune.Length * .8) why.Add("tune is buried"); }
    var band = new double[4]; System.Threading.Tasks.Parallel.For(0, 68, q => { double f = 40 * Math.Pow(1.09, q), re = 0, im = 0, w = Math.Tau * f / Score.Hz, cr = Math.Cos(w), ci = Math.Sin(w), x = 1, y = 0; for (int i = 0; i < n; i++) { re += mono[i] * x; im += mono[i] * y; double nx = x * cr - y * ci; y = x * ci + y * cr; x = nx; } lock (band) band[f < 150 ? 0 : f < 600 ? 1 : f < 2500 ? 2 : 3] += (re * re + im * im) * f; }); double tot = band.Sum();
    if (why.Count > 0) wrong++; Console.WriteLine($"{m.Name,-9}{n / (double)Score.Hz,6:0.0}{peak,7:0.00}{loud,7:0.000}{m.Loud,7:0.000}{quiet,7:0.000}  {key,-9}{fits,7}{match,9}{heard,7}{seam,7}{sides,6:0.0} {band[0] / tot,8:P0}{band[1] / tot,6:P0}{band[2] / tot,7:P0}{band[3] / tot,7:P0}  {string.Join(", ", why)}");
    if (args.Length > 0) { using var w = new BinaryWriter(File.Create(Path.Combine(args[0], "music-" + m.Name + ".wav"))); w.Write("RIFF"u8); w.Write(36 + n * 4); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(Score.Hz); w.Write(Score.Hz * 4); w.Write((short)4); w.Write((short)16); w.Write("data"u8); w.Write(n * 4); for (int i = 0; i < n; i++) { w.Write((short)(m.L[i] * 32767)); w.Write((short)(m.R[i] * 32767)); } }
}
var layers = music.Where(m => m.Name.StartsWith("battle")).ToList(); float top = 0; for (int i = 0; i < layers[0].L.Length; i++) top = Math.Max(top, Math.Max(Math.Abs(layers.Sum(m => m.L[i])), Math.Abs(layers.Sum(m => m.R[i])))); bool same = layers.All(m => m.L.Length == layers[0].L.Length);
Console.WriteLine($"All battle layers together peak at {top:0.00}, and {(same ? "are" : "ARE NOT")} the same length."); if (top > .98f || !same) wrong++;
Console.WriteLine(wrong == 0 ? "The music passes." : $"{wrong} pieces fail."); return bad + wrong == 0 ? 0 : 1;

static (double Loud, double Quiet) Level(Score.Piece m) { int w = Math.Min(m.L.Length, Score.Hz * 3); double sum = 0, best = 0, least = double.MaxValue; for (int i = 0; i < m.L.Length; i++) { sum += (m.L[i] * (double)m.L[i] + m.R[i] * (double)m.R[i]) / 2; if (i >= w) sum -= (m.L[i - w] * (double)m.L[i - w] + m.R[i - w] * (double)m.R[i - w]) / 2; if (i >= w - 1) { best = Math.Max(best, sum); least = Math.Min(least, sum); } } return (Math.Sqrt(best / w), Math.Sqrt(Math.Max(0, least) / w)); }
// How much louder the 60 ms after a point are than the 60 ms before it, in dB.
static double Jump(float[] x, int at) { int w = Score.Hz * 6 / 100, n = x.Length; double a = 1e-12, b = 1e-12; for (int i = 0; i < w; i++) { double p = x[((at - 1 - i) % n + n) % n], q = x[(at + i) % n]; a += p * p; b += q * q; } return Math.Abs(10 * Math.Log10(b / a)); }
static double Tone(float[] x, int from, int len, double note) { double f = 440 * Math.Pow(2, (note - 69) / 12), w = Math.Tau * f / Score.Hz, k = 2 * Math.Cos(w), s1 = 0, s2 = 0; for (int i = 0; i < len; i++) { double h = .5 - .5 * Math.Cos(Math.Tau * i / len), s = x[from + i] * h + k * s1 - s2; s2 = s1; s1 = s; } return Math.Sqrt(Math.Max(0, s1 * s1 + s2 * s2 - k * s1 * s2)); }
// Energy of each of the twelve notes, from E2 to B5.
static double[] Chroma(float[] x, int from, int len) { var c = new double[12]; System.Threading.Tasks.Parallel.For(40, 84, note => { double f = 440 * Math.Pow(2, (note - 69) / 12.0), w = Math.Tau * f / Score.Hz, k = 2 * Math.Cos(w), s1 = 0, s2 = 0; for (int i = 0; i < len; i++) { double h = .5 - .5 * Math.Cos(Math.Tau * i / len), s = x[from + i] * h + k * s1 - s2; s2 = s1; s1 = s; } double e = Math.Sqrt(Math.Max(0, s1 * s1 + s2 * s2 - k * s1 * s2)); lock (c) c[note % 12] += e; }); return c; }
static (int Root, bool Minor) Triad(double[] c) { (int, bool) best = default; double most = -1; for (int r = 0; r < 12; r++) foreach (bool minor in new[] { false, true }) { double s = c[r] * 1.1 + c[(r + (minor ? 3 : 4)) % 12] + c[(r + 7) % 12]; if (s > most) { most = s; best = (r, minor); } } return best; }
// The key whose usual spread of notes is most like this one (Krumhansl's profiles).
static (int Root, bool Minor) Key(double[] c)
{
    double[] maj = [6.35, 2.23, 3.48, 2.33, 4.38, 4.09, 2.52, 5.19, 2.39, 3.66, 2.29, 2.88], min = [6.33, 2.68, 3.52, 5.38, 2.60, 3.53, 2.54, 4.75, 3.98, 2.69, 3.34, 3.17]; (int, bool) best = default; double most = -9;
    for (int r = 0; r < 12; r++) foreach (bool m in new[] { false, true }) { var p = m ? min : maj; double ma = c.Average(), mp = p.Average(), s = 0, a = 0, b = 0; for (int i = 0; i < 12; i++) { double u = c[(r + i) % 12] - ma, v = p[i] - mp; s += u * v; a += u * u; b += v * v; } s /= Math.Sqrt(a * b); if (s > most) { most = s; best = (r, m); } } return best;
}
// How long until the sound stays 20 dB under its loudest 10 ms.
static int Tail(float[] d) { int w = Synth.Hz / 100; var e = d.Chunk(w).Select(c => Math.Sqrt(c.Average(x => (double)x * x))).ToArray(); double top = e.Max(); return (Array.FindLastIndex(e, x => x > top * .1) + 1) * 10; }
static int Mix(string file)
{
    var b = File.ReadAllBytes(file); int channels = BitConverter.ToInt16(b, 22), hz = BitConverter.ToInt32(b, 24), bits = BitConverter.ToInt16(b, 34), at = 12; while (b[at] != 'd' || b[at + 1] != 'a') at += 8 + BitConverter.ToInt32(b, at + 4); int size = Math.Min(BitConverter.ToInt32(b, at + 4), b.Length - at - 8); at += 8;
    if (bits != 16) { Console.WriteLine($"{bits} bits, expected 16"); return 1; } int n = size / 2 / channels; int full = 0;
    for (int s = 0; s * hz < n; s++) { double sum = 0; float top = 0; int end = Math.Min(n, (s + 1) * hz); for (int i = s * hz; i < end; i++) for (int c = 0; c < channels; c++) { float x = BitConverter.ToInt16(b, at + (i * channels + c) * 2) / 32768f; sum += x * x; top = Math.Max(top, Math.Abs(x)); if (Math.Abs(x) > .995f) full++; } double rms = Math.Sqrt(sum / Math.Max(1, (end - s * hz) * channels)); Console.WriteLine($"{s,4} s  level {20 * Math.Log10(rms + 1e-6),6:0.0} dB  peak {top:0.00}  {new string('#', (int)Math.Clamp((20 * Math.Log10(rms + 1e-6) + 60) * .8, 0, 50))}"); }
    Console.WriteLine($"{n / (double)hz:0.0} s, {full} samples at full scale"); return full > 20 ? 1 : 0;
}

using Macrocraft.Game;
// Measures every generated sound: level, clipping, clicks at either end, offset, and where its energy sits.
// Usage: dotnet run --project tools/sfxcheck [folder to write .wav files to]
int bad = 0; Console.WriteLine($"{"sound",-10}{"ms",6}{"peak",7}{"loud",7}{"aim",6}{"start",8}{"end",8}{"offset",9}{"<150Hz",8}{"-600",6}{"-2.5k",7}{">2.5k",7}{"tail ms",9}");
foreach (var s in Synth.All())
{
    var d = s.Data; float peak = d.Max(MathF.Abs), loud = Synth.Loudest(d), dc = MathF.Abs(d.Average()); float start = d.Take(4).Max(MathF.Abs), end = d.TakeLast(4).Max(MathF.Abs); var why = new List<string>();
    // Share of energy per band, from one-bin transforms spread evenly over a log scale.
    var bands = new double[4]; for (double f = 40; f < 14000; f *= 1.06) { double re = 0, im = 0; for (int i = 0; i < d.Length; i++) { double a = Math.Tau * f * i / Synth.Hz; re += d[i] * Math.Cos(a); im += d[i] * Math.Sin(a); } bands[f < 150 ? 0 : f < 600 ? 1 : f < 2500 ? 2 : 3] += (re * re + im * im) * f; }
    double sum = bands.Sum();
    if (d.Any(x => !float.IsFinite(x))) why.Add("not a number"); if (peak > .9f) why.Add("too close to clipping"); if (loud < s.Loud * .8f || loud > s.Loud * 1.1f) why.Add("off its level"); if (start > .02f || end > .01f) why.Add("clicks at an end"); if (dc > .004f) why.Add("offset");
    if (bands.Max() / sum > .985) why.Add("all in one band"); if (why.Count > 0) bad++;
    Console.WriteLine($"{s.Name,-10}{d.Length * 1000 / Synth.Hz,6}{peak,7:0.00}{loud,7:0.000}{s.Loud,6:0.00}{start,8:0.0000}{end,8:0.0000}{dc,9:0.00000}{bands[0] / sum,8:P0}{bands[1] / sum,6:P0}{bands[2] / sum,7:P0}{bands[3] / sum,7:P0}{Tail(d),9}  {string.Join(", ", why)}");
    if (args.Length > 0) { Directory.CreateDirectory(args[0]); using var w = new BinaryWriter(File.Create(Path.Combine(args[0], s.Name + ".wav"))); w.Write("RIFF"u8); w.Write(36 + d.Length * 2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Synth.Hz); w.Write(Synth.Hz * 2); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(d.Length * 2); foreach (float x in d) w.Write((short)(x * 32767)); }
}
Console.WriteLine(bad == 0 ? "All sounds pass." : $"{bad} sounds fail."); return bad == 0 ? 0 : 1;
// How long until the sound stays 20 dB under its loudest 10 ms.
static int Tail(float[] d) { int w = Synth.Hz / 100; var e = d.Chunk(w).Select(c => Math.Sqrt(c.Average(x => (double)x * x))).ToArray(); double top = e.Max(); return (Array.FindLastIndex(e, x => x > top * .1) + 1) * 10; }

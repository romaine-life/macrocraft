using Macrocraft.Game; using Macrocraft.Sim; using System.Globalization; using System.Numerics;

/// <summary>
/// Measures the calls of packages, because nobody who builds them can listen: pitch of every note, length, clicks, how loud they are beside everything else, and whether two packages can be told apart.
/// dotnet run --project tools/sfxcheck -- calls [folder for .wav files]
/// dotnet run --project tools/sfxcheck -- heard FILE.wav     finds every call again in a recording of the whole game (made with the "hear FILE" and "hear" steps of tools/playtest.sh, which also writes FILE.wav.calls)
/// </summary>
static class CallCheck
{
    const int Hz = Synth.Hz; static readonly string[] Names = ["C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B"];
    static string Say(int note) => note == 0 ? "-" : Names[note % 12] + (note / 12 - 1); static double Db(double x) => 20 * Math.Log10(Math.Max(1e-9, x));
    static string Say(PackageCall c) => string.Join(' ', c.Notes.Select(Say)) + (c.Broken ? " cut" : c.Apart ? " apart" : "") + (c.Place == 1 ? " +low" : c.Place == 2 ? " +low late" : "");
    static List<Package> All() => [.. Packages.Starter(), Packages.Guard(), Packages.LongLeash(), Packages.TimidKite()];

    public static int Calls(string folder)
    {
        int bad = 0; void Fail(string s) { bad++; Console.WriteLine("  WRONG: " + s); }
        Console.WriteLine($"{"package",-20}{"its call",-24}{"pitch off by (cents)",-24}{"lasts",7}{"level",7}{"peak",6}{"start",8}{"end",8}{"join",7}{"held 3 s",10}");
        foreach (var (name, c) in All().Select(p => (p.Name, PackageCall.Of(p))).Append((Name: "Manual", C: PackageCall.Of(null))))
        {
            var (d, from, to) = FieldHorn.Blow(c); var off = c.Beats.Select((b, i) => (Cents: Off(d, b.At + .028f, Math.Min(b.Len - .035f, .15f), c.Notes[i]), i)).ToList(); float peak = d.Max(MathF.Abs), start = d.Take((int)(PackageCall.First * Hz) - 1).Max(MathF.Abs), end = d.TakeLast(3).Max(MathF.Abs);
            double lasts = Lasts(d), level = to > 0 ? Rms(d, from, to) : Rms(d, (int)(.09 * Hz), (int)(.135 * Hz)); string join = "-", held = "-";
            if (to > 0)
            {
                // The step from the last sample of the stretch back to its first, against the steps it usually takes there; and the level through three seconds of holding.
                float jump = Math.Abs(d[from] - d[to]), usual = 0; for (int i = from + 1; i < to; i++) usual = Math.Max(usual, Math.Abs(d[i] - d[i - 1])); join = $"{jump / usual:0.000}"; if (jump > usual * .05f) Fail($"{name} clicks where the held note goes round");
                var longer = Hold(d, from, to, 3); var steps = Enumerable.Range(0, 25).Select(i => Rms(longer, (int)((.45 + i * .1) * Hz), (int)((.55 + i * .1) * Hz))).ToList(); held = $"±{Db(steps.Max() / steps.Min()) / 2:0.00} dB"; if (Db(steps.Max() / steps.Min()) > .6) Fail($"{name} pumps while it is held");
            }
            Console.WriteLine($"{name,-20}{Say(c),-24}{string.Join(' ', off.Select(o => $"{o.Cents,5:+0.0;-0.0;0.0}")),-24}{lasts * 1000,4:0} ms{level,7:0.000}{peak,6:0.00}{start,8:0.0000}{end,8:0.0000}{join,7}{held,10}");
            if (off.Any(o => Math.Abs(o.Cents) > (c.Broken && o.i == 1 ? 60 : 20))) Fail(name + " is out of tune"); if (!c.Broken && lasts is < .46 or > .54) Fail(name + " does not last half a second"); if (peak > .9f || start > .0005f || end > .002f) Fail(name + " clicks or comes near clipping"); if (c.Notes.Any(n => !new[] { 0, 2, 4, 5, 7, 9, 10 }.Contains(n % 12))) Fail(name + " leaves D minor");
            if (folder != "") { Directory.CreateDirectory(folder); Save(Path.Combine(folder, name.Replace(' ', '-').ToLowerInvariant() + ".wav"), With(d, c.Broken)); if (to > 0) Save(Path.Combine(folder, name.Replace(' ', '-').ToLowerInvariant() + "-held.wav"), With(Hold(d, from, to, 1.5f), false)); }
        }
        foreach (var s in Synth.Strokes()) { float peak = s.Data.Max(MathF.Abs), loud = Synth.Loudest(s.Data), end = s.Data.TakeLast(4).Max(MathF.Abs); if (peak > .9f || loud < s.Loud * .8f || end > .01f) Fail(s.Name + " is off"); }

        // How loud things are when they reach the player, with every setting as it comes. Loudness as broadcasters measure it, over the loudest tenth of a second.
        var bank = Synth.All().Concat(Synth.Strokes()).GroupBy(s => s.Name).ToDictionary(g => g.Key, g => g.First().Data); const float set = .7f, call = .7f * .43f;
        (string What, float[] D, float Gain)[] mix = [("captain's horn goes up", bank["horn"], .95f * set), ("a hound's charge", bank["hound"], .52f * set), ("a ram's charge", bank["ram"], .52f * set), ("somebody through a gate", bank["gate"], .95f * set), ("warning: a squad is losing", bank["trouble"], .8f * set), ("warning: a squad is hit", bank["trouble"], .6f * set), ("warning: the base is attacked", bank["besieged"], .85f * set),
            ("the key, before calls", bank["package"], set), ("the key now, stroke only", bank["stroke1"], set), ("one rifle shot", bank["shot"], .42f * set), ("a shell lands", bank["boom"], .75f * set)];
        Console.WriteLine($"\n{"with the usual settings",-30}{"loudness",9}{"  loudest 50 ms",15}"); foreach (var (what, d, g) in mix) Console.WriteLine($"{what,-30}{Loudness(d, g),6:0.0} dB{Db(Synth.Loudest(d) * g),12:0.0} dB");
        var horns = All().Select(p => FieldHorn.Blow(PackageCall.Of(p)).Data).ToList(); double soft = horns.Min(d => Loudness(d, call)), hard = horns.Max(d => Loudness(d, call)); Console.WriteLine($"{"a call, all of them",-30}{soft:0.0} to {hard:0.0} dB{Db(Synth.Loudest(horns[0]) * call),10:0.0} dB");
        double warn = Loudness(bank["trouble"], .6f * set), horn = Loudness(bank["horn"], .95f * set), top = hard + Db(1 / .7); Console.WriteLine($"The loudest call is {warn - hard:0.0} dB under the quietest warning and {horn - hard:0.0} dB under a captain's horn. With the slider all the way up it is {warn - top:0.0} and {horn - top:0.0} dB."); if (warn - hard < 5 || horn - hard < 10 || warn - top < 1.5) Fail("a call is too loud");
        // The key has to feel as quick as before: when each reaches its first loud moment.
        double First(float[] d) { double most = 0; var e = new List<double>(); for (int i = 0; i + 88 < d.Length; i += 22) { double r = Rms(d, i, i + 88); e.Add(r); most = Math.Max(most, r); } return e.FindIndex(x => x > most * .25) * 22.0 / Hz * 1000; } Console.WriteLine($"A quarter of its full strength is there after {First(bank["stroke1"]):0.0} ms. Before calls it was {First(bank["package"]):0.0} ms.");

        // Any two packages, and those that share the keys of a fight.
        var tunes = All().Select(p => (p.Name, C: PackageCall.Of(p))).Append((Name: "Manual", C: PackageCall.Of(null))).ToList(); var pairs = new List<(float D, string A, string B)>(); for (int i = 0; i < tunes.Count; i++) for (int j = i + 1; j < tunes.Count; j++) pairs.Add((PackageCall.Unlike(tunes[i].C, tunes[j].C), tunes[i].Name, tunes[j].Name));
        Console.WriteLine($"\nHow long two calls of half a second differ. {pairs.Count} pairs, {pairs.Count(p => p.D < .001f)} the same, half of them differ for {pairs.OrderBy(p => p.D).ElementAt(pairs.Count / 2).D * 1000:0} ms or more. The closest:"); foreach (var p in pairs.OrderBy(p => p.D).Take(8)) Console.WriteLine($"  {p.D * 1000,4:0} ms  {p.A} / {p.B}");
        var near = Campaign.All.Concat(Challenges.All).SelectMany(f => f.Given.Append(null).SelectMany((a, i) => f.Given.Append(null).Skip(i + 1).Select(b => (D: PackageCall.Unlike(PackageCall.Of(a), PackageCall.Of(b)), A: a?.Name ?? "Manual", B: b?.Name ?? "Manual", f.Title)))).OrderBy(x => x.D).ToList(); Console.WriteLine($"On the keys of one fight the closest two differ for {near[0].D * 1000:0} ms: {near[0].A} / {near[0].B} in {near[0].Title}."); if (near[0].D < .1f) Fail("two packages of one fight sound too much alike");
        Console.WriteLine(bad == 0 ? "\nAll calls pass." : $"\n{bad} things are wrong."); return bad == 0 ? 0 : 1;
    }

    // ---------------------------------------------------------------- measuring

    static double Rms(float[] d, int from, int to) { double s = 0; from = Math.Max(0, from); to = Math.Min(d.Length, to); for (int i = from; i < to; i++) s += d[i] * (double)d[i]; return Math.Sqrt(s / Math.Max(1, to - from)); }
    /// <summary>When the sound has dropped to a hundredth of its strongest moment for good.</summary>
    static double Lasts(float[] d) { int w = Hz / 200; var e = Enumerable.Range(0, d.Length / w).Select(i => Rms(d, i * w, (i + 1) * w)).ToList(); double top = e.Max(); return (e.FindLastIndex(x => x > top * .01) + 1) * w / (double)Hz; }
    static double Tone(float[] x, int from, int len, double f) { double w = Math.Tau * f / Hz, k = 2 * Math.Cos(w), s1 = 0, s2 = 0; for (int i = 0; i < len && from + i < x.Length; i++) { double h = .5 - .5 * Math.Cos(Math.Tau * i / len), s = x[from + i] * h + k * s1 - s2; s2 = s1; s1 = s; } return Math.Sqrt(Math.Max(0, s1 * s1 + s2 * s2 - k * s1 * s2)) * 4 / len / Math.Sqrt(2); }
    /// <summary>All that sounds within the width of hearing round a pitch: about a sixth of an octave, by the formula of Glasberg and Moore.</summary>
    static double Around(float[] x, int from, int len, double f) { double wide = 24.7 * (4.37 * f / 1000 + 1), step = Hz / (double)len, sum = 1e-14; for (double p = f - wide / 2; p <= f + wide / 2; p += step) { double t = Tone(x, from, len, p); sum += t * t; } return Math.Sqrt(sum / 1.5); }
    /// <summary>How strongly a note and its overtones ring.</summary>
    static double Ring(float[] x, int from, int len, double f) { double s = 0; for (int k = 1; k <= 4; k++) s += Tone(x, from, len, f * k); return s; }
    /// <summary>How far the pitch that is really there lies from the one that was asked for, in hundredths of a semitone. It looks at every pitch within two octaves round it.</summary>
    static double Off(float[] x, float at, float secs, int note)
    {
        int from = (int)(at * Hz), len = (int)(secs * Hz); double want = FieldHorn.Pitch(note), best = 0, where = 0; for (double c = -1200; c <= 1200; c += 25) { double r = Ring(x, from, len, want * Math.Pow(2, c / 1200)); if (r > best) { best = r; where = c; } }
        for (double c = where - 25; c <= where + 25; c += 1) { double r = Ring(x, from, len, want * Math.Pow(2, c / 1200)); if (r > best) { best = r; where = c; } } return where;
    }
    static float[] Hold(float[] d, int from, int to, float secs) { int n = (int)(secs * Hz), round = to - from; var r = new float[n + d.Length - to]; for (int i = 0; i < n; i++) r[i] = i < to ? d[i] : d[from + (i - from) % round]; int at = from + (n - from) % round; var tail = d.AsSpan(to); for (int i = 0; i < tail.Length; i++) r[n + i] = tail[i]; return r; }
    static float[] With(float[] horn, bool loose) { var s = Synth.Strokes().First(x => x.Name.StartsWith(loose ? "loose" : "stroke")).Data; var r = new float[Math.Max(horn.Length, s.Length)]; for (int i = 0; i < r.Length; i++) r[i] = (i < horn.Length ? horn[i] * .27f : 0) + (i < s.Length ? s[i] * .7f : 0); return r; }
    static void Save(string file, float[] d) { using var w = new BinaryWriter(File.Create(file)); w.Write("RIFF"u8); w.Write(36 + d.Length * 2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Hz); w.Write(Hz * 2); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(d.Length * 2); foreach (float x in d) w.Write((short)(Math.Clamp(x, -1, 1) * 32767)); }
    /// <summary>The filter broadcasters use (ITU-R BS.1770), which follows how the ear weighs low and high sounds.</summary>
    static float[] Weigh(float[] d)
    {
        double K = Math.Tan(Math.PI * 1681.974450955533 / Hz), Q = .7071752369554196, Vh = Math.Pow(10, 3.999843853973347 / 20), Vb = Math.Pow(Vh, .4996667741545416), a0 = 1 + K / Q + K * K; var one = Pass(d, (Vh + Vb * K / Q + K * K) / a0, 2 * (K * K - Vh) / a0, (Vh - Vb * K / Q + K * K) / a0, 2 * (K * K - 1) / a0, (1 - K / Q + K * K) / a0);
        K = Math.Tan(Math.PI * 38.13547087602444 / Hz); Q = .5003270373238773; a0 = 1 + K / Q + K * K; return Pass(one, 1, -2, 1, 2 * (K * K - 1) / a0, (1 - K / Q + K * K) / a0);
    }
    static float[] Pass(float[] d, double b0, double b1, double b2, double a1, double a2) { var r = new float[d.Length]; double z1 = 0, z2 = 0; for (int i = 0; i < d.Length; i++) { double x = d[i], y = b0 * x + z1; z1 = b1 * x - a1 * y + z2; z2 = b2 * x - a2 * y; r[i] = (float)y; } return r; }
    static double Loudness(float[] d, float gain) { var w = Weigh(d); int n = Hz / 10; double best = 0; for (int i = 0; i < w.Length; i += n / 10) best = Math.Max(best, Rms(w, i, i + n) * Math.Sqrt(Math.Min(1, (w.Length - i) / (double)n))); return Db(best * gain) - .7; }

    // ---------------------------------------------------------------- finding calls again in a recording

    static (float[] L, float[] R) Read(string file)
    {
        var b = File.ReadAllBytes(file); int channels = BitConverter.ToInt16(b, 22), at = 12; if (BitConverter.ToInt32(b, 24) != Hz) throw new($"recorded at {BitConverter.ToInt32(b, 24)} Hz, expected {Hz}"); while (b[at] != 'd' || b[at + 1] != 'a') at += 8 + BitConverter.ToInt32(b, at + 4); int n = Math.Min(BitConverter.ToInt32(b, at + 4), b.Length - at - 8) / 2 / channels; at += 8;
        var l = new float[n]; var r = new float[n]; for (int i = 0; i < n; i++) { l[i] = BitConverter.ToInt16(b, at + i * channels * 2) / 32768f; r[i] = BitConverter.ToInt16(b, at + (i * channels + channels - 1) * 2) / 32768f; } return (l, r);
    }
    static double Dot(float[] x, int at, float[] h, int from, int to) { to = Math.Min(to, h.Length); var s = Vector<float>.Zero; int i = from, w = Vector<float>.Count; for (; i + w <= to && at + i + w <= x.Length; i += w) s += new Vector<float>(x, at + i) * new Vector<float>(h, i); double t = Vector.Sum(s); for (; i < to && at + i < x.Length; i++) t += x[at + i] * h[i]; return t; }

    public static int Heard(string file)
    {
        var (l, r) = Read(file); int n = l.Length; var both = new float[n]; for (int i = 0; i < n; i++) both[i] = l[i] + r[i]; var lines = File.ReadAllLines(file + ".calls").Select(x => x.Split(' ')).Select(x => (T: double.Parse(x[0], CultureInfo.InvariantCulture), What: x[1], Side: float.Parse(x[2], CultureInfo.InvariantCulture), Gain: float.Parse(x[3], CultureInfo.InvariantCulture), Key: x.Length > 4 ? x[4] : "")).ToList();
        var known = All().Select(p => (p.Name, C: PackageCall.Of(p))).Append((Name: "Manual", C: PackageCall.Of(null))).DistinctBy(x => x.C.Key).ToDictionary(x => x.C.Key, x => (x.Name, x.C, D: FieldHorn.Blow(x.C).Data)); double lag = 0; bool first = true; int right = 0, seen = 0, clear = 0, notes = 0; var over = new List<double>(); var sides = new List<(double Want, double Got)>(); var levels = new List<double>(); var left_ = new List<double>(); var ends = new List<double>();
        Console.WriteLine($"{"at",7} {"package",-20}{"side",6}{"heard",7}{"level",10}{"over the rest",15}{"  notes that stand out",-24}{"most like",-20}");
        for (int q = 0; q < lines.Count; q++)
        {
            var e = lines[q]; if (e.What != "on" || !known.TryGetValue(e.Key, out var k)) continue; double next = lines.Skip(q + 1).Where(x => x.What == "on").Select(x => x.T).FirstOrDefault(1e9); bool cut = next - e.T < .5; int to = Math.Min(k.D.Length, (int)(Math.Min(PackageCall.Held, next - e.T - .02) * Hz)), from = (int)(PackageCall.First * Hz); if (to - from < Hz / 12) { Console.WriteLine($"{e.T,7:0.00} {k.Name,-20}{e.Side,6:0.00}  cut short by the next key after {(next - e.T) * 1000:0} ms"); continue; }
            // The recording and the game's clock drift apart when the PC is busy, so look around where it should be: the place where the call fits best.
            int around = (int)((e.T + lag) * Hz), wide = (int)((first ? .8 : .3) * Hz), at = 0; double best = -1; for (int i = Math.Max(0, around - wide); i < Math.Min(n - to, around + wide); i++) { double v = Dot(both, i, k.D, from, to); if (v > best) { best = v; at = i; } }
            double own = Dot(k.D, 0, k.D, from, to), gl = Dot(l, at, k.D, from, to) / own, gr = Dot(r, at, k.D, from, to) / own; if (Math.Max(gl, gr) < e.Gain * .1) { Console.WriteLine($"{e.T,7:0.00} {k.Name,-20}{e.Side,6:0.00}  not found (a horn may have pressed it down)"); continue; } lag = at / (double)Hz - e.T; first = false;
            // Take it out of the recording, and what is left is everything else. An ear hears a tone through a noise by what the noise has close to that tone, so each note counts by whichever of its first four overtones stands out most, and the call by its weakest note.
            bool left = gl > gr; var side = left ? l : r; double g = left ? gl : gr; var mine = new float[to]; var rest = new float[to]; for (int i = 0; i < to; i++) { mine[i] = (float)(k.D[i] * g); rest[i] = side[at + i] - mine[i]; }
            double above = 99; int good = 0, asked = 0; for (int i = 0; i < k.C.Beats.Length; i++)
            {
                var (t, len) = k.C.Beats[i]; int s = (int)((t + .02f) * Hz), m = (int)(Math.Min(len - .03f, .18f) * Hz); if (s + m > to) m = to - s; if (m < Hz / 25) continue; double f = FieldHorn.Pitch(k.C.Notes[i]), note = -99; for (int h = 1; h <= 4; h++) { double x = Tone(mine, s, m, f * h), y = Around(rest, s, m, f * h); note = Math.Max(note, Db(x / y)); } above = Math.Min(above, note);
                var heard = side.AsSpan(at, to).ToArray(); asked++; int[] ladder = [62, 65, 67, 69, 72, 74, 77, 79, 81, 84, 86]; if (ladder.MaxBy(x => Tone(heard, s, m, FieldHorn.Pitch(x)) + .7 * Tone(heard, s, m, FieldHorn.Pitch(x) * 2)) == k.C.Notes[i]) good++;
            }
            if (!cut) over.Add(above); clear += good; notes += asked; double pan = (gr - gl) / Math.Max(gl, gr); sides.Add((e.Side * .8, pan)); double strong = Db(Math.Sqrt((gl * gl + gr * gr) / 2) * FieldHorn.Level); levels.Add(strong);
            string like = known.Select(x => (x.Value.Name, S: Dot(side, at, x.Value.D, from, to) / Math.Sqrt(Dot(x.Value.D, 0, x.Value.D, from, to)))).MaxBy(x => x.S).Name; seen++; if (like == k.Name) right++; string more = "";
            // After the next key nothing of this call may be left; and a note that is held has to go on until the finger comes off, and no longer.
            if (cut) { int after = (int)((next - e.T + .045) * Hz), all = (int)(PackageCall.Held * Hz); if (!k.C.Broken && all - after > Hz / 15) { double rest_ = Math.Abs(Dot(side, at, k.D, after, all) / Dot(k.D, 0, k.D, after, all)); left_.Add(Db(rest_ / g)); more = $"cut short, {Db(rest_ / g):0} dB of it left"; } else more = "cut short"; }
            double off = lines.Skip(q + 1).TakeWhile(x => x.What != "on").Where(x => x.What == "off").Select(x => x.T).FirstOrDefault(-1); if (off - e.T > .5)
            {
                double f = FieldHorn.Pitch(k.C.Notes[^1]); int win = Hz / 20; double Now(double t) => Tone(side, at + (int)(t * Hz), win, f) + Tone(side, at + (int)(t * Hz), win, f * 2); var held = new List<double>(); for (double t = .55; t < off - e.T - .06; t += .05) held.Add(Now(t));
                double level = held.Average(), gone = -1; for (double t = off - e.T; t < off - e.T + .5; t += .01) if (Now(t) < level * .2) { gone = t - (off - e.T); break; } if (gone >= 0) ends.Add(gone); more = $"held for {off - e.T:0.0} s, level {Db(held.Min() / level):0.0} to {Db(held.Max() / level):+0.0} dB, gone {(gone < 0 ? "never" : $"{gone * 1000:0} ms")} after the finger";
            }
            Console.WriteLine($"{at / (double)Hz,7:0.00} {k.Name,-20}{e.Side,6:0.00}{pan,7:0.00}{strong,7:0.0} dB{above,12:0.0} dB  {good} of {asked,-19}{like,-20}{more}");
        }
        if (seen == 0) { Console.WriteLine("No call was found."); return 1; } over.Sort(); levels.Sort();
        Console.WriteLine($"\n{seen} calls found. {right} are most like the package that was really given. {clear} of {notes} notes are the strongest of their ladder at that moment."); if (over.Count > 0) Console.WriteLine($"The weakest note of a call stands {over[over.Count / 2]:0.0} dB over whatever sounds close to it, in the middle of all cases, and {over[0]:0.0} dB in the worst (a note this short can just be heard at about 0). Both sides together, calls play at {levels[levels.Count / 10]:0.0} to {levels[levels.Count * 9 / 10]:0.0} dB, leaving out the loudest and the quietest tenth."); if (left_.Count > 0) Console.WriteLine($"{left_.Count} calls were cut short by the next key. Of those at most {left_.Max():0} dB are left right after it."); if (ends.Count > 0) Console.WriteLine($"{ends.Count} notes were held. They are gone {ends.Max() * 1000:0} ms after the finger at the latest."); Console.WriteLine($"The side it comes from is off by {sides.Average(s => Math.Abs(s.Want - s.Got)):0.00} on average, where 1 is from the middle to one edge."); return 0;
    }
}

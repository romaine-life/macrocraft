using System.Diagnostics; using System.Runtime.InteropServices; using Macrocraft.SameFight;
// Shows that a change to sim/ meant only to make it faster has changed no fight at all. check.sh does the whole job; the commands are listed at the bottom.
System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
string Arg(int i, string d) => args.Length > i ? args[i] : d; float share = float.TryParse(Arg(2, "1"), out float f) ? f : 1;
switch (Arg(0, ""))
{
    case "record": return Record(args[1]);
    case "compare": return Compare(args[1], args[2]);
    case "show": Console.Write(Find(args[1], int.Parse(args[2]))); return 0;
    case "time": Workloads.Run(Arg(1, "all"), int.Parse(Arg(2, "1"))); return 0;
    default:
        Console.WriteLine("record <file> [share]        play every fight and write down its state at every tick, as one number each");
        Console.WriteLine("compare <old> <new>          find the first difference between two such files");
        Console.WriteLine("show <fight> <tick>          that moment in full, one value a line, to compare as text");
        Console.WriteLine("time [workload] [times]      processor time for typical work: " + string.Join(", ", Workloads.Names)); return 1;
}

int Record(string file)
{
    var fights = Fights.All(share); var got = new List<ulong>[fights.Count]; int next = -1; var clock = Stopwatch.StartNew();
    Parallel.For(0, Environment.ProcessorCount, _ => { int i; while ((i = Interlocked.Increment(ref next)) < fights.Count) { var x = new Look(); try { fights[i].Play(x); } catch (Exception e) { Console.WriteLine($"{fights[i].Name}: {e}"); x.Prints.Add(0xDEAD); } got[i] = x.Prints; } });
    using var w = new BinaryWriter(File.Create(file)); w.Write(fights.Count); for (int i = 0; i < fights.Count; i++) { w.Write(fights[i].Name); w.Write(got[i].Count); w.Write(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(got[i]))); }
    Console.WriteLine($"{fights.Count} fights, {got.Sum(g => (long)g.Count):N0} moments written to {file} in {clock.Elapsed.TotalSeconds:0}s"); return 0;
}

static Dictionary<string, ulong[]> Load(string file)
{
    using var r = new BinaryReader(File.OpenRead(file)); var d = new Dictionary<string, ulong[]>(); for (int n = r.ReadInt32(); n > 0; n--) { string name = r.ReadString(); var a = new ulong[r.ReadInt32()]; r.BaseStream.ReadExactly(MemoryMarshal.AsBytes(a.AsSpan())); d[name] = a; } return d;
}

static int Compare(string oldFile, string newFile)
{
    var a = Load(oldFile); var b = Load(newFile); int bad = 0; long same = 0;
    foreach (var (name, was) in a)
    {
        if (!b.TryGetValue(name, out var now)) { bad++; Console.WriteLine($"MISSING  {name}"); continue; }
        int at = 0; while (at < was.Length && at < now.Length && was[at] == now[at]) at++; same += at; if (at == was.Length && at == now.Length) continue;
        if (++bad <= 12) Console.WriteLine($"DIFFERS  {name}: first at moment {at} of {was.Length}{(now.Length == was.Length ? "" : $" (now {now.Length})")}");
    }
    foreach (string name in b.Keys) if (!a.ContainsKey(name)) { bad++; Console.WriteLine($"NEW      {name}"); }
    Console.WriteLine(bad == 0 ? $"SAME: all {a.Count} fights, {same:N0} moments, bit for bit." : $"NOT THE SAME: {bad} of {a.Count} fights differ."); return bad == 0 ? 0 : 1;
}

static string Find(string name, int at) { var f = Fights.All().FirstOrDefault(x => x.Name == name) ?? throw new($"No fight is called '{name}'."); var x = new Look(at); f.Play(x); return x.Shown ?? $"The fight has only {x.Prints.Count} moments.\n"; }

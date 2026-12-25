using System.IO.Compression; using Macrocraft.Sim;

// Every package's flag on one sheet, without opening the game: three sizes as they are on screen, and the smallest of them enlarged.
//   dotnet run --project tools/flagsheet -- FILE.png
var keys = new uint?[] { 0x56cdb9, 0xb79cf2, 0xee90b5, 0xd9cb8c, null }; var mine = Packages.Kite(); mine.Attack[1].Value = 1.5f; var stand = Packages.Bulwark(); stand.Reflexes.Add(new(Act.Dodge, new Condition(Cond.ShellComing)));
var all = Packages.Starter().Append(Packages.Guard()).Append(Packages.LongLeash()).Append(Packages.TimidKite()).Append(mine).Append(stand).Append(Skirmish.Veteran()).Append(Packages.Wall()).Append(Packages.Bait()).Append(new Package { Name = "Empty" }).ToList<Package?>(); all.Add(null);
const int cols = 6, wide = 300, high = 176; int w = cols * wide, h = (all.Count + cols - 1) / cols * high; var px = new byte[w * h * 3]; for (int i = 0; i < px.Length; i += 3) (px[i], px[i + 1], px[i + 2]) = (0x15, 0x1b, 0x21);
void Put(PackageSign s, uint? stripe, float k, int x, int y, int zoom, FlagLook look = FlagLook.Ours)
{
    var (fw, fh) = FlagPaint.Size(k); var p = FlagPaint.Paint(s, stripe, k, look);
    for (int j = 0; j < fh * zoom; j++) for (int i = 0; i < fw * zoom; i++) { int q = (j / zoom * fw + i / zoom) * 4, t = ((y + j) * w + x + i) * 3; float a = p[q + 3] / 255f; for (int c = 0; c < 3; c++) px[t + c] = (byte)(px[t + c] + (p[q + c] - px[t + c]) * a); }
}
for (int n = 0; n < all.Count; n++)
{
    int x = n % cols * wide + 6, y = n / cols * high + 4; var s = PackageSign.Of(all[n]); Put(s, keys[n % 5], 1, x, y, 3); Put(s, keys[n % 5], 1, x + 160, y, 1); Put(s, keys[n % 5], .8f, x + 160, y + 40, 1); Put(s, keys[n % 5], .62f, x + 160, y + 72, 1); Put(s with { Own = false }, null, 1, x + 216, y, 1, FlagLook.Theirs); Put(s, keys[n % 5], 1, x + 216, y + 40, 1, FlagLook.Jammed);
    Console.WriteLine($"{n / cols + 1}.{n % cols + 1} {all[n]?.Name ?? "Manual"}: {string.Join(" ", FlagPaint.Reads(s))}");
}
// The two flags that are hardest to tell apart, at the size of a squad's tab in a small window.
foreach (float k in new[] { 1f, .62f })
{
    var one = all.Select(p => PackageSign.Of(p)).DistinctBy(s => string.Join(" ", FlagPaint.Reads(s))).Select(s => (Says: string.Join(" ", FlagPaint.Reads(s)), P: FlagPaint.Paint(s, 0x56cdb9, k))).ToList(); var near = (N: int.MaxValue, A: "", B: "");
    for (int i = 0; i < one.Count; i++) for (int j = 0; j < i; j++) { int n = 0; for (int q = 0; q < one[i].P.Length; q += 4) { int d = 0; for (int c = 0; c < 4; c++) d += Math.Abs(one[i].P[q + c] - one[j].P[q + c]); if (d > 180) n++; } if (n < near.N) near = (n, one[i].Says, one[j].Says); }
    Console.WriteLine($"{one.Count} different flags. Most alike at {k:0.##}: {near.N} pixels between \"{near.A}\" and \"{near.B}\"");
}
using var file = File.Create(args.Length > 0 ? args[0] : "flags.png"); file.Write([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]); var body = new MemoryStream(); using (var z = new ZLibStream(body, CompressionLevel.Fastest, true)) for (int y = 0; y < h; y++) { z.WriteByte(0); z.Write(px, y * w * 3, w * 3); }
var head = new byte[13]; Big(head, 0, w); Big(head, 4, h); head[8] = 8; head[9] = 2; Part("IHDR", head); Part("IDAT", body.ToArray()); Part("IEND", []);
static void Big(byte[] b, int at, int v) { for (int i = 0; i < 4; i++) b[at + i] = (byte)(v >> (24 - i * 8)); }
void Part(string name, byte[] data)
{
    var b = new byte[data.Length + 12]; Big(b, 0, data.Length); for (int i = 0; i < 4; i++) b[4 + i] = (byte)name[i]; data.CopyTo(b, 8); uint c = 0xffffffff; for (int i = 4; i < b.Length - 4; i++) { c ^= b[i]; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? c >> 1 ^ 0xedb88320 : c >> 1; } Big(b, b.Length - 4, (int)~c); file.Write(b);
}

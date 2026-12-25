using System.Runtime.CompilerServices; using System.Runtime.InteropServices;
namespace Macrocraft.Sim;

public sealed partial class Frame
{
    UnitFrame[]? _units = []; Packed? _pack; int _nr;
    /// <summary>Everybody on the field at this instant. In a long recording the old ones are unpacked when somebody asks, so writing into them changes nothing.</summary>
    public UnitFrame[] Units { get => Volatile.Read(ref _units) ?? _pack!.Units(_nr); set => Volatile.Write(ref _units, value); }
    /// <summary>What the units take up in memory while nobody looks: whole, or next to nothing once they are packed.</summary>
    internal int Whole => (Volatile.Read(ref _units)?.Length ?? 0) * Unsafe.SizeOf<UnitFrame>();
    internal Packed? In => _pack;
    // The pack goes in first, because somebody on another thread may be reading.
    internal void Fold(Packed p, int nr) { _nr = nr; _pack = p; Volatile.Write(ref _units, null); }
}

public sealed partial class Recording
{
    /// <summary>How many of the newest pictures stay whole, and how long a recording gets before any are packed.</summary>
    const int Fresh = 30 * World.Rate, Short = 180 * World.Rate; int _packed;
    public void Add(World w) => Add(Frame.Of(w));
    /// <summary>A game of twelve minutes has over a million pictures of units in it. Most of a unit stays the same from one to the next, so after three minutes the older ones are kept as what changed.</summary>
    public void Add(Frame f) { Frames.Add(f); Pack(); }
    /// <summary>Packs the next stretch if one is due. For somebody who adds the pictures without this class knowing: call it now and then.</summary>
    public void Pack()
    {
        _packed = Math.Min(_packed, Math.Max(0, Frames.Count - 1)); if (Frames.Count < Short || _packed + Packed.Length > Frames.Count - Fresh) return;
        // One stretch at a time, so that nobody notices when it begins.
        var p = new Packed(Frames, _packed); for (int i = 0; i < Packed.Length; i++) Frames[_packed + i].Fold(p, i); _packed += Packed.Length;
    }
    /// <summary>Bytes taken up by the units in it.</summary>
    public long Size { get { long n = 0; Packed? last = null; foreach (var f in Frames) { n += f.Whole; if (f.In is { } p && p != last) { n += p.Size; last = p; } } return n; } }
}

/// <summary>One second of pictures: the first whole, and for the others only what changed since the one before. Nothing is lost, down to the last bit.</summary>
sealed class Packed
{
    public const int Length = World.Rate; static readonly int Bytes = Unsafe.SizeOf<UnitFrame>(), Words = Bytes / 4 + 1, Mask = (Words + 7) / 8; // The last word says which package.
    readonly byte[] _data; readonly Package?[] _packages; WeakReference<UnitFrame[][]>? _open; [ThreadStatic] static Packed? _last; [ThreadStatic] static UnitFrame[][]? _lastOpen;
    public int Size => _data.Length;

    public Packed(List<Frame> all, int from)
    {
        var to = new MemoryStream(1 << 15); var packages = new List<Package?> { null }; Span<byte> two = stackalloc byte[2], mask = stackalloc byte[Mask]; void Short(Span<byte> b, int v) { b[0] = (byte)v; b[1] = (byte)(v >> 8); to.Write(b); }
        uint[] was = [], now; int[] wasIds = [];
        for (int f = 0; f < Length; f++)
        {
            var us = all[from + f].Units; now = new uint[us.Length * Words]; var ids = new int[us.Length]; Short(two, us.Length);
            for (int i = 0; i < us.Length; i++)
            {
                // A copy without its package is nothing but numbers.
                var u = us[i]; ids[i] = u.Id; int p = packages.IndexOf(u.Package); if (p < 0) { p = packages.Count; packages.Add(u.Package); } u.Package = null;
                MemoryMarshal.CreateReadOnlySpan(ref Unsafe.As<UnitFrame, uint>(ref u), Words - 1).CopyTo(now.AsSpan(i * Words)); now[i * Words + Words - 1] = (uint)p;
            }
            // Who died or arrived since the picture before moves everybody behind them, so each one says where it stood then. 0 is new.
            bool same = ids.AsSpan().SequenceEqual(wasIds); to.WriteByte(same ? (byte)1 : (byte)0); int next = 0;
            for (int i = 0; i < us.Length; i++)
            {
                int before = i; if (!same) { before = -1; for (int k = 0; k < wasIds.Length; k++) if (wasIds[(next + k) % wasIds.Length] == ids[i]) { before = (next + k) % wasIds.Length; next = before + 1; break; } Short(two, before + 1); }
                var a = now.AsSpan(i * Words, Words); int changed = 0; mask.Clear(); for (int k = 0; k < Words; k++) if (a[k] != (before < 0 ? 0 : was[before * Words + k])) { mask[k >> 3] |= (byte)(1 << (k & 7)); changed++; }
                to.WriteByte((byte)Math.Min(changed, 1)); if (changed == 0) continue; to.Write(mask); for (int k = 0; k < Words; k++) if ((mask[k >> 3] & 1 << (k & 7)) != 0) to.Write(MemoryMarshal.AsBytes(a.Slice(k, 1)));
            }
            was = now; wasIds = ids;
        }
        _data = to.ToArray(); _packages = packages.ToArray();
    }

    public UnitFrame[] Units(int nr)
    {
        if (_last == this) return _lastOpen![nr]; if (_open == null || !_open.TryGetTarget(out var open)) { open = Unpack(); _open = new(open); }
        _last = this; _lastOpen = open; return open[nr];
    }
    UnitFrame[][] Unpack()
    {
        var all = new UnitFrame[Length][]; ReadOnlySpan<byte> d = _data; int at = 0; uint[] was = [];
        for (int f = 0; f < Length; f++)
        {
            int n = d[at] | d[at + 1] << 8; bool same = d[at + 2] == 1; at += 3; var now = new uint[n * Words]; var us = all[f] = new UnitFrame[n];
            for (int i = 0; i < n; i++)
            {
                int before = i; if (!same) { before = (d[at] | d[at + 1] << 8) - 1; at += 2; }
                var a = now.AsSpan(i * Words, Words); if (before >= 0) was.AsSpan(before * Words, Words).CopyTo(a);
                if (d[at++] == 1) { var mask = d.Slice(at, Mask); at += Mask; for (int k = 0; k < Words; k++) if ((mask[k >> 3] & 1 << (k & 7)) != 0) { a[k] = MemoryMarshal.Read<uint>(d[at..]); at += 4; } }
                ref var u = ref us[i]; a[..(Words - 1)].CopyTo(MemoryMarshal.CreateSpan(ref Unsafe.As<UnitFrame, uint>(ref u), Words - 1)); u.Package = _packages[a[Words - 1]];
            }
            was = now;
        }
        return all;
    }
}

using System.Collections; using System.Linq.Expressions; using System.Numerics; using System.Reflection; using System.Text; using Macrocraft.Sim;
namespace Macrocraft.SameFight;

/// <summary>
/// Boils the whole state of a fight down to one number, bit for bit. It finds the fields by itself, so a new public field on a unit
/// is covered the day it is added. Private fields are left out on purpose: that is where the simulation may keep notes to go faster.
/// </summary>
public sealed class Digest
{
    public ulong H = 14695981039346656037;
    public void Add(ulong v) => H = BitOperations.RotateLeft((H ^ v) * 0x9E3779B97F4A7C15UL, 29) + 0x632BE59BD9B4E019UL;
    public void Mix<T>(T v) => Mixer<T>.Mix(v, this);

    static readonly MethodInfo MixAny = typeof(Digest).GetMethod(nameof(Mix))!, AddOne = typeof(Digest).GetMethod(nameof(Add))!;
    static readonly string[] Hidden = ["_rng", "_nextId", "_nextGroup"];
    static readonly FieldInfo[] HiddenFields = Hidden.Select(n => typeof(World).GetField(n, BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new($"World no longer has {n}. Tell this tool where the fight's random state went.")).ToArray();

    /// <summary>One whole fight at one instant: every unit, shell, hook and event, what each side sees, and the random state.</summary>
    public static ulong Of(World w)
    {
        var d = new Digest(); WorldFields(w, d); d.Mix(w.HeldSeconds); foreach (var u in w.Units) UnitFields(u, d);
        for (int team = 0; team < 2; team++) { var seen = w.SeenBy(team); d.Add((ulong)seen.Count); foreach (var u in seen) { d.Add((ulong)u.Id); d.Add(u.Alive ? 1ul : 0); } }
        foreach (var f in HiddenFields) d.Add(Convert.ToUInt64(f.GetValue(w))); return d.H;
    }
    static readonly Action<World, Digest> WorldFields = Whole<World>(); static readonly Action<Unit, Digest> UnitFields = Whole<Unit>();

    /// <summary>The same state as text, one value a line, to find out what differs.</summary>
    public static string Words(World w)
    {
        var s = new StringBuilder(); foreach (var f in FieldsOf(typeof(World))) s.Append(f.Name).Append(" = ").AppendLine(Say(f.GetValue(w), 0)); foreach (var f in HiddenFields) s.Append(f.Name).Append(" = ").AppendLine(Say(f.GetValue(w), 0));
        for (int team = 0; team < 2; team++) s.Append($"seen by {team} = ").AppendLine(string.Join(",", w.SeenBy(team).Select(u => u.Id + (u.Alive ? "" : "dead"))));
        foreach (var u in w.Units) foreach (var f in FieldsOf(typeof(Unit))) s.Append($"unit {u.Id}.{f.Name} = ").AppendLine(Say(f.GetValue(u), 0));
        return s.ToString();
    }
    public static string Say(object? v, int deep) => v switch
    {
        null => "none", string t => t, float f => $"{f:R} ({BitConverter.SingleToUInt32Bits(f):x8})", Unit u when deep >= 0 => "unit " + u.Id, Package p => "package " + p.Name, UnitStats t => t.Name, Vector2 p => $"{p.X:R} {p.Y:R} ({BitConverter.SingleToUInt32Bits(p.X):x8} {BitConverter.SingleToUInt32Bits(p.Y):x8})",
        IEnumerable l => "[" + string.Join("; ", l.Cast<object?>().Select(x => Say(x, deep + 1))) + "]", _ when v.GetType().IsPrimitive || v.GetType().IsEnum || deep > 4 => v.ToString()!, _ => "{" + string.Join(", ", FieldsOf(v.GetType()).Select(f => f.Name + " " + Say(f.GetValue(v), deep + 1))) + "}",
    };

    // Records keep their values in hidden fields whose names start with '<'.
    static IEnumerable<FieldInfo> FieldsOf(Type t) => t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Where(f => (f.IsPublic || f.Name[0] == '<') && !Skip(f.FieldType)).OrderBy(f => f.Name, StringComparer.Ordinal);
    static bool Skip(Type t) => typeof(Delegate).IsAssignableFrom(t) || typeof(IDictionary).IsAssignableFrom(t) || t == typeof(Tuning) || t == typeof(Map) || t == typeof(Type);

    static Action<T, Digest> Whole<T>()
    {
        var x = Expression.Parameter(typeof(T)); var d = Expression.Parameter(typeof(Digest));
        // The order log only ever grows, so its length is enough here; the orders themselves show in the units.
        return Expression.Lambda<Action<T, Digest>>(Expression.Block(FieldsOf(typeof(T)).Select(f => f.Name == "Log" ? (Expression)Expression.Call(d, AddOne, Expression.Convert(Expression.Property(Expression.Field(x, f), "Count"), typeof(ulong))) : Expression.Call(d, MixAny.MakeGenericMethod(f.FieldType), Expression.Field(x, f))).DefaultIfEmpty(Expression.Empty())), x, d).Compile();
    }

    static class Mixer<T>
    {
        public static readonly Action<T, Digest> Mix = Make();
        static Action<T, Digest> Make()
        {
            var t = typeof(T); object? f = null;
            if (t == typeof(float)) f = (Action<float, Digest>)((v, d) => d.Add(BitConverter.SingleToUInt32Bits(v)));
            else if (t == typeof(string)) f = (Action<string?, Digest>)((v, d) => { d.Add((ulong)(v?.Length ?? -1)); if (v != null) foreach (char c in v) d.Add(c); });
            else if (t == typeof(Unit)) f = (Action<Unit?, Digest>)((v, d) => d.Add((ulong)(v?.Id ?? 0)));
            else if (t == typeof(Package)) f = (Action<Package?, Digest>)((v, d) => d.Mix(v?.Name));
            else if (t == typeof(UnitStats)) f = (Action<UnitStats?, Digest>)((v, d) => d.Mix(v?.Name));
            if (f != null) return (Action<T, Digest>)f;
            var x = Expression.Parameter(t); var to = Expression.Parameter(typeof(Digest));
            if (t.IsPrimitive || t.IsEnum) return Expression.Lambda<Action<T, Digest>>(Expression.Call(to, AddOne, t == typeof(bool) ? Expression.Condition(x, Expression.Constant(1ul), Expression.Constant(0ul)) : t == typeof(double) ? Expression.Call(typeof(BitConverter).GetMethod(nameof(BitConverter.DoubleToUInt64Bits))!, x) : Expression.Convert(t.IsEnum ? Expression.Convert(x, Enum.GetUnderlyingType(t)) : x, typeof(ulong))), x, to).Compile();
            if (Nullable.GetUnderlyingType(t) is { } inner) return (Action<T, Digest>)typeof(Digest).GetMethod(nameof(Maybe), BindingFlags.Static | BindingFlags.NonPublic)!.MakeGenericMethod(inner).CreateDelegate(typeof(Action<T, Digest>));
            var each = t.GetInterfaces().Append(t).FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>));
            if (each != null) { var m = typeof(Digest).GetMethod(nameof(Each), BindingFlags.Static | BindingFlags.NonPublic)!.MakeGenericMethod(each.GetGenericArguments()[0]); return Expression.Lambda<Action<T, Digest>>(Expression.Call(m, x, to), x, to).Compile(); }
            var whole = Whole<T>(); return t.IsValueType ? whole : (v, d) => { if (v == null) d.Add(0); else { d.Add(1); whole(v, d); } };
        }
    }
    static void Maybe<T>(T? v, Digest d) where T : struct { d.Add(v.HasValue ? 1ul : 0); if (v.HasValue) d.Mix(v.Value); }
    static void Each<T>(IEnumerable<T>? l, Digest d) { if (l == null) { d.Add(ulong.MaxValue); return; } ulong n = 0; foreach (var x in l) { d.Mix(x); n++; } d.Add(n); }
}

/// <summary>What a fight reports to as it goes: one number for each thing it shows.</summary>
/// <param name="showAt">Also put this moment into words. -2 looks at nothing, for timing.</param>
public sealed class Look(int showAt = -1)
{
    public readonly List<ulong> Prints = new(); public string? Shown;
    public void See(World w) { if (showAt == -2) return; if (Prints.Count == showAt) Shown = Digest.Words(w); Prints.Add(Digest.Of(w)); }
    public void See<T>(T thing) { if (Prints.Count == showAt) Shown = Digest.Say(thing, -1); var d = new Digest(); d.Mix(thing); Prints.Add(d.H); }
    public bool Enough => showAt >= 0 && Prints.Count > showAt;
}

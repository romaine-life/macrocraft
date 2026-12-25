using System.Collections; using System.Collections.Concurrent; using System.Numerics; using System.Reflection;
namespace Macrocraft.Sim;

public sealed partial class World
{
    /// <summary>
    /// A second world at this very moment, which can then go its own way: the quick way to ask "and what if?" many times over.
    /// Whatever a fight can change is copied, whoever added it, so nobody has to think of this when they give a unit something new.
    /// What a fight only reads (tuning, packages, orders, the scenario) is shared. A test plays copies of every fight to the end and compares.
    /// </summary>
    /// <param name="map">A map of the same ground for the copy. Maps keep notes about paths, so every thread needs one of its own.</param>
    public World Fork(Map? map = null)
    {
        var c = new Copier(); foreach (var s in T.Units) c.Put(s, s); c.Put(Map, map ?? new Map(Map.Width, Map.Height, Map.Walls));
        var w = (World)c.Copy(this)!; w.Watching = null; return w;
    }

    sealed class Copier
    {
        /// <summary>The fields of a type that can hold something to copy. Everything else comes along with the plain copy.</summary>
        static readonly ConcurrentDictionary<Type, FieldInfo[]> Plans = new(); static readonly ConcurrentDictionary<Type, bool> Hold = new();
        static readonly Func<object, object> Plain = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!.CreateDelegate<Func<object, object>>();
        readonly Dictionary<object, object> _done = new(ReferenceEqualityComparer.Instance);
        public void Put(object from, object to) => _done[from] = to;

        /// <summary>Never changed while a fight goes on. Rules have to stay the very same objects, because a unit knows the one it is keeping up by that.</summary>
        static bool Fixed(Type t) => t.IsPrimitive || t.IsEnum || t.IsPointer || t == typeof(string) || t == typeof(Vector2) || t == typeof(Package) || t == typeof(Rule) || t == typeof(Command) || t == typeof(Squad) || t == typeof(Scenario) || t == typeof(Tuning) || t == typeof(BuildPlan) || typeof(Delegate).IsAssignableFrom(t) || Compares(t);
        static bool Compares(Type t) => typeof(IEqualityComparer).IsAssignableFrom(t) || t.GetInterfaces().Append(t).Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEqualityComparer<>));
        static bool Holds(Type t) => Hold.GetOrAdd(t, static t => !Fixed(t) && (!t.IsValueType || Plan(t).Length > 0));
        static FieldInfo[] Plan(Type t) => Plans.GetOrAdd(t, static t =>
        {
            // A set or table of things that are themselves copied would have to be sorted anew, and could then be read out in another order.
            if (t.IsGenericType && t.GetGenericTypeDefinition() is var g && (g == typeof(Dictionary<,>) || g == typeof(HashSet<>)) && Holds(t.GetGenericArguments()[0])) throw new NotSupportedException($"A fight cannot be copied while it keeps a {t}. Use numbers as keys.");
            var all = new List<FieldInfo>(); for (var b = t; b != null; b = b.BaseType) all.AddRange(b.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Where(f => Holds(f.FieldType))); return all.ToArray();
        });

        public object? Copy(object? o)
        {
            if (o == null) return null; var t = o.GetType(); if (!Holds(t)) return o; if (_done.TryGetValue(o, out var c)) return c;
            if (o is Array a)
            {
                _done[o] = c = a.Clone(); if (!Holds(t.GetElementType()!)) return c; if (a.Rank > 1) throw new NotSupportedException($"A fight cannot be copied while it keeps a {t}.");
                if (c is object?[] many) for (int i = 0; i < many.Length; i++) many[i] = Copy(many[i]); else { var each = (Array)c; for (int i = 0; i < each.Length; i++) each.SetValue(Copy(each.GetValue(i)), i); } return c;
            }
            c = Plain(o); if (!t.IsValueType) _done[o] = c; foreach (var f in Plan(t)) if (f.GetValue(o) is { } v) f.SetValue(c, Copy(v)); return c;
        }
    }
}

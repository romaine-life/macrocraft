using System.Reflection; using Macrocraft.Sim; using Xunit;
/// <summary>Old pictures of a long recording are kept as what changed from one to the next. Nobody may notice.</summary>
public class PackingTests
{
    static readonly FieldInfo[] Parts = typeof(UnitFrame).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
    static World Game() { var w = Skirmish.Versus(Skirmish.Enemy(Level.Sergeant, Opening.Steady), Skirmish.Enemy(Level.General, Opening.Rush), 1, .6f); return w; }
    static void Same(Frame a, Frame b)
    {
        Assert.Equal(a.Units.Length, b.Units.Length); for (int i = 0; i < a.Units.Length; i++) foreach (var p in Parts) Assert.True(Equals(p.GetValue(a.Units[i]), p.GetValue(b.Units[i])), $"tick {a.Tick}, unit {i}: {p.Name} was {p.GetValue(a.Units[i])} and is {p.GetValue(b.Units[i])}");
    }

    [Fact] public void OldPicturesComeBackExactlyAndTakeAFractionOfTheMemory()
    {
        var w = Game(); var rec = new Recording(); var whole = new Recording(); while (w.Winner < 0 && w.Time < 330) { w.Step(); rec.Add(w); whole.Frames.Add(Frame.Of(w)); }
        // In order, backwards and jumping about, as playing, searching and dragging the bar do.
        int n = whole.Frames.Count; for (int i = 0; i < n; i += 41) Same(whole.Frames[i], rec.Frames[i]); for (int i = n - 1; i >= 0; i -= 613) Same(whole.Frames[i], rec.Frames[i]); for (int i = 0; i < 40; i++) { int at = i * 7919 % n; Same(whole.Frames[at], rec.Frames[at]); }
        Assert.True(rec.Size * 3 < whole.Size, $"{rec.Size / 1024} KB of {whole.Size / 1024}");
    }

    [Fact] public void TakingOverInTheMiddleOfALongRecordingKeepsWhatCameBefore()
    {
        var w = Game(); var rec = new Recording(); var whole = new List<Frame>(); void Go(int ticks) { for (int i = 0; i < ticks && w.Winner < 0; i++) { w.Step(); rec.Add(w); whole.Add(Frame.Of(w)); } }
        Go(6500); int at = 1234; rec.Frames.RemoveRange(at + 1, rec.Frames.Count - at - 1); whole.RemoveRange(at + 1, whole.Count - at - 1); w = Game(); for (int i = 0; i <= at; i++) w.Step(); rec.Frames[at] = Frame.Of(w); Go(6000);
        for (int i = 0; i < whole.Count; i += 97) Same(whole[i], rec.Frames[i]); Same(whole[at], rec.Frames[at]); Same(whole[^1], rec.Frames[^1]);
    }

    /// <summary>Packing copies a unit as bare numbers and keeps its package apart. Anything else that is not a number would be lost.</summary>
    [Fact] public void OnlyThePackageOfAPictureIsNotANumber() => Assert.Equal(["Package"], Parts.Where(p => !Plain(p.FieldType)).Select(p => p.Name));
    static bool Plain(Type t) => t.IsPrimitive || t.IsEnum || t.IsValueType && t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).All(f => Plain(f.FieldType));
}

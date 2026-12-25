using System.IO.Compression; using System.Reflection; using System.Text; using System.Text.Json; using System.Text.Json.Serialization;
namespace Macrocraft.Sim;

/// <summary>
/// A whole fight as one line of text, such as "The long bridge [F1:iwKA...]", and back again. The same line is what the save keeps.
/// Everything on the <see cref="Scenario"/> goes along by its name in the code, so a new field is carried without touching this file. Packages travel as <see cref="ShareText"/> has them.
/// </summary>
public static class FightText
{
    const string Mark = "[F1:"; /* Text from a stranger must not unpack into something huge. */ const int MostText = 60_000, MostInside = 400_000;
    static readonly JsonSerializerOptions Opt = new() { IncludeFields = true, IgnoreReadOnlyProperties = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, MaxDepth = 12, Converters = { new JsonStringEnumConverter(), new AsText() } };

    public static string Write(Scenario s)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(s, Opt); using var m = new MemoryStream(); using (var z = new BrotliStream(m, CompressionLevel.SmallestSize, true)) z.Write(json);
        ushort sum = Sum(m.GetBuffer().AsSpan(0, (int)m.Length)); m.WriteByte((byte)(sum >> 8)); m.WriteByte((byte)sum); return $"{FightMaker.Name(s.Title)} {Mark}{Convert.ToBase64String(m.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_')}]";
    }
    /// <summary>Two fights with the same text here are the same fight.</summary>
    public static string Plain(Scenario s) => JsonSerializer.Serialize(s, Opt);

    /// <summary>Finds a fight in whatever was pasted. When there is none, the second value says what is wrong in words for the player.</summary>
    public static (Scenario? Fight, string Problem) Read(string? text)
    {
        // Chats and mails like to wrap, quote and pad what they carry.
        string s = new((text ?? "").Where(c => !char.IsWhiteSpace(c) && !char.IsControl(c) && c is not ('\u200b' or '\ufeff' or '>' or '`')).ToArray()); if (s == "") return (null, ""); const string cut = "Part of the text is missing. Copy the whole line, up to the last bracket, and try again.";
        int at = s.IndexOf(Mark, StringComparison.OrdinalIgnoreCase); if (at < 0) return (null, s.Contains("[M1:", StringComparison.OrdinalIgnoreCase) ? "That is a package, not a fight. Packages are pasted with F4." : s.Contains("[F", StringComparison.Ordinal) && s.IndexOf(':', s.IndexOf("[F", StringComparison.Ordinal)) > 0 ? Newer : "That isn't a fight. A shared fight looks like this: My first fight [F1:...]");
        string code = new(s[(at + Mark.Length)..].TakeWhile(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_').ToArray()); if (code.Length > MostText) return (null, "That is far too long to be a fight.");
        byte[] b; try { string x = code.Replace('-', '+').Replace('_', '/'); b = Convert.FromBase64String(x.PadRight((x.Length + 3) / 4 * 4, '=')); } catch (FormatException) { return (null, cut); }
        if (b.Length < 6 || Sum(b.AsSpan(0, b.Length - 2)) != (b[^2] << 8 | b[^1])) return (null, cut);
        try
        {
            using var z = new BrotliStream(new MemoryStream(b, 0, b.Length - 2), CompressionMode.Decompress); var json = new byte[MostInside]; int n = z.ReadAtLeast(json, MostInside, false); if (n == MostInside) return (null, "That is far too long to be a fight.");
            return JsonSerializer.Deserialize<Scenario>(json.AsSpan(0, n), Opt) is { } f ? (FightMaker.Tidy(f), "") : (null, cut);
        }
        catch (JsonException e) { return (null, e.Data["say"] as string ?? Newer); }
        catch (Exception e) when (e is InvalidDataException or InvalidOperationException or NotSupportedException or IOException or ArgumentException or TargetInvocationException) { return (null, cut); }
    }
    const string Newer = "That fight comes from a newer version of the game, so it can't be read here.";

    /// <summary>A package inside a fight: its shared text without the name in front, which is in the code as well.</summary>
    sealed class AsText : JsonConverter<Package>
    {
        // A few of the game's own packages have numbers no slider reaches, and those would come back cut to fit. They go along word for word.
        public override void Write(Utf8JsonWriter w, Package p, JsonSerializerOptions _) { string code = Code(p); w.WriteStringValue(ShareText.Read($"[M1:{code}]").Package is { } back && Code(back) == code ? code : "!" + JsonSerializer.Serialize(p, Whole)); }
        public override Package Read(ref Utf8JsonReader r, Type _, JsonSerializerOptions __)
        {
            string code = r.TokenType == JsonTokenType.String ? r.GetString() ?? "" : ""; if (code.StartsWith('!')) return Sane(JsonSerializer.Deserialize<Package>(code[1..], Whole)); var (p, problem) = ShareText.Read($"[M1:{code}]"); if (p == null) { var e = new JsonException("A package in it can't be read."); if (problem != "") e.Data["say"] = "One of its packages can't be read. " + problem; throw e; }
            if (Notes.TryGetValue(code, out var note)) p.Note = note; return p;
        }
    }
    static readonly JsonSerializerOptions Whole = new() { Converters = { new JsonStringEnumConverter() } };
    static Package Sane(Package? p)
    {
        if (p == null || Enum.GetValues<Part>().Any(x => p[x] is not { Count: <= ShareText.Most } rules || rules.Any(r => r is not { When.Count: <= ShareText.Most }))) throw new JsonException(); static float In(float v) => float.IsFinite(v) ? Math.Clamp(v, 0, 200) : 0;
        foreach (var part in Enum.GetValues<Part>()) foreach (var r in p[part]) { r.Value = In(r.Value); r.For = In(r.For); foreach (var c in r.When) { c.Value = In(c.Value); c.Within = In(c.Within); } } p.AloneWithin = In(p.AloneWithin); p.Name = FightMaker.Name(p.Name); return p;
    }
    static string Code(Package p) { string s = ShareText.Write(p); int a = s.LastIndexOf(':') + 1; return s[a..^1]; }
    /// <summary>Shared text leaves a package's note out. The game's own packages get theirs back.</summary>
    static Dictionary<string, string> Notes => _notes ??= Campaign.All.Concat(Challenges.All).SelectMany(s => s.Given.Concat(s.Squads.Select(q => q.Package).OfType<Package>())).Concat(Packages.Starter()).Concat(FightMaker.Kinds.SelectMany(k => new[] { Packages.Usual(k, false), Packages.Usual(k, true) })).Where(p => p.Note != "").DistinctBy(Code).ToDictionary(Code, p => p.Note);
    static Dictionary<string, string>? _notes;

    /// <summary>Notices a missing or changed letter.</summary>
    static ushort Sum(ReadOnlySpan<byte> b) { int c = 0xffff; foreach (byte x in b) { c ^= x << 8; for (int k = 0; k < 8; k++) c = (c & 0x8000) != 0 ? (c << 1 ^ 0x1021) & 0xffff : c << 1 & 0xffff; } return (ushort)c; }
}

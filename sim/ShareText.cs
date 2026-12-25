using System.Text;
namespace Macrocraft.Sim;

/// <summary>
/// A package as one short line of text, such as "Kite [M1:BEtpdGUD...]", and back again. The name is only there for people; the code holds everything.
/// Rule pieces are stored by their place in the three lists below, so those may only ever grow at the end.
/// </summary>
public static class ShareText
{
    const string Mark = "[M1:"; public const int NameLength = 28;
    /// <summary>As many rules in one part, and as many conditions in one rule, as a byte can count. The editor stops there, so everything it makes can be shared, and nothing shorter is ever turned away.</summary>
    public const int Most = 255;

    // A new piece goes at the end. One that is taken out of the game stays here, so that lines people have kept never change their meaning.
    static readonly string[] Conds = ("Always WeaponReady Reloading MovedSinceShot HealthBelow HealthAbove TargetedBy EnemyWithin NoEnemyWithin TargetWithin TargetBeyond TargetIs TargetHealthBelow TargetComingAtMe EnemiesSeen FewerEnemiesThan AlliesNear FewerAlliesThan WeOutnumber TheyOutnumber SurroundedOn ShellComing EnemyDodgedInARow EnemyHeldInARow EnemyLedInARow EnemyAimedStraightInARow Chance FightingFor NearWall AbilityReady TargetClear HookComing HooksSpent TargetCrowd FriendHurt MendingAbove EnemyNearSpot FarFromSpot EnemyNearBase FriendWithin FriendAttacked FewerOnTarget TheyBackedOff TheyChased SquadFighting NoSquadFighting EnemyCharging TargetWorn TargetPassing").Split(' ');
    static readonly string[] Acts = ("AimNearest AimWeakest AimMostDangerous AimType AimWithSquad AimFarthest AimFinishable Shoot ShootAhead ShootStraight Chase BackAway BackToSquad BackToStart HoldStill Dodge Surround Regroup Spread Flank Continue AimCrowd ThrowHook ThrowHookAhead Sidestep LightFuse MendWorst MendNearest MendType MendSame RaiseField LowerField ShootInRange BackToSpot AimAttackers AimShared AimNearSpot AimNearBase GetInFront BlowHorn").Split(' ');
    static readonly string[] Kinds = "Rifle Brawler Lobber Runner Shieldbearer Decoy Worker Depot Barracks Keg Harpooner Medic Jammer Workshop Tower".Split(' ');
    /// <summary>The number of a piece in shared text. A piece without one can't be shared, and a test makes sure there is none.</summary>
    public static int Number(Enum piece) => Array.IndexOf(piece is Cond ? Conds : piece is Act ? Acts : Kinds, piece.ToString());
    static T? Named<T>(string[] all, int n) where T : struct, Enum => n < all.Length && Enum.TryParse<T>(all[n], out var v) ? v : null;

    /// <summary>Whether two packages go by one name and say the same. Fights, matchups and replays hold copies, so this is how a copy knows its original.</summary>
    public static bool Same(Package a, Package b) => a.Name == b.Name && Write(a) == Write(b);

    public static string Write(Package p)
    {
        var b = new List<byte>(); var name = Encoding.UTF8.GetBytes(Clean(p.Name)); b.Add((byte)name.Length); b.AddRange(name);
        foreach (var part in Enum.GetValues<Part>())
        {
            b.Add((byte)Math.Min(p[part].Count, Most));
            foreach (var r in p[part].Take(Most))
            {
                Piece(r.Do, r.Value, 0, r.Type, r.On, r.For); b.Add((byte)Math.Min(r.When.Count, Most)); foreach (var c in r.When.Take(Most)) Piece(c.Kind, c.Value, c.Within, c.Type, true);
            }
        }
        // Left alone the same as Attack: one more number at the end. Text without it is a package with Left alone rules of its own.
        if (p.AloneLikeAttack) Amount(p.AloneWithin);
        ushort sum = Sum(b); b.Add((byte)(sum >> 8)); b.Add((byte)sum);
        return $"{Clean(p.Name)} {Mark}{Convert.ToBase64String(b.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_')}]";
        // One byte says which of the numbers follow, so plain rules stay short.
        void Piece(Enum kind, float value, float within, UnitKind? type, bool on, float keep = 0)
        {
            b.Add((byte)Number(kind)); b.Add((byte)((on ? 1 : 0) | (value != 0 ? 2 : 0) | (within != 0 ? 4 : 0) | (type != null ? 8 : 0) | (keep > 0 ? 16 : 0))); if (value != 0) Amount(value); if (within != 0) Amount(within); if (type is { } t) b.Add((byte)Number(t)); if (keep > 0) Amount(keep);
        }
        void Amount(float v) { int n = Math.Clamp((int)MathF.Round(v * 100), 0, ushort.MaxValue); b.Add((byte)(n >> 8)); b.Add((byte)n); }
    }

    /// <summary>Finds a package in whatever was pasted. When there is none, the second value says what is wrong in words for the player.</summary>
    public static (Package? Package, string Problem) Read(string? text)
    {
        // Chats and mails like to wrap, quote and pad what they carry.
        string s = new((text ?? "").Where(c => !char.IsWhiteSpace(c) && !char.IsControl(c) && c is not ('\u200b' or '\ufeff' or '>' or '`')).ToArray()); if (s == "") return (null, "");
        int at = s.IndexOf(Mark, StringComparison.OrdinalIgnoreCase); if (at < 0) return (null, s.Contains("[M", StringComparison.Ordinal) && s.IndexOf(':', s.IndexOf("[M", StringComparison.Ordinal)) > 0 ? Newer : "That isn't a package. A shared package looks like this: Kite [M1:...]");
        string code = new(s[(at + Mark.Length)..].TakeWhile(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_').ToArray()); const string cut = "Part of the text is missing. Copy the whole line, up to the last bracket, and try again.";
        byte[] b; try { string x = code.Replace('-', '+').Replace('_', '/'); b = Convert.FromBase64String(x.PadRight((x.Length + 3) / 4 * 4, '=')); } catch (FormatException) { return (null, cut); }
        if (b.Length < 6 || Sum(b.AsSpan(0, b.Length - 2).ToArray()) != (b[^2] << 8 | b[^1])) return (null, cut);
        int i = 0, end = b.Length - 2; byte Next() => i < end ? b[i++] : throw new FormatException();
        try
        {
            int n = Next(); if (i + n > end) return (null, cut); string name = Clean(Encoding.UTF8.GetString(b, i, n)); i += n; var p = new Package { Name = name == "" ? "Shared package" : name };
            foreach (var part in Enum.GetValues<Part>())
            {
                int rules = Next();
                for (int r = 0; r < rules; r++)
                {
                    var (kind, value, _, type, on, keep) = Piece(); if (Named<Act>(Acts, kind) is not { } a) return (null, kind < Acts.Length ? Gone : Newer); if (!Fine(type)) return (null, Newer); var rule = new Rule(a) { On = on, Value = a == Act.ShootAhead ? MathF.Min(value, 1) /* A guess that expects a jump back. No sentence has this number, but the rule needs it. */ : Fit(value, RuleText.Acts[a]), Type = Kind(type) }; if (rule.Type == null && RuleText.Acts[a].Text.Contains("{ts}")) rule.Type = RuleGuide.New(a).Type; if (keep > 0 && RuleText.CanKeep(a)) rule.For = Fit(keep, RuleText.Keep); int conds = Next();
                    for (int c = 0; c < conds; c++) { var (ck, v, w, t, _, _) = Piece(); if (Named<Cond>(Conds, ck) is not { } cond) return (null, ck < Conds.Length ? Gone : Newer); if (!Fine(t)) return (null, Newer); var info = RuleText.Conds[cond]; rule.When.Add(new(cond, Fit(v, info), Kind(t), info.WithinDefault > 0 ? Math.Clamp(w, 1, 14) : 0)); }
                    if (part != Part.Reflexes || !rule.IsAim) p[part].Add(rule);
                }
            }
            if (i + 2 == end) { p.AloneWithin = Fit(Amount(), RuleText.Alone); p.LeftAlone.Clear(); }
            return i == end ? (p.JoinUp(), "") : (null, Newer);
        }
        catch (FormatException) { return (null, cut); }

        (byte Kind, float Value, float Within, int Type, bool On, float Keep) Piece() { byte k = Next(), f = Next(); float v = (f & 2) != 0 ? Amount() : 0, w = (f & 4) != 0 ? Amount() : 0; int t = (f & 8) != 0 ? Next() : -1; return (k, v, w, t, (f & 1) != 0, (f & 16) != 0 ? Amount() : 0); }
        float Amount() => (Next() << 8 | Next()) / 100f;
        static UnitKind? Kind(int t) => t < 0 ? null : Named<UnitKind>(Kinds, t); static bool Fine(int t) => t < 0 || Kind(t) != null;
        static float Fit(float v, RuleText.Info i) => i.Max <= i.Min ? 0 : Math.Clamp(v, i.Min, i.Max);
    }
    const string Newer = "That package comes from a newer version of the game, so it can't be read here.", Gone = "That package uses a rule that is no longer in the game.";

    static string Clean(string s) { s = new string(s.Where(c => !char.IsControl(c) && c is not ('[' or ']')).ToArray()).Trim(); return s.Length > NameLength ? s[..NameLength].TrimEnd() : s; }
    /// <summary>Notices a missing or changed letter.</summary>
    static ushort Sum(IEnumerable<byte> b) { int c = 0xffff; foreach (var x in b) { c ^= x << 8; for (int k = 0; k < 8; k++) c = (c & 0x8000) != 0 ? (c << 1 ^ 0x1021) & 0xffff : c << 1 & 0xffff; } return (ushort)c; }
}

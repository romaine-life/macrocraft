using System.Text.Json;
namespace Macrocraft.Sim;

public enum UnitKind { Rifle, Brawler, Lobber, Runner, Shieldbearer, Decoy, Worker, Depot, Barracks, Keg, Harpooner, Medic, Jammer, Workshop, Tower }

/// <summary>Everything about a kind of unit that can be tuned.</summary>
public sealed partial class UnitStats
{
    public string Name = "";
    public float Hp = 50, Speed = 3, Radius = 0.4f, Range = 5, MinRange = 0, Damage = 6;
    public float Windup = 0.1f, Backswing = 0.2f, Cooldown = 0.8f, Sight = 11;
    /// <summary>How fast the weapon reloads while the unit has not moved since its last shot (1 = normal).</summary>
    public float PlantedReload = 1f;
    /// <summary>Extra damage for each further side the target is being attacked from.</summary>
    public float SurroundBonus = 0f;
    /// <summary>Share of damage stopped when hit from the front. Shells come from above and ignore it.</summary>
    public float FrontBlock = 0f;
    /// <summary>Extra damage against anything moving away from this unit.</summary>
    public float ChaseBonus = 0f;
    public float Splash = 0f, ShellSpeed = 0f;
    public float Threat = 1f;
    public float Cost = 50, BuildTime = 9;
    public bool Building;
    /// <summary>Swings without breaking stride, so running away does not shake it off.</summary>
    public bool HitsOnTheRun;
    public UnitStats Clone() => (UnitStats)MemberwiseClone();
}

/// <summary>One slider in the tuning panel.</summary>
public sealed record TuningEntry(string Group, string Label, float Min, float Max, float Step, Func<float> Get, Action<float> Set, float Default);

/// <summary>Every tunable number in the game. The in-game panel is generated from <see cref="Entries"/>.</summary>
public sealed partial class Tuning
{
    public readonly UnitStats[] Units = new UnitStats[Enum.GetValues<UnitKind>().Length];
    /// <summary>Distance a unit must cover after a shot before its recoil clears.</summary>
    public float RecoilClearDistance = 0.45f;
    /// <summary>How long before landing a shell's impact point becomes visible.</summary>
    public float ShellReveal = 0.4f;
    /// <summary>Degrees to each side of a shieldbearer's facing that its shield covers.</summary>
    public float ShieldArc = 65f;
    /// <summary>How dark ground is drawn that the player's side cannot see. 0 draws no fog at all. What the units know does not change.</summary>
    public float FogDark = 0.6f;
    public float TurnRate = 720f, ShieldTurnRate = 130f;
    public float AutoAcquire = 8f;
    /// <summary>How far ahead a lobber guesses when its target is standing still.</summary>
    public float DodgeGuess = 2.1f;
    public float GameSpeed = 1f;
    // The base, in a whole game.
    public float PeoplePerDepot = 26, TowersKeepOff = 18, BuildingToughness = 2.2f, OvertimeFor = 10, OvertimeRest = 30, OvertimePay = 1.5f;
    /// <summary>An enemy's workers fight for their base when all of them together are this many times as strong as whoever attacks it, and as many go as make them that much stronger.</summary>
    public float MilitiaOdds = 1.3f, MilitiaEnough = 1.6f;
    /// <summary>In a whole game an enemy gives up once everybody it has is worth less than this share of everybody you have, for this many seconds, and you have at least this much.</summary>
    public float QuitBelow = 30, QuitAfter = 15, QuitTo = 600;
    public float DoctrineCost = 150, DoctrineTime = 30, LongBarrels = 1f, HeavyPlates = .3f, QuickLoaders = .35f;
    /// <summary>The slow, loaded walker some fights ask you to protect.</summary>
    public float PorterHp = 260, PorterSpeed = 1.15f;

    public UnitStats this[UnitKind k] => Units[(int)k];

    public Tuning()
    {
        Units[(int)UnitKind.Rifle] = new() { Name = "Rifle", Hp = 45, Speed = 3.15f, Radius = 0.38f, Range = 5f, Damage = 6, Windup = 0.07f, Backswing = 0.35f, Cooldown = 0.61f, PlantedReload = 0.45f, Threat = 2, Cost = 50 };
        Units[(int)UnitKind.Brawler] = new() { Name = "Brawler", BuildTime = 11, Hp = 95, Speed = 3.0f, Radius = 0.45f, Range = 0.35f, Damage = 8, Windup = 0.15f, Backswing = 0.3f, Cooldown = 0.95f, SurroundBonus = 0.45f, Threat = 3, Cost = 75 };
        Units[(int)UnitKind.Lobber] = new() { Name = "Lobber", BuildTime = 18, Hp = 60, Speed = 2.4f, Radius = 0.5f, Range = 10f, MinRange = 2.5f, Damage = 32, Windup = 0.35f, Backswing = 0.4f, Cooldown = 2.6f, Splash = 1.7f, ShellSpeed = 7f, Sight = 12, Threat = 6, Cost = 125 };
        Units[(int)UnitKind.Runner] = new() { Name = "Runner", BuildTime = 7, Hp = 38, Speed = 4.9f, Radius = 0.35f, Range = 0.3f, Damage = 2, Windup = 0.08f, Backswing = 0.2f, Cooldown = 0.5f, ChaseBonus = 5f, HitsOnTheRun = true, Threat = 2.5f, Cost = 40 };
        Units[(int)UnitKind.Shieldbearer] = new() { Name = "Shieldbearer", BuildTime = 13, Hp = 150, Speed = 2.5f, Radius = 0.55f, Range = 0.4f, Damage = 8, Windup = 0.25f, Backswing = 0.4f, Cooldown = 1.2f, FrontBlock = 0.8f, Threat = 1.5f, Cost = 100 };
        Units[(int)UnitKind.Decoy] = new() { Name = "Decoy", BuildTime = 9, Hp = 110, Speed = 3.4f, Radius = 0.45f, Range = 0f, Damage = 0, Threat = 9, Cost = 60 };
        Units[(int)UnitKind.Worker] = new() { Name = "Worker", BuildTime = 8, Hp = 40, Speed = 3.2f, Radius = 0.35f, Range = 0.2f, Damage = 3, Windup = 0.2f, Backswing = 0.3f, Cooldown = 1.1f, Threat = 0.5f, Cost = 50 };
        Units[(int)UnitKind.Depot] = new() { Name = "Depot", BuildTime = 40, Hp = 600, Speed = 0, Radius = 1.6f, Range = 0, Damage = 0, Threat = 0.1f, Cost = 400, Building = true };
        Units[(int)UnitKind.Barracks] = new() { Name = "Barracks", BuildTime = 22, Hp = 700, Speed = 0, Radius = 1.4f, Range = 0, Damage = 0, Threat = 0.1f, Cost = 150, Building = true };
        Units[(int)UnitKind.Workshop] = new() { Name = "Workshop", BuildTime = 26, Hp = 600, Speed = 0, Radius = 1.4f, Range = 0, Damage = 0, Threat = 0.1f, Cost = 175, Building = true };
        Units[(int)UnitKind.Tower] = new() { Name = "Tower", BuildTime = 15, Hp = 170, Speed = 0, Radius = 0.8f, Range = 7, Damage = 11, Windup = 0.1f, Backswing = 0.2f, Cooldown = 1f, Sight = 12, Threat = 2.5f, Cost = 100, Building = true };
        AddAbilityUnits();
    }

    public Tuning Clone()
    {
        var t = (Tuning)MemberwiseClone();
        var copy = new Tuning();
        foreach (var (a, b) in Entries().Zip(copy.Entries())) b.Set(a.Get());
        return copy;
    }

    static readonly (string Label, float Min, float Max, float Step, System.Reflection.FieldInfo F)[] UnitFields = new (string, float, float, float, string)[]
    {
        ("Health", 5, 400, 5, "Hp"), ("Speed", 0, 8, 0.05f, "Speed"), ("Range", 0, 14, 0.1f, "Range"), ("Minimum range", 0, 6, 0.1f, "MinRange"),
        ("Damage", 0, 80, 1, "Damage"), ("Aim time", 0, 1, 0.01f, "Windup"), ("Recovery", 0, 1, 0.01f, "Backswing"), ("Reload", 0.1f, 5, 0.01f, "Cooldown"),
        ("Reload speed if it hasn't moved", 0.1f, 1, 0.05f, "PlantedReload"), ("Surround bonus per side", 0, 1, 0.05f, "SurroundBonus"),
        ("Extra damage to units running away", 0, 8, 0.1f, "ChaseBonus"), ("Front shield block", 0, 1, 0.05f, "FrontBlock"), ("Blast radius", 0, 4, 0.1f, "Splash"), ("Shell speed", 0, 20, 0.5f, "ShellSpeed"),
        ("Sight", 2, 20, 0.5f, "Sight"), ("Cost", 0, 500, 5, "Cost"), ("Build time", 1, 60, 1, "BuildTime"), ("Looks how dangerous", 0, 10, 0.5f, "Threat"),
    }.Select(x => (x.Item1, x.Item2, x.Item3, x.Item4, typeof(UnitStats).GetField(x.Item5)!)).ToArray();

    public List<TuningEntry> Entries()
    {
        var list = new List<TuningEntry>();
        void G(string label, float min, float max, float step, string field)
        {
            var f = typeof(Tuning).GetField(field)!;
            list.Add(new("Battle", label, min, max, step, () => (float)f.GetValue(this)!, v => f.SetValue(this, v), (float)f.GetValue(Defaults)!));
        }
        G("Game speed", 0.25f, 2, 0.05f, "GameSpeed");
        G("Distance that clears rifle recoil", 0, 2, 0.05f, "RecoilClearDistance");
        G("Shell landing warning (seconds)", 0, 2, 0.05f, "ShellReveal");
        G("Shield half-angle", 10, 180, 5, "ShieldArc");
        G("Turn speed", 90, 1440, 30, "TurnRate");
        G("Shieldbearer turn speed", 30, 720, 10, "ShieldTurnRate");
        G("Idle units notice enemies within", 0, 14, 0.5f, "AutoAcquire"); AddIdleEntries(G);
        AddRuleEntries(G);
        G("Lobber dodge guess distance", 0, 5, 0.1f, "DodgeGuess");
        G("Porter health", 50, 1000, 10, "PorterHp");
        G("Porter speed", 0.3f, 4, 0.05f, "PorterSpeed");
        G("Darkness of unseen ground (0 is off)", 0, 1, 0.05f, "FogDark");
        int own = list.Count;
        G("People one depot feeds", 10, 60, 1, "PeoplePerDepot");
        G("Towers keep this far from an enemy's depot", 0, 30, 1, "TowersKeepOff");
        G("Buildings are this many times tougher in a whole game", 0.5f, 6, 0.1f, "BuildingToughness");
        G("Overtime lasts (seconds)", 0, 30, 1, "OvertimeFor");
        G("From one overtime to the next (seconds)", 5, 90, 1, "OvertimeRest");
        G("Minerals brought in during overtime count this many times", 1, 4, 0.1f, "OvertimePay");
        G("An enemy's workers fight if all are this many times as strong", 0.5f, 4, 0.1f, "MilitiaOdds");
        G("And as many of them go as make this many times as strong", 1, 4, 0.1f, "MilitiaEnough");
        G("They give up below this share of your strength (%)", 0, 60, 5, "QuitBelow"); G("After being that far behind for (seconds)", 5, 60, 5, "QuitAfter"); G("And only to somebody with at least this much", 0, 2000, 50, "QuitTo");
        G("Warn about minerals nobody spends from", 50, 2000, 25, "IdleMoney");
        G("Doctrine cost", 0, 500, 25, "DoctrineCost");
        G("Doctrine time (seconds)", 5, 120, 5, "DoctrineTime");
        G("Long barrels: extra reach", 0, 4, 0.1f, "LongBarrels");
        G("Heavy plates: extra health share", 0, 1, 0.05f, "HeavyPlates");
        G("Fast reload: extra reload speed", 0, 1, 0.05f, "QuickLoaders");
        for (int i = own; i < list.Count; i++) list[i] = list[i] with { Group = "Base" };
        int endless = list.Count;
        G("Their first round is worth", 100, 2000, 10, "EndlessStart");
        G("Each round adds", 0, 500, 5, "EndlessMore");
        G("And that grows each round by", 0, 60, 1, "EndlessFaster");
        G("Who joins you is worth", 0, 1000, 10, "EndlessHelp");
        G("And grows each round by", 0, 100, 1, "EndlessHelpGrowth");
        G("More joins when no enemy horn was blown", 0, 400, 10, "EndlessQuiet");
        for (int i = endless; i < list.Count; i++) list[i] = list[i] with { Group = "Endless" };
        for (int i = 0; i < Units.Length; i++)
        {
            var s = Units[i]; var d = Defaults.Units[i];
            // A building takes far more than any soldier, so its slider for health goes on for longer.
            foreach (var u in UnitFields)
                list.Add(new(s.Name, u.Label, u.Min, d.Building && u.F.Name == "Hp" ? 1500 : u.Max, u.Step, () => (float)u.F.GetValue(s)!, v => u.F.SetValue(s, v), (float)u.F.GetValue(d)!));
        }
        AddAbilityEntries(list);
        AddRivalEntries(list);
        AddCaptainEntries(list);
        AddRaceEntries(list);
        return list;
    }

    static Tuning? _defaults;
    static Tuning Defaults => _defaults ??= new Tuning();

    /// <summary>Only values changed from the defaults are saved, so new defaults reach old saves.</summary>
    public string ToJson() => JsonSerializer.Serialize(Entries().Where(e => e.Get() != e.Default).ToDictionary(e => e.Group + "/" + e.Label, e => e.Get()));
    public void LoadJson(string json)
    {
        var d = JsonSerializer.Deserialize<Dictionary<string, float>>(json) ?? new();
        foreach (var e in Entries()) if (d.TryGetValue(e.Group + "/" + e.Label, out var v)) e.Set(Math.Clamp(v, e.Min, e.Max));
    }
}

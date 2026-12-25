using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Random keys, clicks and drags through the real mouse and keyboard handling, to find what no script would think of. The same seed presses the same things.</summary>
public partial class AutoPlay
{
    /// <summary>It never quits, and it leaves the window as it is.</summary>
    static readonly string[] HandsOff = ["Quit", "Full screen", "Borderless"];

    async void Monkey(int n, int seed)
    {
        var r = new Random(seed); var held = new List<(ulong Until, string Key)>(); var seen = new SortedDictionary<string, int>(); int away = 0, shut = 0; var fights = Campaign.All.Concat(Challenges.All).ToList();
        for (int i = 0; i < n && IsInsideTree(); i++)
        {
            string at = Main.I.Current?.GetType().Name ?? "nothing"; seen[at] = seen.GetValueOrDefault(at) + 1;
            // Menus and panels are part of it, but it comes back to the fight after a while.
            shut = TopLayer() == GetTree().Root ? 0 : shut + 1; if (shut > 15) { shut = 0; Key("Escape", true); Key("Escape", false); }
            if (at == nameof(BattleScreen)) away = 0; else if (++away > 60) { away = 0; Main.I.Fight(fights[r.Next(fights.Count)]); }
            var size = GetViewport().GetVisibleRect().Size; Vector2 Spot() => new(r.NextSingle() * size.X, r.NextSingle() < .5f ? size.Y * (.75f + .25f * r.NextSingle()) : r.NextSingle() * size.Y); var p = Spot(); int what = r.Next(100);
            if (what < 55)
            {
                var act = KeyMap.Actions[r.Next(KeyMap.Actions.Length)]; if ((act.Fixed || act.Id == "restart") && r.Next(5) > 0) continue; string key = r.Next(30) == 0 ? "Escape" : Keys.Map[act.Id], mod = r.Next(8) switch { 0 => "Ctrl+", 1 => "Shift+", 2 when r.Next(2) == 0 => "Alt+", _ => "" };
                Key(mod + key, true); held.Add((Time.GetTicksMsec() + (ulong)r.Next(20, 700), mod + key));
            }
            else if (!All<Button>().Any(b => HandsOff.Any(Says(b).Contains) && b.GetGlobalRect().Grow(4).HasPoint(p)))
            {
                var b = what < 82 ? MouseButton.Left : MouseButton.Right; _shift = r.Next(6) == 0; _ctrl = r.Next(8) == 0; Motion(p); Btn(p, b, true); if (what is >= 72 and < 82) { p = Spot(); Motion(p, MouseButtonMask.Left); } if (r.Next(3) > 0) await Rest(); Btn(p, b, false); _shift = _ctrl = false;
                if (what >= 94) { var w = r.Next(2) == 0 ? MouseButton.WheelUp : MouseButton.WheelDown; Btn(p, w, true); Btn(p, w, false); } else if (what >= 90) { Btn(p, MouseButton.Middle, true); Motion(Spot()); await Rest(); Btn(p, MouseButton.Middle, false); }
            }
            await Rest(); ulong now = Time.GetTicksMsec(); foreach (var (_, k) in held.Where(h => h.Until <= now)) Key(k, false); held.RemoveAll(h => h.Until <= now);
        }
        foreach (var (_, k) in held) Key(k, false); GD.Print($"auto: {n} random inputs from seed {seed}: {string.Join(", ", seen.Select(s => $"{s.Value} in {s.Key}"))}"); _wait = .2;
        SignalAwaiter Rest() => ToSignal(GetTree().CreateTimer(.01 + r.NextDouble() * .05), SceneTreeTimer.SignalName.Timeout);
    }
}

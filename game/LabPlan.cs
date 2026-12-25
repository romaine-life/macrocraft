using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>What the base does by itself in a lab fight: choose a plan, change it, and the fight behind is run again with it.</summary>
public static class LabPlan
{
    public static void Open(Control host, BuildPlan now, Action<BuildPlan> use)
    {
        var all = Profile.Plans.Concat(Profile.ShippedPlans).ToList(); var on = all.Find(p => p.Name == now.Name) ?? now; string was = Print(now); var m = new Modal("Standing orders", "What your base trains and builds by itself. Close this to see the fight again with them.", 1360);
        var body = new HBoxContainer { CustomMinimumSize = new(0, 660) }; body.AddThemeConstantOverride("separation", 20); m.Body.AddChild(body); var list = new VBoxContainer(); list.AddThemeConstantOverride("separation", 6); var pad = new MarginContainer().Fill(); pad.AddThemeConstantOverride("margin_right", 14); body.AddChild(new ScrollContainer { CustomMinimumSize = new(380, 0), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }.With(pad.With(list.Fill())));
        var edit = new PlanEditor(); body.AddChild(edit.Fill()); void Choose(BuildPlan p) { on = p; edit.Show(p); List(); }
        void List()
        {
            list.Clear(); void One(BuildPlan p) => list.AddChild(Modal.Choice(p.Name, p.Note, () => Choose(p), p.Name == on.Name)); if (Profile.Plans.Count > 0) { list.AddChild(Skin.Cap("Yours")); foreach (var p in Profile.Plans) One(p); }
            if (!Profile.Plans.Contains(on) && Profile.ShippedPlans.All(p => p.Name != on.Name)) { list.AddChild(Skin.Cap("From the fight")); One(on); } list.AddChild(Skin.Cap("From the game")); foreach (var p in Profile.ShippedPlans) One(p);
        }
        edit.Changed += List; edit.Copied += p => { on = p; List(); }; edit.Deleted += _ => Choose(Profile.ShippedPlans[^1]); m.Closed += () => { if (Print(on) != was) use(on); }; Choose(on); m.On(host);
    }
    static string Print(BuildPlan p) => string.Join("|", p.Lines.Select(l => PlanText.Describe(l) + l.On + l.X + l.Y));
}

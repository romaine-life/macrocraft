using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Anywhere a fight is on show, so that the marks for its goal can be drawn there: a battle, or a run in the lab.</summary>
public interface IStage
{
    Scenario Sc { get; }
    /// <summary>The moment on screen.</summary>
    Frame Now { get; }
    BattleView View { get; }
    /// <summary>The unit that has to survive, or zero.</summary>
    int Guarded { get; }
    /// <summary>The goal of the fight is close to being lost at the moment on screen.</summary>
    bool AtRisk { get; }
}

public partial class BattleScreen : IStage { Scenario IStage.Sc => Sc; Frame IStage.Now => Now; BattleView IStage.View => View; int IStage.Guarded => World.Protect; bool IStage.AtRisk => World.GoalAtRisk && Started && !Replaying; }

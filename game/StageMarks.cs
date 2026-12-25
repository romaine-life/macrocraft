using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>The live picture as a place where a fight is on show, so that a page can lay the marks of its goal over it.</summary>
public partial class MenuStage : IStage
{
    /// <summary>The fight in the picture now, or null before the first one is on the table.</summary>
    public Scenario? OnShow => _now;
    Scenario IStage.Sc => _now!; Frame IStage.Now => _b; BattleView IStage.View => _view; int IStage.Guarded => _w.Protect; bool IStage.AtRisk => _w.GoalAtRisk;
}

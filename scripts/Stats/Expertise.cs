using Godot;

namespace GodotTacticalRpg.Stats;

/// <summary>
/// Assigns a starting <see cref="StatsResource"/> to its child <see cref="Stats"/> node.
/// </summary>
[GlobalClass]
public partial class Expertise : Node
{
    [Export]
    public StatsResource? StartingStats { get; set; }

    [Export]
    public Godot.Collections.Array<string> StartingSkills { get; set; } = new();

    public Stats StatsNode { get; private set; } = null!;

    public override void _Ready()
    {
        StatsNode = GetNode<Stats>("Stats");

        if (StartingStats is null)
        {
            GD.PushError("Expertise needs a StatsResource (StartingStats) assigned.");
            return;
        }

        StatsNode.ImportStats(StartingStats);
    }
}

using Godot;

namespace GodotTacticalRpg.Stats;

public enum ActorStrategy
{
    Tank = 0,
    Flank = 1,
    Physical = 2,
    Distance = 3,
    Support = 4
}

/// <summary>
/// Pure data resource defining an actor's archetype and base statistics.
/// </summary>
[GlobalClass]
public partial class StatsResource : Resource
{
    [Export]
    public string OverrideName { get; set; } = string.Empty;

    [Export]
    public string Expertise { get; set; } = string.Empty;

    [ExportCategory("Init")]
    [Export]
    public ActorStrategy Strategy { get; set; } = ActorStrategy.Tank;

    [Export]
    public int Level { get; set; } = 1;

    [Export(PropertyHint.File, "*.png")]
    public string Sprite { get; set; } = "res://assets/textures/actor/";

    [ExportCategory("Base")]
    [Export]
    public int Movement { get; set; } = 3;

    [Export]
    public float Jump { get; set; } = 1.5f;

    [Export]
    public int MaxHealth { get; set; } = 5;

    [Export]
    public int MaxMp { get; set; } = 60;

    [ExportCategory("Offensive")]
    [Export]
    public int AttackRange { get; set; } = 1;

    [Export]
    public int AttackPower { get; set; } = 1;
}

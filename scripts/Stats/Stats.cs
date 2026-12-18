using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Stats;

/// <summary>
/// Runtime mutable statistics for an instantiated pawn.
/// </summary>
[GlobalClass]
public partial class Stats : Node
{
    public event Action<int, int>? HealthChanged;

    public Dictionary<string, float> Modifiers { get; } = new();
    public string OverrideName { get; set; } = string.Empty;
    public string Expertise { get; set; } = string.Empty;
    public ActorStrategy Strategy { get; set; } = ActorStrategy.Tank;
    public int Level { get; set; } = 1;

    public int Movement { get; set; }
    public float Jump { get; set; }
    public int MaxHealth { get; set; }
    public int CurrHealth { get; private set; }
    public string Sprite { get; set; } = string.Empty;

    public int AttackPower { get; set; }
    public int AttackRange { get; set; }

    public void ImportStats(StatsResource stats)
    {
        OverrideName = stats.OverrideName;
        Expertise = stats.Expertise;
        Strategy = stats.Strategy;
        Level = stats.Level;
        Movement = stats.Movement;
        // Preserve authored Jump height (> 0) without mutating the shared resource; fall back to floor(Movement / 2).
        Jump = stats.Jump > 0.0f ? stats.Jump : Mathf.Max(1.0f, Mathf.Floor(stats.Movement / 2.0f));
        MaxHealth = stats.MaxHealth;
        CurrHealth = MaxHealth;
        Sprite = stats.Sprite;
        AttackPower = stats.AttackPower;
        AttackRange = stats.AttackRange;
        HealthChanged?.Invoke(CurrHealth, MaxHealth);
    }

    public void ApplyToCurrHealth(int delta)
    {
        if (Core.DebugLog.DebugEnabled)
        {
            GD.Print($"Target initial health: {CurrHealth} - Applying delta: {delta}");
        }

        int nextHealth = Mathf.Clamp(CurrHealth + delta, 0, MaxHealth);
        CurrHealth = nextHealth;

        if (Core.DebugLog.DebugEnabled)
        {
            GD.Print($"Target final health: {CurrHealth}");
        }

        HealthChanged?.Invoke(CurrHealth, MaxHealth);
    }
}

using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Spells;

namespace GodotTacticalRpg.Stats;

/// <summary>
/// Runtime mutable statistics for an instantiated pawn.
/// </summary>
[GlobalClass]
public partial class Stats : Node
{
    public event Action<int, int>? HealthChanged;
    public event Action<int, int>? MpChanged;

    public Dictionary<string, float> Modifiers { get; } = new();
    public string OverrideName { get; set; } = string.Empty;
    public string Expertise { get; set; } = string.Empty;
    public ActorStrategy Strategy { get; set; } = ActorStrategy.Tank;
    public int Level { get; set; } = 1;

    public int Movement { get; set; }
    public float Jump { get; set; }
    public int MaxHealth { get; set; }
    public int CurrHealth { get; private set; }
    public int MaxMp { get; set; }
    public int CurrMp { get; private set; }
    public string Sprite { get; set; } = string.Empty;

    public int AttackPower { get; set; }
    public int AttackRange { get; set; }

    public StatusEffectType ActiveStatus { get; private set; } = StatusEffectType.None;
    public int StatusTurnsRemaining { get; private set; }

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
        MaxMp = Mathf.Max(0, stats.MaxMp);
        CurrMp = MaxMp;
        Sprite = stats.Sprite;
        AttackPower = stats.AttackPower;
        AttackRange = stats.AttackRange;
        ClearStatus();
        HealthChanged?.Invoke(CurrHealth, MaxHealth);
        MpChanged?.Invoke(CurrMp, MaxMp);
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

    public bool SpendMp(int amount)
    {
        if (amount <= 0)
        {
            return true;
        }

        if (CurrMp < amount)
        {
            return false;
        }

        CurrMp -= amount;
        MpChanged?.Invoke(CurrMp, MaxMp);
        return true;
    }

    public void RestoreMp(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        int nextMp = Mathf.Clamp(CurrMp + amount, 0, MaxMp);
        if (nextMp != CurrMp)
        {
            CurrMp = nextMp;
            MpChanged?.Invoke(CurrMp, MaxMp);
        }
    }

    public void ApplyStatus(StatusEffectType status, int duration)
    {
        if (status == StatusEffectType.None || duration <= 0)
        {
            ClearStatus();
            return;
        }

        ActiveStatus = status;
        StatusTurnsRemaining = duration;
    }

    public void ClearStatus()
    {
        ActiveStatus = StatusEffectType.None;
        StatusTurnsRemaining = 0;
    }

    public (int hpDelta, string? statusText, bool expired) TickStatus()
    {
        if (ActiveStatus == StatusEffectType.None || StatusTurnsRemaining <= 0)
        {
            return (0, null, false);
        }

        StatusTurnsRemaining--;
        bool expired = StatusTurnsRemaining <= 0;
        int hpDelta = 0;
        string? statusText = null;

        switch (ActiveStatus)
        {
            case StatusEffectType.Burn:
                hpDelta = -4;
                statusText = "Burn -4";
                break;
            case StatusEffectType.Poison:
                hpDelta = -3;
                statusText = "Poison -3";
                break;
            case StatusEffectType.Regen:
                hpDelta = 5;
                statusText = "Regen +5";
                break;
            case StatusEffectType.Doom:
                if (expired)
                {
                    hpDelta = -10;
                    statusText = "DOOM -10";
                }
                else
                {
                    statusText = $"Doom ({StatusTurnsRemaining})";
                }
                break;
            case StatusEffectType.Freeze:
                statusText = expired ? "Thawed" : "Frozen";
                break;
            case StatusEffectType.Shock:
                statusText = expired ? "Recovered" : "Shocked";
                break;
            case StatusEffectType.Haste:
                statusText = expired ? "Haste Ended" : "Haste";
                break;
            case StatusEffectType.Protect:
                statusText = expired ? "Protect Ended" : "Protect";
                break;
            case StatusEffectType.Shell:
                statusText = expired ? "Shell Ended" : "Shell";
                break;
            case StatusEffectType.Slow:
                statusText = expired ? "Slow Ended" : "Slow";
                break;
        }

        if (expired)
        {
            ClearStatus();
        }

        return (hpDelta, statusText, expired);
    }
}

using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx;

/// <summary>
/// Base class for self-cleaning, deterministically scrubbable procedural 3D VFX nodes.
/// </summary>
public abstract partial class VfxBaseEffect : Node3D
{
    private bool _hasCompleted;
    private Vector3[]? _fallbackImpactPoints;

    public VfxSpellContext Context { get; private set; } = null!;
    public VfxPalette Palette { get; private set; }
    public float Elapsed { get; protected set; }
    public float Duration { get; protected set; } = 1.6f;
    public float ImpactTime { get; protected set; } = 0.7f;
    public bool HasTriggeredImpact { get; protected set; }
    public bool IsFinished { get; protected set; }
    public bool BlocksTurn { get; protected set; } = true;

    /// <summary>
    /// Binds <paramref name="context"/>, resolves its palette, runs <see cref="OnSetup"/>, and evaluates frame 0.
    /// </summary>
    public void Initialize(VfxSpellContext context)
    {
        Context = context ?? new VfxSpellContext();
        Palette = VfxPalettes.Get(Context.Theme);
        Elapsed = 0.0f;
        HasTriggeredImpact = false;
        IsFinished = false;
        _hasCompleted = false;
        _fallbackImpactPoints = null;

        OnSetup();
        OnUpdate(0.0f, 0.0f);
    }

    /// <summary>
    /// Deterministically scrubs this effect to <paramref name="timeSeconds"/> (used for showcase scrubbing).
    /// </summary>
    public void SeekTo(float timeSeconds)
    {
        if (Context is null)
        {
            return;
        }

        Elapsed = Mathf.Clamp(timeSeconds, 0.0f, Duration);
        TriggerImpactIfReady();
        OnUpdate(Elapsed, 0.0f);
    }

    public override void _Process(double delta)
    {
        if (Context is null || IsFinished)
        {
            return;
        }

        float dt = (float)delta;
        Elapsed += dt;

        TriggerImpactIfReady();
        OnUpdate(Mathf.Min(Elapsed, Duration), dt);

        if (Elapsed >= Duration && !_hasCompleted)
        {
            _hasCompleted = true;
            IsFinished = true;
            Context.OnComplete?.Invoke();
            QueueFree();
        }
    }

    /// <summary>
    /// Called once during <see cref="Initialize"/> to construct child meshes, lights, and emitters.
    /// </summary>
    protected virtual void OnSetup()
    {
    }

    /// <summary>
    /// Called once when <see cref="Elapsed"/> reaches or passes <see cref="ImpactTime"/>.
    /// </summary>
    protected virtual void OnImpactBeat()
    {
    }

    /// <summary>
    /// Updates procedural animation state for the current effect age <paramref name="t"/>.
    /// </summary>
    protected abstract void OnUpdate(float t, float dt);

    /// <summary>
    /// Returns affected tile positions if supplied, otherwise a single-element list containing <see cref="VfxSpellContext.TargetPos"/>.
    /// </summary>
    protected IReadOnlyList<Vector3> GetImpactPoints()
    {
        if (Context.AffectedPositions is { Count: > 0 } affected)
        {
            return affected;
        }

        _fallbackImpactPoints ??= new[] { Context.TargetPos };
        return _fallbackImpactPoints;
    }

    private void TriggerImpactIfReady()
    {
        if (HasTriggeredImpact || Elapsed < ImpactTime)
        {
            return;
        }

        HasTriggeredImpact = true;
        OnImpactBeat();
        Context.OnImpact?.Invoke();
    }
}

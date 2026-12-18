using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx;

/// <summary>
/// Immutable execution context passed when spawning a procedural spell VFX instance.
/// </summary>
public sealed class VfxSpellContext
{
    public string SpellId { get; init; } = string.Empty;
    public string SpellName { get; init; } = string.Empty;
    public Vector3 CasterPos { get; init; }
    public Vector3 TargetPos { get; init; }
    public IReadOnlyList<Vector3> AffectedPositions { get; init; } = Array.Empty<Vector3>();
    public IReadOnlyList<Vector3> TargetUnitPositions { get; init; } = Array.Empty<Vector3>();
    public VfxTheme Theme { get; init; } = VfxTheme.Arcane;
    public float Scale { get; init; } = 1.0f;
    public VfxFeel? Feel { get; init; }
    public Action? OnImpact { get; init; }
    public Action? OnComplete { get; init; }
}

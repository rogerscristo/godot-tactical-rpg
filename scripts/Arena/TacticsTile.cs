using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Combat;
using GodotTacticalRpg.Core;

namespace GodotTacticalRpg.Arena;

/// <summary>
/// Interactive tactical grid tile supporting reactive highlight visuals,
/// neighbor queries, occupancy detection, and BFS pathfinding state.
/// </summary>
[GlobalClass]
public partial class TacticsTile : StaticBody3D
{
    private MeshInstance3D? _mesh;
    private TacticsTileRaycast? _raycast;
    private bool _reachable;
    private bool _attackable;
    private bool _hover;
    private bool _spellTargetable;
    private bool _spellAreaPreview;
    private bool _spellIsBeneficial;

    public bool Reachable
    {
        get => _reachable;
        set
        {
            if (_reachable == value)
            {
                return;
            }

            _reachable = value;
            UpdateVisual();
        }
    }

    public bool Attackable
    {
        get => _attackable;
        set
        {
            if (_attackable == value)
            {
                return;
            }

            _attackable = value;
            UpdateVisual();
        }
    }

    public bool Hover
    {
        get => _hover;
        set
        {
            if (_hover == value)
            {
                return;
            }

            _hover = value;
            UpdateVisual();
        }
    }

    public bool SpellTargetable
    {
        get => _spellTargetable;
        set
        {
            if (_spellTargetable == value)
            {
                return;
            }

            _spellTargetable = value;
            UpdateVisual();
        }
    }

    public bool SpellAreaPreview
    {
        get => _spellAreaPreview;
        set
        {
            if (_spellAreaPreview == value)
            {
                return;
            }

            _spellAreaPreview = value;
            UpdateVisual();
        }
    }

    public bool SpellIsBeneficial
    {
        get => _spellIsBeneficial;
        set
        {
            if (_spellIsBeneficial == value)
            {
                return;
            }

            _spellIsBeneficial = value;
            UpdateVisual();
        }
    }

    public TacticsTile? PathfindingRoot { get; set; }
    public float PathfindingDistance { get; set; }

    public override void _Ready()
    {
        _mesh ??= GetNodeOrNull<MeshInstance3D>("Tile");
        _raycast ??= GetNodeOrNull<TacticsTileRaycast>("RayCasting");
    }

    /// <summary>
    /// Binds the tile mesh, instantiates the raycast probe, and hides the initial overlay.
    /// </summary>
    public void ConfigureTile(MeshInstance3D meshInstance, PackedScene raycastScene)
    {
        _mesh = meshInstance;

        if (_raycast is null)
        {
            Node instance = raycastScene.Instantiate();
            if (instance is TacticsTileRaycast raycast)
            {
                _raycast = raycast;
                AddChild(_raycast);
            }
            else
            {
                GD.PushError($"Expected {nameof(TacticsTileRaycast)} from raycast scene, got {instance.GetType().Name}.");
                instance.QueueFree();
            }
        }

        _hover = false;
        ResetMarkers();
        // Force initial visual sync because _hover/_reachable/_attackable all start false.
        UpdateVisual();
    }

    /// <summary>
    /// Resets pathfinding and range markers while intentionally preserving <see cref="Hover"/>.
    /// </summary>
    public void ResetMarkers()
    {
        PathfindingRoot = null;
        PathfindingDistance = 0.0f;
        _reachable = false;
        _attackable = false;
        _spellTargetable = false;
        _spellAreaPreview = false;
        _spellIsBeneficial = false;
        UpdateVisual();
    }

    /// <summary>
    /// Returns all adjacent tiles reachable within <paramref name="maxHeight"/>.
    /// </summary>
    public List<TacticsTile> GetNeighbors(float maxHeight)
    {
        return _raycast?.GetAllNeighbors(maxHeight) ?? new List<TacticsTile>();
    }

    /// <summary>
    /// Returns the living pawn currently occupying this tile, or <c>null</c> if none or blocked by another collider.
    /// </summary>
    public TacticsPawn? GetTileOccupier()
    {
        TacticsPawn? occupier = _raycast?.GetObjectAbove() as TacticsPawn;
        return occupier is not null && occupier.IsAlive() ? occupier : null;
    }

    /// <summary>
    /// Returns whether any blocking collider or living pawn is positioned directly above this tile.
    /// </summary>
    public bool IsTaken()
    {
        Node3D? objectAbove = _raycast?.GetObjectAbove();
        if (objectAbove is null)
        {
            return false;
        }

        return objectAbove is not TacticsPawn occupier || occupier.IsAlive();
    }

    private void UpdateVisual()
    {
        if (_mesh is null)
        {
            return;
        }

        _mesh.Visible = _spellAreaPreview || _attackable || _spellTargetable || _reachable || _hover;

        if (_spellAreaPreview)
        {
            _mesh.MaterialOverride = _spellIsBeneficial
                ? TacticsConfig.HealAoEMaterial
                : TacticsConfig.SpellAoEMaterial;
        }
        else if (_attackable)
        {
            _mesh.MaterialOverride = _hover
                ? TacticsConfig.HoverAttackableMaterial
                : TacticsConfig.AttackableMaterial;
        }
        else if (_spellTargetable)
        {
            _mesh.MaterialOverride = _spellIsBeneficial
                ? TacticsConfig.HealRangeMaterial
                : TacticsConfig.SpellRangeMaterial;
        }
        else if (_reachable)
        {
            _mesh.MaterialOverride = _hover
                ? TacticsConfig.ReachableHoverMaterial
                : TacticsConfig.ReachableMaterial;
        }
        else if (_hover)
        {
            _mesh.MaterialOverride = TacticsConfig.HoverMaterial;
        }
    }
}

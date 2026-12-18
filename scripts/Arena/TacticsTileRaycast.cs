using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Arena;

/// <summary>
/// Raycast probe attached to each <see cref="TacticsTile"/> to discover
/// adjacent tiles within jump height and any collider standing above the tile.
/// </summary>
[GlobalClass]
public partial class TacticsTileRaycast : Node3D
{
    private RayCast3D[] _neighborRays = Array.Empty<RayCast3D>();
    private RayCast3D? _aboveRay;
    private bool _initialized;

    public override void _Ready()
    {
        EnsureInitialized();
    }

    /// <summary>
    /// Returns all directly adjacent <see cref="TacticsTile"/> neighbors within
    /// <paramref name="maxHeight"/> vertical distance from the parent tile.
    /// </summary>
    public List<TacticsTile> GetAllNeighbors(float maxHeight)
    {
        EnsureInitialized();

        var neighbors = new List<TacticsTile>(_neighborRays.Length);
        if (_neighborRays.Length == 0)
        {
            return neighbors;
        }

        float parentY = (GetParent() as Node3D)?.GlobalPosition.Y ?? GlobalPosition.Y;

        foreach (RayCast3D ray in _neighborRays)
        {
            ray.ForceRaycastUpdate();
            if (ray.GetCollider() is TacticsTile tile &&
                Mathf.Abs(tile.GlobalPosition.Y - parentY) <= maxHeight)
            {
                neighbors.Add(tile);
            }
        }

        return neighbors;
    }

    /// <summary>
    /// Returns the <see cref="Node3D"/> directly above this tile, or <c>null</c> if unoccupied.
    /// </summary>
    public Node3D? GetObjectAbove()
    {
        EnsureInitialized();

        if (_aboveRay is null)
        {
            return null;
        }

        _aboveRay.ForceRaycastUpdate();
        return _aboveRay.GetCollider() as Node3D;
    }

    private void EnsureInitialized()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;

        Node? neighborsNode = GetNodeOrNull("Neighbors");
        if (neighborsNode is not null)
        {
            var rays = new List<RayCast3D>(neighborsNode.GetChildCount());
            foreach (Node child in neighborsNode.GetChildren())
            {
                if (child is RayCast3D ray)
                {
                    ray.Enabled = false;
                    rays.Add(ray);
                }
            }

            _neighborRays = rays.ToArray();
        }

        _aboveRay = GetNodeOrNull<RayCast3D>("Above");
        if (_aboveRay is not null)
        {
            _aboveRay.Enabled = false;
        }
    }
}

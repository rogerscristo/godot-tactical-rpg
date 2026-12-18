using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Combat;
using GodotTacticalRpg.Core;
using GodotTacticalRpg.Spells;

namespace GodotTacticalRpg.Arena;

/// <summary>
/// Manages arena tile conversion, neighbor/BFS pathfinding, range highlighting,
/// and AI target-tile / weakest-target queries.
/// </summary>
[GlobalClass]
public partial class TacticsArena : Node3D
{
    private const string RaycastScenePath = "res://data/modules/tactics/level/arena/tile/raycast/tile_raycasting.tscn";

    private readonly List<TacticsTile> _tiles = new();
    private Node3D? _tilesNode;
    private TacticsSession? _session;

    public IReadOnlyList<TacticsTile> Tiles => _tiles;

    public override void _Ready()
    {
        _tilesNode = GetNodeOrNull<Node3D>("Tiles");
    }

    public override void _ExitTree()
    {
        if (_session is not null && ReferenceEquals(_session.Arena, this))
        {
            _session.Arena = null;
        }

        _session = null;
    }

    /// <summary>
    /// Binds this arena controller to the active <see cref="TacticsSession"/>.
    /// </summary>
    public void BindSession(TacticsSession session)
    {
        _session = session;
        session.Arena = this;
    }

    /// <summary>
    /// Converts child <see cref="MeshInstance3D"/> tile nodes under <c>Tiles</c> into
    /// <see cref="TacticsTile"/> static bodies with reparented collision shapes and raycast probes.
    /// </summary>
    public void ConfigureTiles()
    {
        Node3D? tilesNode = GetTilesNode();
        if (tilesNode is null)
        {
            GD.PushError($"{nameof(TacticsArena)}: Missing 'Tiles' child node.");
            return;
        }

        PackedScene? raycastScene = GD.Load<PackedScene>(RaycastScenePath);
        if (raycastScene is null)
        {
            GD.PushError($"{nameof(TacticsArena)}: Failed to load raycast scene at '{RaycastScenePath}'.");
            return;
        }

        tilesNode.Visible = true;
        _tiles.Clear();

        var meshes = new List<MeshInstance3D>();
        foreach (Node child in tilesNode.GetChildren())
        {
            if (child is TacticsTile existingTile)
            {
                _tiles.Add(existingTile);
            }
            else if (child is MeshInstance3D mesh)
            {
                meshes.Add(mesh);
            }
        }

        foreach (MeshInstance3D mesh in meshes)
        {
            mesh.CreateTrimeshCollision();

            StaticBody3D? tempBody = mesh.GetChildCount() > 0 ? mesh.GetChildOrNull<StaticBody3D>(0) : null;
            if (tempBody is null)
            {
                GD.PushError($"{nameof(TacticsArena)}: CreateTrimeshCollision did not create a StaticBody3D for '{mesh.Name}'.");
                continue;
            }

            CollisionShape3D? collisionShape = tempBody.GetChildCount() > 0 ? tempBody.GetChildOrNull<CollisionShape3D>(0) : null;

            var tile = new TacticsTile
            {
                Name = $"{mesh.Name}_Body",
                Transform = mesh.Transform,
                CollisionLayer = 1,
                CollisionMask = 1
            };

            if (collisionShape is not null)
            {
                Transform3D preservedTransform = tempBody.Transform * collisionShape.Transform;
                tempBody.RemoveChild(collisionShape);
                tile.AddChild(collisionShape);
                collisionShape.Transform = preservedTransform;
            }

            mesh.RemoveChild(tempBody);
            tempBody.Free();

            mesh.Transform = Transform3D.Identity;
            mesh.Name = "Tile";

            tilesNode.RemoveChild(mesh);
            tile.AddChild(mesh);
            tilesNode.AddChild(tile);

            tile.ConfigureTile(mesh, raycastScene);
            _tiles.Add(tile);
        }
    }

    /// <summary>
    /// Resets pathfinding and reach/attack markers on every tile.
    /// </summary>
    public void ResetAllTileMarkers()
    {
        foreach (TacticsTile tile in _tiles)
        {
            tile.ResetMarkers();
        }
    }

    /// <summary>
    /// Resets pathfinding/range markers and clears hover highlights on every tile.
    /// </summary>
    public void ClearAllHighlights()
    {
        foreach (TacticsTile tile in _tiles)
        {
            tile.ResetMarkers();
            tile.Hover = false;
        }
    }

    /// <summary>
    /// Runs breadth-first traversal from <paramref name="rootTile"/> within <paramref name="maxHeight"/>.
    /// When <paramref name="alliesOnMap"/> is null or empty (attack-range pass), occupied tiles are traversed.
    /// </summary>
    public void ProcessSurroundingTiles(
        TacticsTile? rootTile,
        float maxHeight,
        IReadOnlyCollection<TacticsPawn>? alliesOnMap = null)
    {
        if (rootTile is null)
        {
            return;
        }

        bool allowOccupiedTraversal = alliesOnMap is null || alliesOnMap.Count == 0;
        var queue = new Queue<TacticsTile>();
        queue.Enqueue(rootTile);

        while (queue.Count > 0)
        {
            TacticsTile currTile = queue.Dequeue();

            foreach (TacticsTile neighbor in currTile.GetNeighbors(maxHeight))
            {
                if (neighbor.PathfindingRoot is not null || neighbor == rootTile)
                {
                    continue;
                }

                if (!neighbor.IsTaken() || allowOccupiedTraversal)
                {
                    neighbor.PathfindingRoot = currTile;
                    neighbor.PathfindingDistance = currTile.PathfindingDistance + 1.0f;
                    queue.Enqueue(neighbor);
                }
            }
        }
    }

    /// <summary>
    /// Traces <see cref="TacticsTile.PathfindingRoot"/> from <paramref name="to"/> back to the root,
    /// marks path tiles as hovered, and returns world positions in start-to-destination FIFO order.
    /// </summary>
    public Queue<Vector3> GetPathfindingTileStack(TacticsTile? to)
    {
        var reversedPositions = new Stack<Vector3>();
        TacticsTile? current = to;

        while (current is not null)
        {
            current.Hover = true;
            reversedPositions.Push(current.GlobalPosition);
            current = current.PathfindingRoot;
        }

        return new Queue<Vector3>(reversedPositions);
    }

    /// <summary>
    /// Finds the nearest reachable tile adjacent to any living target pawn, walking back along
    /// <see cref="TacticsTile.PathfindingRoot"/> until a <see cref="TacticsTile.Reachable"/> tile is found.
    /// </summary>
    public TacticsTile? GetNearestTargetAdjacentTile(TacticsPawn pawn, IEnumerable<TacticsPawn> targetPawns)
    {
        if (pawn is null)
        {
            return null;
        }

        TacticsTile? nearestTarget = null;

        foreach (TacticsPawn target in targetPawns)
        {
            if (!target.IsAlive())
            {
                continue;
            }

            TacticsTile? targetTile = target.GetTile();
            if (targetTile is null)
            {
                continue;
            }

            foreach (TacticsTile neighbor in targetTile.GetNeighbors(pawn.Stats.Jump))
            {
                if (neighbor.PathfindingDistance > 0.0f &&
                    !neighbor.IsTaken() &&
                    (nearestTarget is null || neighbor.PathfindingDistance < nearestTarget.PathfindingDistance))
                {
                    nearestTarget = neighbor;
                }
            }
        }

        while (nearestTarget is not null && !nearestTarget.Reachable)
        {
            nearestTarget = nearestTarget.PathfindingRoot;
        }

        if (nearestTarget is not null)
        {
            return nearestTarget;
        }

        DebugLog.LogNoSpam("nearest_target", pawn);
        return pawn.GetTile();
    }

    /// <summary>
    /// Returns the living candidate pawn with the lowest current health whose tile is marked attackable.
    /// </summary>
    public TacticsPawn? GetWeakestAttackablePawn(IEnumerable<TacticsPawn> candidates)
    {
        TacticsPawn? weakest = null;

        foreach (TacticsPawn candidate in candidates)
        {
            if (!candidate.IsAlive())
            {
                continue;
            }

            if (candidate.GetTile()?.Attackable != true)
            {
                continue;
            }

            if (weakest is null || candidate.Stats.CurrHealth < weakest.Stats.CurrHealth)
            {
                weakest = candidate;
            }
        }

        return weakest;
    }

    /// <summary>
    /// Clears hover highlights across all tiles (including multi-tile paths) and optionally hovers <paramref name="tile"/>.
    /// </summary>
    public void MarkHoverTile(TacticsTile? tile)
    {
        foreach (TacticsTile t in _tiles)
        {
            if (t != tile)
            {
                t.Hover = false;
            }
        }

        if (tile is not null)
        {
            tile.Hover = true;
        }
    }

    /// <summary>
    /// Marks tiles within <paramref name="maxDistance"/> that are unoccupied (or <paramref name="root"/>) as reachable.
    /// </summary>
    public void MarkReachableTiles(TacticsTile? root, float maxDistance)
    {
        foreach (TacticsTile t in _tiles)
        {
            t.Reachable = t == root ||
                (t.PathfindingDistance > 0.0f && t.PathfindingDistance <= maxDistance && !t.IsTaken());
        }
    }

    /// <summary>
    /// Marks tiles within <paramref name="maxDistance"/> (or <paramref name="root"/>) as attackable.
    /// </summary>
    public void MarkAttackableTiles(TacticsTile? root, float maxDistance)
    {
        foreach (TacticsTile t in _tiles)
        {
            t.Attackable = t == root ||
                (t.PathfindingDistance > 0.0f && t.PathfindingDistance <= maxDistance);
        }
    }

    /// <summary>
    /// Marks tiles within <paramref name="maxDistance"/> (or <paramref name="root"/>) as spell-targetable.
    /// </summary>
    public void MarkSpellRangeTiles(TacticsTile? root, float maxDistance, bool isBeneficial)
    {
        foreach (TacticsTile t in _tiles)
        {
            t.SpellIsBeneficial = isBeneficial;
            t.SpellTargetable = t == root ||
                (t.PathfindingDistance > 0.0f && t.PathfindingDistance <= maxDistance);
        }
    }

    /// <summary>
    /// Clears spell AoE preview highlights across all tiles.
    /// </summary>
    public void ClearSpellAreaPreview()
    {
        foreach (TacticsTile t in _tiles)
        {
            t.SpellAreaPreview = false;
        }
    }

    /// <summary>
    /// Highlights all <paramref name="previewTiles"/> as the active spell area of effect.
    /// </summary>
    public void MarkSpellAreaPreview(IReadOnlyList<TacticsTile> previewTiles, bool isBeneficial)
    {
        ClearSpellAreaPreview();
        foreach (TacticsTile t in previewTiles)
        {
            t.SpellIsBeneficial = isBeneficial;
            t.SpellAreaPreview = true;
        }
    }

    /// <summary>
    /// Computes all arena tiles affected by a spell centered at <paramref name="center"/>.
    /// </summary>
    public List<TacticsTile> GetTilesInArea(
        TacticsTile center,
        int radius,
        SpellAreaShape shape,
        TacticsTile? casterTile = null)
    {
        var result = new List<TacticsTile>();

        switch (shape)
        {
            case SpellAreaShape.Single:
            case SpellAreaShape.AllEnemies:
            case SpellAreaShape.AllAllies:
                result.Add(center);
                return result;

            case SpellAreaShape.Self:
                result.Add(casterTile ?? center);
                return result;

            case SpellAreaShape.Diamond:
                foreach (TacticsTile t in _tiles)
                {
                    float dx = Mathf.Abs(t.GlobalPosition.X - center.GlobalPosition.X);
                    float dz = Mathf.Abs(t.GlobalPosition.Z - center.GlobalPosition.Z);
                    float dy = Mathf.Abs(t.GlobalPosition.Y - center.GlobalPosition.Y);
                    int manhattan = Mathf.RoundToInt(dx + dz);
                    if (manhattan <= radius && dy <= 3.5f)
                    {
                        result.Add(t);
                    }
                }
                break;

            case SpellAreaShape.Cross:
                foreach (TacticsTile t in _tiles)
                {
                    float dx = Mathf.Abs(t.GlobalPosition.X - center.GlobalPosition.X);
                    float dz = Mathf.Abs(t.GlobalPosition.Z - center.GlobalPosition.Z);
                    float dy = Mathf.Abs(t.GlobalPosition.Y - center.GlobalPosition.Y);
                    int manhattan = Mathf.RoundToInt(dx + dz);
                    if ((dx < 0.45f || dz < 0.45f) && manhattan <= radius && dy <= 3.5f)
                    {
                        result.Add(t);
                    }
                }
                break;

            case SpellAreaShape.Ring:
                if (radius <= 0)
                {
                    result.Add(center);
                    return result;
                }

                foreach (TacticsTile t in _tiles)
                {
                    float dx = Mathf.Abs(t.GlobalPosition.X - center.GlobalPosition.X);
                    float dz = Mathf.Abs(t.GlobalPosition.Z - center.GlobalPosition.Z);
                    float dy = Mathf.Abs(t.GlobalPosition.Y - center.GlobalPosition.Y);
                    int manhattan = Mathf.RoundToInt(dx + dz);
                    bool inRing = radius == 1
                        ? manhattan >= 1 && manhattan <= radius
                        : manhattan == radius;
                    if (inRing && dy <= 3.5f)
                    {
                        result.Add(t);
                    }
                }
                break;

            case SpellAreaShape.Line:
                if (casterTile is null || casterTile == center)
                {
                    result.Add(center);
                    return result;
                }

                float rawDx = center.GlobalPosition.X - casterTile.GlobalPosition.X;
                float rawDz = center.GlobalPosition.Z - casterTile.GlobalPosition.Z;
                int stepX = 0;
                int stepZ = 0;
                if (Mathf.Abs(rawDx) >= Mathf.Abs(rawDz))
                {
                    stepX = rawDx >= 0.0f ? 1 : -1;
                }
                else
                {
                    stepZ = rawDz >= 0.0f ? 1 : -1;
                }

                int length = Mathf.Max(radius, 3);
                int distToCenter = Mathf.Max(
                    1,
                    Mathf.RoundToInt(Mathf.Abs(rawDx) * Mathf.Abs(stepX) + Mathf.Abs(rawDz) * Mathf.Abs(stepZ)));
                int startStep = distToCenter > length ? distToCenter - length + 1 : 1;

                for (int i = startStep; i < startStep + length; i++)
                {
                    float targetX = casterTile.GlobalPosition.X + i * stepX;
                    float targetZ = casterTile.GlobalPosition.Z + i * stepZ;
                    TacticsTile? bestTile = null;
                    float bestDy = float.MaxValue;

                    foreach (TacticsTile t in _tiles)
                    {
                        float dy = Mathf.Abs(t.GlobalPosition.Y - center.GlobalPosition.Y);
                        if (Mathf.Abs(t.GlobalPosition.X - targetX) < 0.45f
                            && Mathf.Abs(t.GlobalPosition.Z - targetZ) < 0.45f
                            && dy <= 3.5f
                            && dy < bestDy)
                        {
                            bestDy = dy;
                            bestTile = t;
                        }
                    }

                    if (bestTile is not null && !result.Contains(bestTile))
                    {
                        result.Add(bestTile);
                    }
                }
                break;
        }

        if (result.Count == 0)
        {
            result.Add(center);
        }

        return result;
    }

    private Node3D? GetTilesNode()
    {
        _tilesNode ??= GetNodeOrNull<Node3D>("Tiles");
        return _tilesNode;
    }
}

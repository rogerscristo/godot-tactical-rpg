using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Arena;
using GodotTacticalRpg.Core;
using GodotTacticalRpg.Spells;

namespace GodotTacticalRpg.Combat;

/// <summary>
/// Opponent AI faction controller managing unit selection, nearest-enemy pathfinding,
/// movement completion checks, and weakest-target attack selection.
/// </summary>
[GlobalClass]
public partial class TacticsOpponent : TacticsParticipant
{
    private int _spellCastCounter;
    public override bool IsPawnConfigured()
    {
        foreach (Node child in GetChildren())
        {
            if (child is TacticsPawn pawn && !pawn.Center())
            {
                return false;
            }
        }

        return true;
    }

    public void ChoosePawn()
    {
        if (Session is null || Arena is null)
        {
            return;
        }

        Arena.ClearAllHighlights();
        foreach (Node child in GetChildren())
        {
            if (child is TacticsPawn pawn && pawn.CanAct() && pawn.IsAlive())
            {
                Session.CurrPawn = pawn;
                Session.OpponentStage = OpponentTurnStage.ChaseNearestEnemy;
                return;
            }
        }
    }

    public void ChaseNearestEnemy()
    {
        if (Session is null || Arena is null)
        {
            return;
        }

        TacticsPawn? currPawn = Session.CurrPawn;
        if (currPawn is null)
        {
            Session.OpponentStage = OpponentTurnStage.ChoosePawn;
            return;
        }

        if (!currPawn.CanMove)
        {
            Session.OpponentStage = currPawn.CanAttack
                ? OpponentTurnStage.ChooseTarget
                : OpponentTurnStage.ChoosePawn;
            return;
        }

        Arena.ResetAllTileMarkers();
        TacticsTile? currentTile = currPawn.GetTile();
        if (currentTile is null)
        {
            currPawn.CanMove = false;
            Session.OpponentStage = OpponentTurnStage.ChooseTarget;
            return;
        }

        Arena.ProcessSurroundingTiles(currentTile, currPawn.Stats.Jump, GetPawns());
        Arena.MarkReachableTiles(currentTile, currPawn.Stats.Movement);

        TacticsTile? to = Arena.GetNearestTargetAdjacentTile(currPawn, GetPlayerPawns());
        if (to is null || to == currentTile)
        {
            DebugLog.LogNoSpam("nearest_target", currPawn.Name);
            currPawn.CanMove = false;
            Session.CameraTarget = currPawn;
            Session.OpponentStage = OpponentTurnStage.ChooseTarget;
            return;
        }

        Queue<Vector3> path = Arena.GetPathfindingTileStack(to);
        Arena.ResetAllTileMarkers();
        if (path.Count == 0)
        {
            DebugLog.LogNoSpam("nearest_target", currPawn.Name);
            currPawn.CanMove = false;
            Session.CameraTarget = currPawn;
            Session.OpponentStage = OpponentTurnStage.ChooseTarget;
            return;
        }

        currPawn.SetPath(path);
        Session.CameraTarget = to;
        DebugLog.LogNoSpam("nearest_target_found", to.Name);
        if (DebugLog.DebugEnabled)
        {
            GD.PrintRich($"[color=orange]{currPawn.Name} moving to [i]{to.Name}[/i][/color]");
            GD.PrintRich("[color=cyan]Camera target updated to destination tile.[/color]");
        }

        Session.OpponentStage = OpponentTurnStage.WaitForMovement;
    }

    public void IsPawnDoneMoving()
    {
        if (Session is null)
        {
            return;
        }

        TacticsPawn? currPawn = Session.CurrPawn;
        if (currPawn is null || !currPawn.HasPendingPath)
        {
            if (DebugLog.DebugEnabled)
            {
                GD.PrintRich("[color=orange]Pawn is done moving.[/color]");
            }

            Session.OpponentStage = OpponentTurnStage.ChooseTarget;
        }
    }

    public void ChoosePawnToAttack()
    {
        if (Session is null || Arena is null)
        {
            return;
        }

        TacticsPawn? currPawn = Session.CurrPawn;
        if (currPawn is null)
        {
            Session.OpponentStage = OpponentTurnStage.ChoosePawn;
            return;
        }

        Arena.ResetAllTileMarkers();
        TacticsTile? currentTile = currPawn.GetTile();

        if (TrySelectOffensiveSpell(currPawn, currentTile))
        {
            return;
        }

        Arena.ResetAllTileMarkers();
        float maxHeight = Mathf.Min(Mathf.Max(currPawn.Stats.Jump, 2.0f), 2.5f);
        Arena.ProcessSurroundingTiles(currentTile, maxHeight);
        Arena.MarkAttackableTiles(currentTile, currPawn.Stats.AttackRange);

        Session.AttackablePawn = Arena.GetWeakestAttackablePawn(GetPlayerPawns());
        if (Session.AttackablePawn is not null)
        {
            if (DebugLog.DebugEnabled)
            {
                GD.PrintRich($"[color=orange]Weakest target detected: {Session.AttackablePawn.Name}[/color]");
            }

            Session.AttackablePawn.ShowPawnStats(true);
            Session.CameraTarget = Session.AttackablePawn;
        }
        else if (DebugLog.DebugEnabled)
        {
            GD.PrintRich("[color=orange]No target detected.[/color]");
        }

        Session.OpponentStage = OpponentTurnStage.Attack;
    }

    private bool TrySelectOffensiveSpell(TacticsPawn currPawn, TacticsTile? currentTile)
    {
        if (Session is null || Arena is null || currentTile is null || !currPawn.CanAttack)
        {
            return false;
        }

        Arena.ProcessSurroundingTiles(currentTile, 3.0f);

        var livingPlayers = new List<(TacticsPawn Pawn, TacticsTile Tile)>();
        foreach (TacticsPawn playerPawn in GetPlayerPawns())
        {
            if (!playerPawn.IsAlive())
            {
                continue;
            }

            TacticsTile? pt = playerPawn.GetTile();
            if (pt is not null)
            {
                livingPlayers.Add((playerPawn, pt));
            }
        }

        if (livingPlayers.Count == 0)
        {
            return false;
        }

        var viableSpells = new List<(SpellDefinition Spell, TacticsPawn Target, int Score)>();
        foreach (SpellDefinition spell in SpellBook.GetForExpertise(currPawn.ExpertiseName))
        {
            if (spell.IsBeneficial
                || currPawn.Stats.CurrMp < spell.MpCost
                || spell.EffectType is not (SpellEffectType.Damage or SpellEffectType.Drain or SpellEffectType.Debuff))
            {
                continue;
            }

            TacticsPawn? bestTarget = null;
            int bestHitCount = -1;

            foreach ((TacticsPawn playerPawn, TacticsTile pt) in livingPlayers)
            {
                bool inRange = spell.AreaShape == SpellAreaShape.AllEnemies
                    || pt == currentTile
                    || (pt.PathfindingDistance > 0.0f && pt.PathfindingDistance <= spell.Range);

                if (!inRange)
                {
                    continue;
                }

                int hitCount = spell.AreaShape switch
                {
                    SpellAreaShape.AllEnemies => livingPlayers.Count,
                    SpellAreaShape.Single => 1,
                    _ => CountTargetsInArea(pt, spell, currentTile, livingPlayers)
                };

                if (hitCount > bestHitCount
                    || (hitCount == bestHitCount
                        && bestTarget is not null
                        && playerPawn.Stats.CurrHealth < bestTarget.Stats.CurrHealth))
                {
                    bestHitCount = hitCount;
                    bestTarget = playerPawn;
                }
            }

            if (bestTarget is not null)
            {
                int score = spell.Power + (spell.AoeRadius * 4) + (spell.StatusApplied != StatusEffectType.None ? 4 : 0);
                viableSpells.Add((spell, bestTarget, score));
            }
        }

        if (viableSpells.Count == 0)
        {
            return false;
        }

        viableSpells.Sort((a, b) => b.Score.CompareTo(a.Score));
        int poolCount = Mathf.Min(4, viableSpells.Count);
        (SpellDefinition chosenSpell, TacticsPawn chosenTarget, _) = viableSpells[_spellCastCounter % poolCount];
        _spellCastCounter++;

        Session.SelectedSpell = chosenSpell;
        Session.SpellTargetTile = chosenTarget.GetTile();
        Session.CameraTarget = chosenTarget;
        Session.OpponentStage = OpponentTurnStage.CastSpell;
        return true;
    }

    private int CountTargetsInArea(
        TacticsTile center,
        SpellDefinition spell,
        TacticsTile casterTile,
        List<(TacticsPawn Pawn, TacticsTile Tile)> targets)
    {
        if (Arena is null)
        {
            return 1;
        }

        List<TacticsTile> areaTiles = Arena.GetTilesInArea(center, spell.AoeRadius, spell.AreaShape, casterTile);
        int count = 0;
        foreach ((_, TacticsTile tile) in targets)
        {
            if (areaTiles.Contains(tile))
            {
                count++;
            }
        }

        return Mathf.Max(1, count);
    }

    private IReadOnlyCollection<TacticsPawn> GetPawns()
    {
        List<TacticsPawn> pawns = new();
        foreach (Node child in GetChildren())
        {
            if (child is TacticsPawn pawn)
            {
                pawns.Add(pawn);
            }
        }

        return pawns;
    }

    private IEnumerable<TacticsPawn> GetPlayerPawns()
    {
        Node? playerNode = Session?.TargetsNode
            ?? GetNodeOrNull<Node>("%TacticsPlayer")
            ?? GetNodeOrNull<Node>("../TacticsPlayer");

        List<TacticsPawn> pawns = new();
        if (playerNode is null)
        {
            return pawns;
        }

        foreach (Node child in playerNode.GetChildren())
        {
            if (child is TacticsPawn pawn)
            {
                pawns.Add(pawn);
            }
        }

        return pawns;
    }
}

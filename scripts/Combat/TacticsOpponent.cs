using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Arena;
using GodotTacticalRpg.Core;

namespace GodotTacticalRpg.Combat;

/// <summary>
/// Opponent AI faction controller managing unit selection, nearest-enemy pathfinding,
/// movement completion checks, and weakest-target attack selection.
/// </summary>
[GlobalClass]
public partial class TacticsOpponent : TacticsParticipant
{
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

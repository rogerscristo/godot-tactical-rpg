using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Arena;
using GodotTacticalRpg.Core;
using GodotTacticalRpg.Spells;

namespace GodotTacticalRpg.Combat;

/// <summary>
/// Player faction controller managing player pawn setup, tile reachability overlays,
/// attack target previews, and reactive enemy HUD visibility.
/// </summary>
[GlobalClass]
public partial class TacticsPlayer : TacticsParticipant
{
    private TacticsSession? _subscribedSession;

    public override void _ExitTree()
    {
        if (_subscribedSession is not null)
        {
            _subscribedSession.DisplayOpponentStatsChanged -= OnDisplayOpponentStatsChanged;
            _subscribedSession = null;
        }
    }

    protected override void BindSideSession(TacticsSession session)
    {
        if (_subscribedSession is not null)
        {
            _subscribedSession.DisplayOpponentStatsChanged -= OnDisplayOpponentStatsChanged;
        }

        _subscribedSession = session;
        _subscribedSession.DisplayOpponentStatsChanged += OnDisplayOpponentStatsChanged;
    }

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

    public IReadOnlyCollection<TacticsPawn> GetPawns()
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

    public void ShowAvailablePawnActions()
    {
        if (Session is null || Arena is null || Session.CurrPawn is null)
        {
            return;
        }

        Session.Controls?.SetActionsMenuVisibility(true, Session.CurrPawn);
        Arena.ResetAllTileMarkers();
        Arena.MarkHoverTile(Session.CurrPawn.GetTile());
    }

    public void ShowAvailableMovements()
    {
        if (Session is null || Arena is null)
        {
            return;
        }

        Arena.ResetAllTileMarkers();
        TacticsPawn? p = Session.CurrPawn;
        if (p is null)
        {
            return;
        }

        Session.CameraTarget = p;
        TacticsTile? rootTile = p.GetTile();
        Arena.ProcessSurroundingTiles(rootTile, p.Stats.Jump, GetPawns());
        Arena.MarkReachableTiles(rootTile, p.Stats.Movement);
        Session.PlayerStage = PlayerTurnStage.SelectLocation;
    }

    public void DisplayAttackableTargets()
    {
        if (Session is null || Arena is null)
        {
            return;
        }

        Arena.ResetAllTileMarkers();
        TacticsPawn? p = Session.CurrPawn;
        if (p is null)
        {
            return;
        }

        Session.DisplayOpponentStats = true;
        Session.CameraTarget = p;

        TacticsTile? rootTile = p.GetTile();
        float maxHeight = Mathf.Min(Mathf.Max(p.Stats.Jump, 2.0f), 2.5f);
        Arena.ProcessSurroundingTiles(rootTile, maxHeight);
        Arena.MarkAttackableTiles(rootTile, p.Stats.AttackRange);
        Session.PlayerStage = PlayerTurnStage.SelectAttackTarget;
    }

    public void DisplaySpellTargets()
    {
        if (Session is null || Arena is null)
        {
            return;
        }

        Arena.ResetAllTileMarkers();
        TacticsPawn? p = Session.CurrPawn;
        SpellDefinition? spell = Session.SelectedSpell;
        if (p is null || spell is null)
        {
            Session.PlayerStage = PlayerTurnStage.SelectSpell;
            return;
        }

        Session.DisplayOpponentStats = !spell.IsBeneficial;
        Session.CameraTarget = p;

        TacticsTile? rootTile = p.GetTile();
        Arena.ProcessSurroundingTiles(rootTile, 3.0f);
        float range = spell.AreaShape is SpellAreaShape.AllEnemies or SpellAreaShape.AllAllies
            ? Mathf.Max(spell.Range, 99)
            : spell.Range;
        Arena.MarkSpellRangeTiles(rootTile, range, spell.IsBeneficial);
        Session.PlayerStage = PlayerTurnStage.SelectSpellTarget;
    }

    public void MovePawn()
    {
        if (Session is null)
        {
            return;
        }

        TacticsPawn? p = Session.CurrPawn;
        if (p is null)
        {
            Session.PlayerStage = PlayerTurnStage.SelectPawn;
            return;
        }

        Session.Controls?.SetActionsMenuVisibility(false, p);
        if (!p.HasPendingPath)
        {
            Session.PlayerStage = p.CanAct()
                ? PlayerTurnStage.ShowActions
                : PlayerTurnStage.SelectPawn;
        }
    }

    private void OnDisplayOpponentStatsChanged(bool displayOpponentStats)
    {
        Node? opponentNode = GetNodeOrNull<Node>("%TacticsOpponent") ?? GetNodeOrNull<Node>("../TacticsOpponent");
        if (opponentNode is null)
        {
            return;
        }

        foreach (Node child in opponentNode.GetChildren())
        {
            if (child is not TacticsPawn pawn)
            {
                continue;
            }

            if (displayOpponentStats)
            {
                if (pawn.IsAlive())
                {
                    pawn.PawnHudEnabled = true;
                    pawn.ShowPawnStats(true);
                }
            }
            else if (pawn.PawnHudEnabled)
            {
                pawn.ShowPawnStats(false);
                pawn.PawnHudEnabled = false;
            }
        }
    }
}

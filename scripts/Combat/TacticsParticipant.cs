using Godot;
using GodotTacticalRpg.Arena;
using GodotTacticalRpg.Core;

namespace GodotTacticalRpg.Combat;

/// <summary>
/// Coordinates turn stages and combat execution across the player and opponent factions.
/// Also serves as the base class for <see cref="TacticsPlayer"/> and <see cref="TacticsOpponent"/>.
/// </summary>
[GlobalClass]
public partial class TacticsParticipant : Node3D
{
    public TacticsSession? Session { get; private set; }
    public TacticsArena? Arena { get; private set; }
    public TacticsPlayer Player { get; private set; } = null!;
    public TacticsOpponent Opponent { get; private set; } = null!;

    public override void _Ready()
    {
        Arena = GetNodeOrNull<TacticsArena>("%TacticsArena");

        if (GetType() == typeof(TacticsParticipant))
        {
            Player = GetNode<TacticsPlayer>("%TacticsPlayer");
            Opponent = GetNode<TacticsOpponent>("%TacticsOpponent");
        }
    }

    public void BindSession(TacticsSession session)
    {
        Session = session;
        Arena ??= session.Arena ?? GetNodeOrNull<TacticsArena>("%TacticsArena");

        if (GetType() == typeof(TacticsParticipant))
        {
            session.Participant = this;
            Player ??= GetNode<TacticsPlayer>("%TacticsPlayer");
            Opponent ??= GetNode<TacticsOpponent>("%TacticsOpponent");
            Player.BindSession(session);
            Opponent.BindSession(session);
        }

        BindSideSession(session);
    }

    protected virtual void BindSideSession(TacticsSession session)
    {
    }

    public virtual bool IsPawnConfigured() => true;

    public void Act(float delta, bool isPlayer)
    {
        if (Session is null)
        {
            return;
        }

        DebugLog.LogNoSpam("participant_turn", isPlayer);

        if (isPlayer)
        {
            HandlePlayerTurn(delta);
        }
        else
        {
            HandleOpponentTurn(delta);
        }
    }

    public void AttackPawn(float delta, bool isPlayer)
    {
        if (Session is null || Session.CurrPawn is null || !GodotObject.IsInstanceValid(Session.CurrPawn))
        {
            return;
        }

        TacticsPawn? target = Session.AttackablePawn;
        bool targetInvalid = target is null
            || !GodotObject.IsInstanceValid(target)
            || target == Session.CurrPawn
            || target.GetParent() == Session.CurrPawn.GetParent()
            || (!target.IsAlive() && !Session.CurrPawn.IsAttacking);

        if (targetInvalid)
        {
            Session.AttackablePawn = null;
            if (isPlayer)
            {
                Session.PlayerStage = PlayerTurnStage.SelectAttackTarget;
                return;
            }

            Session.CurrPawn.CanAttack = false;
            Session.CurrPawn.EndPawnTurn();
            if (Session.DisplayOpponentStats)
            {
                Session.DisplayOpponentStats = false;
            }

            Session.OpponentStage = OpponentTurnStage.ChoosePawn;
            return;
        }

        if (!Session.CurrPawn.AttackTargetPawn(target!, delta))
        {
            return;
        }

        Session.Controls?.SetActionsMenuVisibility(false, target);
        target!.ShowPawnStats(false);
        Session.CameraTarget = Session.CurrPawn;

        Session.AttackablePawn = null;
        if (Session.DisplayOpponentStats)
        {
            Session.DisplayOpponentStats = false;
        }

        if (!isPlayer)
        {
            Session.CurrPawn.EndPawnTurn();
            Session.OpponentStage = OpponentTurnStage.ChoosePawn;
            return;
        }

        Session.PlayerStage = Session.CurrPawn.CanAct()
            ? PlayerTurnStage.ShowActions
            : PlayerTurnStage.SelectPawn;
    }

    public bool CanSideAct(Node3D sideNode)
    {
        foreach (Node child in sideNode.GetChildren())
        {
            if (child is TacticsPawn pawn && pawn.CanAct())
            {
                return true;
            }
        }

        return false;
    }

    public bool HasLivingPawns(Node3D sideNode)
    {
        foreach (Node child in sideNode.GetChildren())
        {
            if (child is TacticsPawn pawn && pawn.IsAlive())
            {
                return true;
            }
        }

        return false;
    }

    public void ResetTurnForSide(Node3D sideNode)
    {
        if (Session is not null)
        {
            if (Session.CurrPawn is not null && GodotObject.IsInstanceValid(Session.CurrPawn))
            {
                Session.CurrPawn.ShowPawnStats(false);
            }

            Session.TurnJustStarted = true;
            Session.PlayerStage = PlayerTurnStage.SelectPawn;
            Session.OpponentStage = OpponentTurnStage.ChoosePawn;
            Session.CurrPawn = null;
            Session.AttackablePawn = null;
            Session.DisplayOpponentStats = false;
            Session.Controls?.ClearSelection();
        }

        Arena?.ClearAllHighlights();

        foreach (Node child in sideNode.GetChildren())
        {
            if (child is TacticsPawn pawn)
            {
                pawn.ResetTurn();
            }
        }
    }

    public void SkipTurn()
    {
        if (Player is not null)
        {
            foreach (Node child in Player.GetChildren())
            {
                if (child is TacticsPawn pawn)
                {
                    pawn.EndPawnTurn();
                }
            }
        }

        if (Session is not null)
        {
            if (Session.CurrPawn is not null && GodotObject.IsInstanceValid(Session.CurrPawn))
            {
                Session.CurrPawn.ShowPawnStats(false);
            }

            Session.CurrPawn = null;
            Session.AttackablePawn = null;
            Session.DisplayOpponentStats = false;
            Session.Controls?.ClearSelection();
            Session.Controls?.SetActionsMenuVisibility(false, null);
            Session.PlayerStage = PlayerTurnStage.SelectPawn;
        }

        Arena?.ClearAllHighlights();
    }

    private void HandlePlayerTurn(float delta)
    {
        if (Session is null)
        {
            return;
        }

        DebugLog.LogNoSpam("turn_stage", Session.PlayerStage);

        if (Session.TurnJustStarted)
        {
            Session.CameraTarget = GetFirstLivingPawn(Player);
            Session.TurnJustStarted = false;
        }

        bool showActionsMenu = Session.PlayerStage is PlayerTurnStage.ShowActions
            or PlayerTurnStage.ShowMovements
            or PlayerTurnStage.SelectLocation
            or PlayerTurnStage.DisplayTargets
            or PlayerTurnStage.SelectAttackTarget;
        Session.Controls?.SetActionsMenuVisibility(showActionsMenu, Session.CurrPawn);

        switch (Session.PlayerStage)
        {
            case PlayerTurnStage.SelectPawn:
                Session.Controls?.SelectPawn(Player);
                break;
            case PlayerTurnStage.ShowActions:
                Player.ShowAvailablePawnActions();
                break;
            case PlayerTurnStage.ShowMovements:
                Player.ShowAvailableMovements();
                break;
            case PlayerTurnStage.SelectLocation:
                Session.Controls?.SelectNewLocation();
                break;
            case PlayerTurnStage.MovePawn:
                Player.MovePawn();
                break;
            case PlayerTurnStage.DisplayTargets:
                Player.DisplayAttackableTargets();
                break;
            case PlayerTurnStage.SelectAttackTarget:
                Session.Controls?.SelectPawnToAttack();
                break;
            case PlayerTurnStage.Attack:
                AttackPawn(delta, true);
                break;
        }
    }

    private void HandleOpponentTurn(float delta)
    {
        if (Session is null)
        {
            return;
        }

        DebugLog.LogNoSpam("turn_stage", Session.OpponentStage);
        Session.TargetsNode = Player;
        Session.Controls?.SetActionsMenuVisibility(false, null);

        switch (Session.OpponentStage)
        {
            case OpponentTurnStage.ChoosePawn:
                Opponent.ChoosePawn();
                break;
            case OpponentTurnStage.ChaseNearestEnemy:
                Opponent.ChaseNearestEnemy();
                break;
            case OpponentTurnStage.WaitForMovement:
                Opponent.IsPawnDoneMoving();
                break;
            case OpponentTurnStage.ChooseTarget:
                Opponent.ChoosePawnToAttack();
                break;
            case OpponentTurnStage.Attack:
                AttackPawn(delta, false);
                break;
        }
    }

    private static TacticsPawn? GetFirstLivingPawn(Node3D sideNode)
    {
        foreach (Node child in sideNode.GetChildren())
        {
            if (child is TacticsPawn pawn && pawn.IsAlive())
            {
                return pawn;
            }
        }

        return null;
    }
}

using Godot;
using GodotTacticalRpg.Arena;
using GodotTacticalRpg.Core;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Combat;

/// <summary>
/// Top-level tactical level controller managing arena setup, pawn alignment,
/// turn progression between player and opponent, and battle-end detection.
/// </summary>
[GlobalClass]
public partial class TacticsLevel : Node3D
{
    private enum LevelTurnStage
    {
        Init = 0,
        Handle = 1,
        BattleOver = 2
    }

    private TacticsSession? _session;
    private TacticsParticipant _participant = null!;
    private TacticsPlayer _player = null!;
    private TacticsOpponent _opponent = null!;
    private TacticsArena _arena = null!;
    private VfxManager? _vfxManager;
    private LevelTurnStage _turnStage = LevelTurnStage.Init;
    private bool? _lastTurnWasPlayer;

    [Export]
    public float CameraBoundaryRadius { get; set; } = 10.0f;

    public void BindSession(TacticsSession session)
    {
        _session = session;
    }

    public override void _Ready()
    {
        _session ??= new TacticsSession();

        _participant = GetNode<TacticsParticipant>("TacticsParticipant");
        _player = GetNode<TacticsPlayer>("TacticsParticipant/TacticsPlayer");
        _opponent = GetNode<TacticsOpponent>("TacticsParticipant/TacticsOpponent");
        _arena = GetNode<TacticsArena>("TacticsArena");

        _arena.ConfigureTiles();
        _arena.BindSession(_session);

        _vfxManager = GetNodeOrNull<VfxManager>("VfxManager");
        if (_vfxManager is null)
        {
            _vfxManager = new VfxManager { Name = "VfxManager" };
            AddChild(_vfxManager);
        }

        _vfxManager.BindSession(_session);
        _participant.BindSession(_session);
        PropagateSessionToPawns(_player, _session);
        PropagateSessionToPawns(_opponent, _session);
        _session.BoundaryRadius = CameraBoundaryRadius;
    }

    private static void PropagateSessionToPawns(Node sideNode, TacticsSession session)
    {
        foreach (Node child in sideNode.GetChildren())
        {
            if (child is TacticsPawn pawn)
            {
                pawn.Session = session;
            }
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        switch (_turnStage)
        {
            case LevelTurnStage.Init:
                InitTurn();
                break;
            case LevelTurnStage.Handle:
                HandleTurn((float)delta);
                break;
            case LevelTurnStage.BattleOver:
                break;
        }
    }

    private void InitTurn()
    {
        if (_player.IsPawnConfigured() && _opponent.IsPawnConfigured())
        {
            _turnStage = LevelTurnStage.Handle;
        }
    }

    private void HandleTurn(float delta)
    {
        bool playerAlive = _participant.HasLivingPawns(_player);
        bool opponentAlive = _participant.HasLivingPawns(_opponent);

        if (!playerAlive || !opponentAlive)
        {
            _turnStage = LevelTurnStage.BattleOver;
            _arena.ClearAllHighlights();
            _session?.Controls?.ClearSelection();
            _session?.Controls?.SetActionsMenuVisibility(false, null);

            string resultMessage = opponentAlive
                ? "[color=red][ Battle Over ] Defeat: all player pawns have fallen.[/color]"
                : "[color=green][ Battle Over ] Victory: all opponent pawns have fallen.[/color]";
            GD.PrintRich(resultMessage);
            return;
        }

        bool playerCanAct = _participant.CanSideAct(_player);
        DebugLog.LogNoSpam("player_can_act", playerCanAct);

        if (playerCanAct)
        {
            if (_lastTurnWasPlayer == false)
            {
                _arena.ClearAllHighlights();
            }

            _lastTurnWasPlayer = true;
            _participant.Act(delta, true);
        }
        else if (_participant.CanSideAct(_opponent))
        {
            if (_lastTurnWasPlayer != false)
            {
                _arena.ClearAllHighlights();
                _session?.Controls?.ClearSelection();
            }

            _lastTurnWasPlayer = false;
            _participant.Act(delta, false);
        }
        else
        {
            if (DebugLog.DebugEnabled)
            {
                GD.PrintRich("[color=green]0Oo◦° O-----------------------------------O °◦oO0[/color]");
                GD.PrintRich("[color=green]0Oo◦°[/color][color=red] >}=----->> [/color][color=yellow][ Turn reset! ][/color][color=red] <<-----={< [/color][color=green]°◦oO0[/color]");
                GD.PrintRich("[color=green]0Oo◦° O-----------------------------------O °◦oO0[/color]");
            }

            _lastTurnWasPlayer = null;
            _participant.ResetTurnForSide(_player);
            _participant.ResetTurnForSide(_opponent);
        }
    }
}

using System;
using Godot;
using GodotTacticalRpg.Arena;
using GodotTacticalRpg.Camera;
using GodotTacticalRpg.Combat;
using GodotTacticalRpg.Controls;
using GodotTacticalRpg.Spells;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Core;

/// <summary>
/// Scene-owned runtime mediator coordinating Camera, Controls, Arena, and Combat
/// without static globals or event subscriptions on shared Resource assets.
/// </summary>
public sealed class TacticsSession
{
    private Node3D? _cameraTarget;
    private bool _isCameraRotating;
    private bool _isCameraFreeLook;
    private bool _isSnappingToQuad;
    private TacticsPawn? _currPawn;
    private PlayerTurnStage _playerStage = PlayerTurnStage.SelectPawn;
    private OpponentTurnStage _opponentStage = OpponentTurnStage.ChoosePawn;
    private bool _displayOpponentStats;

    // Scene controller bindings
    public TacticsCamera? Camera { get; set; }
    public TacticsControls? Controls { get; set; }
    public TacticsArena? Arena { get; set; }
    public TacticsParticipant? Participant { get; set; }
    public VfxManager? Vfx { get; set; }

    // Pure data configs (assigned by bound controllers)
    public InputCaptureResource? InputConfig { get; set; }

    // Camera runtime state
    public Node3D? CameraTarget
    {
        get => _cameraTarget;
        set
        {
            _cameraTarget = value;
            DebugLog.LogNoSpam("cam", value);
        }
    }

    public Vector3 BoundaryCenter { get; set; } = Vector3.Zero;
    public float BoundaryRadius { get; set; } = 15.0f;

    public bool IsCameraRotating
    {
        get => _isCameraRotating;
        set
        {
            _isCameraRotating = value;
            DebugLog.LogNoSpam("cam_rotating", value);
        }
    }

    public bool IsCameraFreeLook
    {
        get => _isCameraFreeLook;
        set
        {
            _isCameraFreeLook = value;
            DebugLog.LogNoSpam("in_free_look", value);
        }
    }

    public bool IsSnappingToQuad
    {
        get => _isSnappingToQuad;
        set
        {
            _isSnappingToQuad = value;
            DebugLog.LogNoSpam("quad_snap", value);
        }
    }

    public float VerticalRotDeg { get; set; } = -30.0f;
    public float HorizontalRotDeg { get; set; } = -45.0f;
    public float ZRotDeg { get; set; } = 0.0f;
    public float RotationSpeed { get; set; } = 1.0f;
    public float ZoomSpeed { get; set; } = 10.0f;
    public float TwistInput { get; set; }
    public float PitchInput { get; set; }

    // Input runtime state
    public bool IsJoystick { get; set; }
    public bool InputHintsFolded { get; set; } = true;
    public Vector2 CamDirection { get; set; } = Vector2.Zero;
    public Vector2 RightStick { get; set; } = Vector2.Zero;
    public bool FreeLookPressed { get; set; }
    public bool HasPointerMoved { get; set; }

    // Turn & combat runtime state
    public PlayerTurnStage PlayerStage
    {
        get => _playerStage;
        set
        {
            _playerStage = value;
            DebugLog.LogNoSpam("turn_stage", value);
        }
    }

    public OpponentTurnStage OpponentStage
    {
        get => _opponentStage;
        set
        {
            _opponentStage = value;
            DebugLog.LogNoSpam("turn_stage", value);
        }
    }

    public TacticsPawn? CurrPawn
    {
        get => _currPawn;
        set
        {
            _currPawn = value;
            DebugLog.LogNoSpam("pawn", value);
        }
    }

    public TacticsPawn? AttackablePawn { get; set; }
    public SpellDefinition? SelectedSpell { get; set; }
    public TacticsTile? SpellTargetTile { get; set; }
    public bool GrimoireMode { get; set; }
    public Node? TargetsNode { get; set; }
    public bool TurnJustStarted { get; set; } = true;

    public event Action<bool>? DisplayOpponentStatsChanged;

    public bool DisplayOpponentStats
    {
        get => _displayOpponentStats;
        set
        {
            if (_displayOpponentStats == value)
            {
                return;
            }

            _displayOpponentStats = value;
            DisplayOpponentStatsChanged?.Invoke(value);
        }
    }

    public void AddHorizontalRotation(float deltaDeg)
    {
        if (Mathf.IsZeroApprox(deltaDeg))
        {
            return;
        }

        HorizontalRotDeg = Mathf.PosMod(HorizontalRotDeg + deltaDeg, 360.0f);
    }

    public void UnbindLevel()
    {
        Arena = null;
        Participant = null;
        Vfx = null;
        CurrPawn = null;
        AttackablePawn = null;
        SelectedSpell = null;
        SpellTargetTile = null;
        TargetsNode = null;
        CameraTarget = null;
        PlayerStage = PlayerTurnStage.SelectPawn;
        OpponentStage = OpponentTurnStage.ChoosePawn;
        DisplayOpponentStats = false;
        TurnJustStarted = true;
        Controls?.ClearSelection();
    }
}

using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Arena;
using GodotTacticalRpg.Combat;
using GodotTacticalRpg.Core;

namespace GodotTacticalRpg.Controls;

/// <summary>
/// Coordinates tactical UI menus, input device switching, 3D cursor raycasting, and player turn selections.
/// </summary>
[GlobalClass]
public partial class TacticsControls : Control
{
    private const string DefaultConfigPath = "res://data/models/view/control/tactics/control.tres";
    private const string XboxLayoutTexturePath = "res://assets/textures/ui/labels/controls-ui-xbox.png";
    private const string PcLayoutTexturePath = "res://assets/textures/ui/labels/controls-ui.png";

    private const uint TileCollisionMask = 1;
    private const uint PawnCollisionMask = 2;

    [Export]
    public TacticsControlsResource? Config { get; set; }

    public TacticsPawn? CurrPawn { get; set; }

    private TacticsSession? _session;
    private VBoxContainer? _actionsContainer;
    private Button? _moveButton;
    private Button? _attackButton;
    private Button? _waitButton;
    private Button? _skipTurnButton;
    private Button? _cancelButton;
    private Button[] _actionButtons = [];
    private InputHints? _hints;
    private TextureRect? _controllerHintsRect;
    private InputCapture? _inputCapture;
    private Texture2D? _layoutXbox;
    private Texture2D? _layoutPc;
    private bool? _lastAppliedIsJoystick;
    private TacticsPawn? _hoveredAttackPawn;
    private PlayerTurnStage? _lastMenuStage;
    private bool _tileMarkersDirty = true;

    public override void _Ready()
    {
        if (Config is null && ResourceLoader.Exists(DefaultConfigPath))
        {
            Config = ResourceLoader.Load<Resource>(DefaultConfigPath) as TacticsControlsResource;
        }

        Config ??= new TacticsControlsResource();

        _actionsContainer = GetNodeOrNull<VBoxContainer>("%Actions");
        _moveButton = _actionsContainer?.GetNodeOrNull<Button>("Move");
        _attackButton = _actionsContainer?.GetNodeOrNull<Button>("Attack");
        _waitButton = _actionsContainer?.GetNodeOrNull<Button>("Wait");
        _skipTurnButton = _actionsContainer?.GetNodeOrNull<Button>("Debug_next_turn");
        _cancelButton = _actionsContainer?.GetNodeOrNull<Button>("Cancel");
        _actionButtons = CollectActionButtons();

        _hints = GetNodeOrNull<InputHints>("%Hints");
        _controllerHintsRect = GetNodeOrNull<TextureRect>("%ControllerHints");
        _inputCapture = GetNodeOrNull<InputCapture>("InputCapture");

        _layoutXbox = GD.Load<Texture2D>(XboxLayoutTexturePath);
        _layoutPc = GD.Load<Texture2D>(PcLayoutTexturePath);

        ConnectActionButtons();

        if (_session is not null)
        {
            _inputCapture?.BindSession(_session);
            _hints?.BindSession(_session);
        }

        UpdateInputModeAndHints(forceUpdate: true);
    }

    public void BindSession(TacticsSession session)
    {
        _session = session;
        session.Controls = this;

        if (Config is not null)
        {
            session.IsJoystick = Config.IsJoystick;
            session.InputHintsFolded = Config.InputHintsFolded;
        }

        _inputCapture?.BindSession(session);
        _hints?.BindSession(session);
        UpdateInputModeAndHints(forceUpdate: true);
    }

    public override void _ExitTree()
    {
        DisconnectActionButtons();

        if (_session is not null)
        {
            if (ReferenceEquals(_session.Controls, this))
            {
                _session.Controls = null;
            }

            _session = null;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        UpdateInputModeAndHints();
    }

    public override void _Input(InputEvent @event)
    {
        if (_session is null)
        {
            return;
        }

        bool isJoystick = _session.IsJoystick;
        if (@event is InputEventJoypadButton)
        {
            isJoystick = true;
        }
        else if (@event is InputEventJoypadMotion joyMotion)
        {
            float deadzone = _session.InputConfig?.ControllerDeadzone ?? 0.05f;
            if (Mathf.Abs(joyMotion.AxisValue) > deadzone)
            {
                isJoystick = true;
            }
        }
        else if (@event is InputEventMouseButton or InputEventMouseMotion or InputEventKey)
        {
            isJoystick = false;
        }

        if (_session.IsJoystick != isJoystick)
        {
            _session.IsJoystick = isJoystick;
            UpdateInputModeAndHints();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_session is null || !@event.IsActionPressed("ui_cancel"))
        {
            return;
        }

        if (_session.PlayerStage is PlayerTurnStage.ShowActions
            or PlayerTurnStage.ShowMovements
            or PlayerTurnStage.SelectLocation
            or PlayerTurnStage.DisplayTargets
            or PlayerTurnStage.SelectAttackTarget)
        {
            OnCancelPressed();
            GetViewport()?.SetInputAsHandled();
        }
    }

    public void ClearSelection()
    {
        if (CurrPawn is not null && GodotObject.IsInstanceValid(CurrPawn))
        {
            CurrPawn.ShowPawnStats(false);
        }

        if (_session?.CurrPawn is not null && GodotObject.IsInstanceValid(_session.CurrPawn))
        {
            _session.CurrPawn.ShowPawnStats(false);
        }

        if (_session?.AttackablePawn is not null && GodotObject.IsInstanceValid(_session.AttackablePawn))
        {
            _session.AttackablePawn.ShowPawnStats(false);
        }

        if (_hoveredAttackPawn is not null && GodotObject.IsInstanceValid(_hoveredAttackPawn))
        {
            _hoveredAttackPawn.ShowPawnStats(false);
        }

        CurrPawn = null;
        _hoveredAttackPawn = null;
        if (_session is not null)
        {
            _session.CurrPawn = null;
            _session.AttackablePawn = null;
        }

        _tileMarkersDirty = true;
        SetActionsMenuVisibility(false, null);
    }

    public void SetCursorShapeToMove()
    {
        CursorHelper.SetMoveCursor();
    }

    public void SetCursorShapeToArrow()
    {
        CursorHelper.SetArrowCursor();
    }

    public bool IsMouseHoveringUiElem()
    {
        Viewport? viewport = GetViewport();
        if (viewport is null)
        {
            return false;
        }

        Vector2 mousePos = viewport.GetMousePosition();

        if (_actionsContainer is { Visible: true })
        {
            foreach (Button button in _actionButtons)
            {
                if (button.Visible && button.GetGlobalRect().HasPoint(mousePos))
                {
                    return true;
                }
            }
        }

        if (_hints is { Visible: true }
            && _controllerHintsRect is { Visible: true }
            && _controllerHintsRect.GetGlobalRect().HasPoint(mousePos))
        {
            return true;
        }

        return false;
    }

    public void SetActionsMenuVisibility(bool visible, TacticsPawn? pawn)
    {
        if (_actionsContainer is null)
        {
            return;
        }

        if (_session is not null
            && (_session.PlayerStage != PlayerTurnStage.SelectPawn || _session.OpponentStage != OpponentTurnStage.ChoosePawn))
        {
            _tileMarkersDirty = true;
        }

        PlayerTurnStage? stage = _session?.PlayerStage;

        if (pawn is null || !GodotObject.IsInstanceValid(pawn))
        {
            _actionsContainer.Visible = false;
            _lastMenuStage = stage;
            ReleaseActionFocus();
            return;
        }

        if (_moveButton is not null)
        {
            _moveButton.Disabled = !pawn.CanMove;
        }

        if (_attackButton is not null)
        {
            _attackButton.Disabled = !pawn.CanAttack;
        }

        bool shouldShow = visible && pawn.CanAct();
        bool wasVisible = _actionsContainer.Visible;
        _actionsContainer.Visible = shouldShow;

        if (shouldShow && stage == PlayerTurnStage.ShowActions)
        {
            if (!wasVisible || _lastMenuStage != PlayerTurnStage.ShowActions)
            {
                GrabFirstEnabledActionFocus();
            }
        }
        else if (!shouldShow || stage is PlayerTurnStage.SelectLocation or PlayerTurnStage.SelectAttackTarget)
        {
            ReleaseActionFocus();
        }

        _lastMenuStage = stage;
    }

    public CollisionObject3D? Get3DCanvasMousePosition(uint collisionMask)
    {
        bool isJoystick = _session?.IsJoystick ?? false;
        if (!isJoystick && IsMouseHoveringUiElem())
        {
            return null;
        }

        if (_inputCapture is null)
        {
            GD.PushError("InputCapture node not found.");
            return null;
        }

        return _inputCapture.ProjectMousePosition(collisionMask, isJoystick);
    }

    public void SelectPawn(TacticsPlayer player)
    {
        if (_session is null || !GodotObject.IsInstanceValid(player))
        {
            return;
        }

        if (_tileMarkersDirty)
        {
            _session.Arena?.ResetAllTileMarkers();
            _tileMarkersDirty = false;
        }

        SetActionsMenuVisibility(false, _session.CurrPawn);

        TacticsPawn? previousHovered = CurrPawn;

        (TacticsPawn? hoveredPawn, TacticsTile? hoveredTile) = GetHoveredPawnAndTile();
        TacticsPawn? candidate = hoveredPawn is not null && GodotObject.IsInstanceValid(hoveredPawn) && hoveredPawn.IsAlive()
            ? hoveredPawn
            : null;

        if (candidate is null && hoveredTile is not null && GodotObject.IsInstanceValid(hoveredTile))
        {
            TacticsPawn? occupier = hoveredTile.GetTileOccupier();
            if (occupier is not null && GodotObject.IsInstanceValid(occupier) && occupier.IsAlive())
            {
                candidate = occupier;
            }
        }

        if (previousHovered is not null
            && GodotObject.IsInstanceValid(previousHovered)
            && previousHovered != candidate)
        {
            previousHovered.ShowPawnStats(false);
        }

        CurrPawn = candidate;

        if (CurrPawn is null)
        {
            return;
        }

        CurrPawn.ShowPawnStats(true);

        if (Input.IsActionJustPressed("ui_accept") && CurrPawn.CanAct() && IsPlayerPawn(player, CurrPawn))
        {
            _session.CameraTarget = CurrPawn;
            _session.CurrPawn = CurrPawn;
            _tileMarkersDirty = true;
            _session.PlayerStage = PlayerTurnStage.ShowActions;
            SetActionsMenuVisibility(true, _session.CurrPawn);
        }
    }

    public void SelectNewLocation()
    {
        if (_session is null)
        {
            return;
        }

        _tileMarkersDirty = true;
        TacticsTile? tile = Get3DCanvasMousePosition(TileCollisionMask) as TacticsTile;
        _session.Arena?.MarkHoverTile(tile);

        TacticsPawn? activePawn = CurrPawn is not null && GodotObject.IsInstanceValid(CurrPawn)
            ? CurrPawn
            : _session.CurrPawn;

        if (Input.IsActionJustPressed("ui_accept")
            && tile is not null
            && GodotObject.IsInstanceValid(tile)
            && tile.Reachable
            && activePawn is not null
            && GodotObject.IsInstanceValid(activePawn)
            && _session.Arena is not null)
        {
            Queue<Vector3> path = _session.Arena.GetPathfindingTileStack(tile);
            activePawn.SetPath(path);
            _session.CameraTarget = tile;
            _session.PlayerStage = PlayerTurnStage.MovePawn;
        }
    }

    public void SelectPawnToAttack()
    {
        if (_session is null)
        {
            return;
        }

        _tileMarkersDirty = true;
        SetActionsMenuVisibility(true, _session.CurrPawn);

        (_, TacticsTile? tile) = GetHoveredPawnAndTile();
        TacticsPawn? occupier = tile is not null && GodotObject.IsInstanceValid(tile)
            ? tile.GetTileOccupier()
            : null;
        bool hasLivingOccupier = occupier is not null
            && GodotObject.IsInstanceValid(occupier)
            && occupier.IsAlive();

        if (_hoveredAttackPawn is not null
            && GodotObject.IsInstanceValid(_hoveredAttackPawn)
            && _hoveredAttackPawn != occupier
            && _hoveredAttackPawn != _session.CurrPawn
            && _hoveredAttackPawn != CurrPawn
            && !_hoveredAttackPawn.PawnHudEnabled)
        {
            _hoveredAttackPawn.ShowPawnStats(false);
        }

        if (hasLivingOccupier && occupier != _session.CurrPawn && occupier != CurrPawn)
        {
            occupier!.ShowPawnStats(true);
            _hoveredAttackPawn = occupier;
        }
        else
        {
            _hoveredAttackPawn = null;
        }

        bool isValidEnemyTarget = hasLivingOccupier
            && tile is not null
            && GodotObject.IsInstanceValid(tile)
            && tile.Attackable
            && _session.CurrPawn is not null
            && GodotObject.IsInstanceValid(_session.CurrPawn)
            && occupier != _session.CurrPawn
            && occupier!.GetParent() != _session.CurrPawn.GetParent();

        _session.AttackablePawn = isValidEnemyTarget ? occupier : null;

        if (Input.IsActionJustPressed("ui_accept") && isValidEnemyTarget)
        {
            _session.CameraTarget = _session.AttackablePawn;
            _session.PlayerStage = PlayerTurnStage.Attack;
        }
    }

    private void OnMovePressed()
    {
        if (!CanTriggerActionButton() || !_session!.CurrPawn!.CanMove)
        {
            return;
        }

        ClearHoveredAttackTarget();
        if (CurrPawn is not null && GodotObject.IsInstanceValid(CurrPawn))
        {
            CurrPawn.ShowPawnStats(false);
        }

        CurrPawn = null;
        if (_session.DisplayOpponentStats)
        {
            _session.DisplayOpponentStats = false;
        }

        _tileMarkersDirty = true;
        GetViewport()?.GuiReleaseFocus();
        _session.PlayerStage = PlayerTurnStage.ShowMovements;
    }

    private void OnAttackPressed()
    {
        if (!CanTriggerActionButton() || !_session!.CurrPawn!.CanAttack)
        {
            return;
        }

        _tileMarkersDirty = true;
        GetViewport()?.GuiReleaseFocus();
        _session.PlayerStage = PlayerTurnStage.DisplayTargets;
    }

    private void OnWaitPressed()
    {
        if (!CanTriggerActionButton())
        {
            return;
        }

        ClearHoveredAttackTarget();
        if (_session!.DisplayOpponentStats)
        {
            _session.DisplayOpponentStats = false;
        }

        _tileMarkersDirty = true;
        GetViewport()?.GuiReleaseFocus();
        _session.CurrPawn!.EndPawnTurn();
        _session.PlayerStage = PlayerTurnStage.SelectPawn;
    }

    private void OnSkipTurnPressed()
    {
        if (_session is null)
        {
            return;
        }

        ClearHoveredAttackTarget();
        if (CurrPawn is not null && GodotObject.IsInstanceValid(CurrPawn))
        {
            CurrPawn.ShowPawnStats(false);
        }

        CurrPawn = null;
        if (_session.DisplayOpponentStats)
        {
            _session.DisplayOpponentStats = false;
        }

        _tileMarkersDirty = true;
        GetViewport()?.GuiReleaseFocus();
        _session.Participant?.SkipTurn();
    }

    private void OnCancelPressed()
    {
        if (_session is null)
        {
            return;
        }

        ClearHoveredAttackTarget();
        if (CurrPawn is not null && GodotObject.IsInstanceValid(CurrPawn))
        {
            CurrPawn.ShowPawnStats(false);
        }

        CurrPawn = null;
        if (_session.DisplayOpponentStats)
        {
            _session.DisplayOpponentStats = false;
        }

        _tileMarkersDirty = true;
        GetViewport()?.GuiReleaseFocus();
        _session.PlayerStage = _session.PlayerStage > PlayerTurnStage.ShowActions
            ? PlayerTurnStage.ShowActions
            : PlayerTurnStage.SelectPawn;
    }

    private bool CanTriggerActionButton()
    {
        return _session is not null
            && _session.CurrPawn is not null
            && GodotObject.IsInstanceValid(_session.CurrPawn)
            && _session.PlayerStage is PlayerTurnStage.ShowActions
                or PlayerTurnStage.ShowMovements
                or PlayerTurnStage.SelectLocation
                or PlayerTurnStage.DisplayTargets
                or PlayerTurnStage.SelectAttackTarget;
    }

    private void GrabFirstEnabledActionFocus()
    {
        foreach (Button button in _actionButtons)
        {
            if (button.Visible && !button.Disabled)
            {
                button.GrabFocus();
                return;
            }
        }
    }

    private void ReleaseActionFocus()
    {
        Viewport? viewport = GetViewport();
        if (viewport?.GuiGetFocusOwner() is Control focusOwner
            && _actionsContainer is not null
            && (_actionsContainer == focusOwner || _actionsContainer.IsAncestorOf(focusOwner)))
        {
            viewport.GuiReleaseFocus();
        }
    }

    private void ClearHoveredAttackTarget()
    {
        if (_hoveredAttackPawn is not null
            && GodotObject.IsInstanceValid(_hoveredAttackPawn)
            && _hoveredAttackPawn != _session?.CurrPawn
            && _hoveredAttackPawn != CurrPawn
            && !_hoveredAttackPawn.PawnHudEnabled)
        {
            _hoveredAttackPawn.ShowPawnStats(false);
        }

        _hoveredAttackPawn = null;
        if (_session is not null)
        {
            _session.AttackablePawn = null;
        }
    }

    private (TacticsPawn? Pawn, TacticsTile? Tile) GetHoveredPawnAndTile()
    {
        TacticsPawn? pawn = Get3DCanvasMousePosition(PawnCollisionMask) as TacticsPawn;
        TacticsTile? tile = pawn is not null && GodotObject.IsInstanceValid(pawn)
            ? pawn.GetTile()
            : Get3DCanvasMousePosition(TileCollisionMask) as TacticsTile;

        _session?.Arena?.MarkHoverTile(tile);
        return (pawn, tile);
    }

    private static bool IsPlayerPawn(TacticsPlayer player, TacticsPawn pawn)
    {
        foreach (TacticsPawn candidate in player.GetPawns())
        {
            if (ReferenceEquals(candidate, pawn))
            {
                return true;
            }
        }

        return false;
    }

    private void UpdateInputModeAndHints(bool forceUpdate = false)
    {
        bool isJoystick = _session?.IsJoystick ?? (Config?.IsJoystick ?? false);
        if (!forceUpdate && _lastAppliedIsJoystick == isJoystick)
        {
            return;
        }

        _lastAppliedIsJoystick = isJoystick;
        Input.MouseMode = isJoystick ? Input.MouseModeEnum.Hidden : Input.MouseModeEnum.Visible;

        if (_controllerHintsRect is not null)
        {
            Texture2D? targetTexture = isJoystick ? _layoutXbox : _layoutPc;
            if (targetTexture is not null && _controllerHintsRect.Texture != targetTexture)
            {
                _controllerHintsRect.Texture = targetTexture;
            }
        }
    }

    private Button[] CollectActionButtons()
    {
        var buttons = new List<Button>(5);
        if (_moveButton is not null) buttons.Add(_moveButton);
        if (_attackButton is not null) buttons.Add(_attackButton);
        if (_waitButton is not null) buttons.Add(_waitButton);
        if (_skipTurnButton is not null) buttons.Add(_skipTurnButton);
        if (_cancelButton is not null) buttons.Add(_cancelButton);
        return buttons.ToArray();
    }

    private void ConnectActionButtons()
    {
        if (_moveButton is not null) _moveButton.Pressed += OnMovePressed;
        if (_attackButton is not null) _attackButton.Pressed += OnAttackPressed;
        if (_waitButton is not null) _waitButton.Pressed += OnWaitPressed;
        if (_skipTurnButton is not null) _skipTurnButton.Pressed += OnSkipTurnPressed;
        if (_cancelButton is not null) _cancelButton.Pressed += OnCancelPressed;
    }

    private void DisconnectActionButtons()
    {
        if (_moveButton is not null) _moveButton.Pressed -= OnMovePressed;
        if (_attackButton is not null) _attackButton.Pressed -= OnAttackPressed;
        if (_waitButton is not null) _waitButton.Pressed -= OnWaitPressed;
        if (_skipTurnButton is not null) _skipTurnButton.Pressed -= OnSkipTurnPressed;
        if (_cancelButton is not null) _cancelButton.Pressed -= OnCancelPressed;
    }
}

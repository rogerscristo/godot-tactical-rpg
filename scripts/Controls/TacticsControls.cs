using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Arena;
using GodotTacticalRpg.Combat;
using GodotTacticalRpg.Core;
using GodotTacticalRpg.Spells;
using GodotTacticalRpg.Vfx;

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
    private HBoxContainer? _hbox;
    private VBoxContainer? _actionsContainer;
    private Button? _moveButton;
    private Button? _attackButton;
    private Button? _magicButton;
    private Button? _waitButton;
    private Button? _skipTurnButton;
    private Button? _cancelButton;
    private Button[] _actionButtons = [];
    private PanelContainer? _spellPickerPanel;
    private Label? _spellHeaderLabel;
    private Button? _grimoireToggleButton;
    private VBoxContainer? _spellListContainer;
    private Label? _spellDescLabel;
    private TacticsPawn? _spellPickerPawn;
    private bool _spellPickerGrimoireState;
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

        _hbox = GetNodeOrNull<HBoxContainer>("HBox");
        _actionsContainer = GetNodeOrNull<VBoxContainer>("%Actions");
        _moveButton = _actionsContainer?.GetNodeOrNull<Button>("Move");
        _attackButton = _actionsContainer?.GetNodeOrNull<Button>("Attack");
        _magicButton = _actionsContainer?.GetNodeOrNull<Button>("Magic");
        _waitButton = _actionsContainer?.GetNodeOrNull<Button>("Wait");
        _skipTurnButton = _actionsContainer?.GetNodeOrNull<Button>("Debug_next_turn");
        _cancelButton = _actionsContainer?.GetNodeOrNull<Button>("Cancel");
        _actionButtons = CollectActionButtons();
        BuildSpellPickerUi();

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
        if (_grimoireToggleButton is not null)
        {
            _grimoireToggleButton.Toggled -= OnGrimoireToggled;
        }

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
        if (_session is null)
        {
            return;
        }

        if (@event is InputEventKey keyEvent
            && keyEvent.Pressed
            && !keyEvent.Echo
            && keyEvent.Keycode == Key.G
            && _session.PlayerStage is PlayerTurnStage.SelectSpell or PlayerTurnStage.SelectSpellTarget)
        {
            SetGrimoireMode(!_session.GrimoireMode);
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (!@event.IsActionPressed("ui_cancel"))
        {
            return;
        }

        if (_session.PlayerStage is PlayerTurnStage.ShowActions
            or PlayerTurnStage.ShowMovements
            or PlayerTurnStage.SelectLocation
            or PlayerTurnStage.DisplayTargets
            or PlayerTurnStage.SelectAttackTarget
            or PlayerTurnStage.SelectSpell
            or PlayerTurnStage.DisplaySpellTargets
            or PlayerTurnStage.SelectSpellTarget)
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
            _session.SelectedSpell = null;
            _session.SpellTargetTile = null;
        }

        HideSpellPicker();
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

        if (_spellPickerPanel is { Visible: true }
            && _spellPickerPanel.GetGlobalRect().HasPoint(mousePos))
        {
            return true;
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
            HideSpellPicker();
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

        if (_magicButton is not null)
        {
            _magicButton.Disabled = !pawn.CanAttack;
        }

        bool shouldShow = visible && pawn.CanAct();
        bool wasVisible = _actionsContainer.Visible;
        _actionsContainer.Visible = shouldShow;

        if (!shouldShow || stage is not (PlayerTurnStage.SelectSpell or PlayerTurnStage.DisplaySpellTargets or PlayerTurnStage.SelectSpellTarget))
        {
            HideSpellPicker();
        }

        if (shouldShow && stage == PlayerTurnStage.ShowActions)
        {
            if (!wasVisible || _lastMenuStage != PlayerTurnStage.ShowActions)
            {
                GrabFirstEnabledActionFocus();
            }
        }
        else if (!shouldShow || stage is PlayerTurnStage.SelectLocation or PlayerTurnStage.SelectAttackTarget or PlayerTurnStage.SelectSpellTarget)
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

    public void SelectSpell()
    {
        if (_session is null)
        {
            return;
        }

        SetActionsMenuVisibility(true, _session.CurrPawn);
        if (_spellPickerPanel is not null
            && (!_spellPickerPanel.Visible
                || _spellPickerPawn != _session.CurrPawn
                || _spellPickerGrimoireState != _session.GrimoireMode))
        {
            RefreshSpellPicker();
        }
    }

    public void SelectSpellTarget()
    {
        if (_session is null || _session.Arena is null)
        {
            return;
        }

        TacticsPawn? caster = _session.CurrPawn;
        SpellDefinition? spell = _session.SelectedSpell;
        if (caster is null || !GodotObject.IsInstanceValid(caster) || spell is null)
        {
            _session.PlayerStage = PlayerTurnStage.SelectSpell;
            return;
        }

        _tileMarkersDirty = true;
        SetActionsMenuVisibility(true, caster);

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
            && _hoveredAttackPawn != caster
            && _hoveredAttackPawn != CurrPawn
            && !_hoveredAttackPawn.PawnHudEnabled)
        {
            _hoveredAttackPawn.ShowPawnStats(false);
        }

        if (hasLivingOccupier && occupier != caster && occupier != CurrPawn)
        {
            occupier!.ShowPawnStats(true);
            _hoveredAttackPawn = occupier;
        }
        else
        {
            _hoveredAttackPawn = null;
        }

        _session.Arena.ClearSpellAreaPreview();

        TacticsTile? casterTile = caster.GetTile();
        bool isTileInRange = tile is not null && GodotObject.IsInstanceValid(tile) && tile.SpellTargetable;

        if (isTileInRange)
        {
            if (spell.AreaShape is SpellAreaShape.AllEnemies or SpellAreaShape.AllAllies)
            {
                List<TacticsTile> sideTiles = CollectSideTilesForPreview(caster, spell.AreaShape == SpellAreaShape.AllAllies);
                if (sideTiles.Count > 0)
                {
                    _session.Arena.MarkSpellAreaPreview(sideTiles, spell.IsBeneficial);
                }
            }
            else if (spell.AreaShape == SpellAreaShape.Self)
            {
                if (casterTile is not null)
                {
                    _session.Arena.MarkSpellAreaPreview(new List<TacticsTile> { casterTile }, spell.IsBeneficial);
                }
            }
            else
            {
                List<TacticsTile> previewTiles = _session.Arena.GetTilesInArea(tile!, spell.AoeRadius, spell.AreaShape, casterTile);
                _session.Arena.MarkSpellAreaPreview(previewTiles, spell.IsBeneficial);
            }
        }

        bool isValidTarget = isTileInRange
            && (spell.EffectType != SpellEffectType.Teleport || !tile!.IsTaken());

        if (Input.IsActionJustPressed("ui_accept") && isValidTarget)
        {
            _session.SpellTargetTile = tile;
            _session.CameraTarget = tile;
            Color pulseColor = VfxPalettes.Get(spell.Theme).Primary;
            _session.Vfx?.PlayTilePulse(tile!.GlobalPosition, pulseColor);
            HideSpellPicker();
            _session.PlayerStage = PlayerTurnStage.CastSpell;
        }
    }

    private void OnMovePressed()
    {
        if (!CanTriggerActionButton() || !_session!.CurrPawn!.CanMove)
        {
            return;
        }

        HideSpellPicker();
        _session.SelectedSpell = null;
        _session.SpellTargetTile = null;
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

        HideSpellPicker();
        _session.SelectedSpell = null;
        _session.SpellTargetTile = null;
        _tileMarkersDirty = true;
        GetViewport()?.GuiReleaseFocus();
        _session.PlayerStage = PlayerTurnStage.DisplayTargets;
    }

    private void OnMagicPressed()
    {
        if (!CanTriggerActionButton() || !_session!.CurrPawn!.CanAttack)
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

        _session.SelectedSpell = null;
        _session.SpellTargetTile = null;
        _session.Arena?.ResetAllTileMarkers();
        _tileMarkersDirty = true;
        GetViewport()?.GuiReleaseFocus();
        _session.PlayerStage = PlayerTurnStage.SelectSpell;
        RefreshSpellPicker();
    }

    private void OnWaitPressed()
    {
        if (!CanTriggerActionButton())
        {
            return;
        }

        HideSpellPicker();
        _session!.SelectedSpell = null;
        _session.SpellTargetTile = null;
        ClearHoveredAttackTarget();
        if (_session.DisplayOpponentStats)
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

        HideSpellPicker();
        _session.SelectedSpell = null;
        _session.SpellTargetTile = null;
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

        switch (_session.PlayerStage)
        {
            case PlayerTurnStage.SelectSpellTarget:
            case PlayerTurnStage.DisplaySpellTargets:
                _session.Arena?.ResetAllTileMarkers();
                _session.SelectedSpell = null;
                _session.SpellTargetTile = null;
                _session.PlayerStage = PlayerTurnStage.SelectSpell;
                RefreshSpellPicker();
                break;
            case PlayerTurnStage.SelectSpell:
                HideSpellPicker();
                _session.SelectedSpell = null;
                _session.SpellTargetTile = null;
                _session.PlayerStage = PlayerTurnStage.ShowActions;
                break;
            default:
                HideSpellPicker();
                _session.SelectedSpell = null;
                _session.SpellTargetTile = null;
                _session.PlayerStage = _session.PlayerStage > PlayerTurnStage.ShowActions
                    ? PlayerTurnStage.ShowActions
                    : PlayerTurnStage.SelectPawn;
                break;
        }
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
                or PlayerTurnStage.SelectAttackTarget
                or PlayerTurnStage.SelectSpell
                or PlayerTurnStage.DisplaySpellTargets
                or PlayerTurnStage.SelectSpellTarget;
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
        var buttons = new List<Button>(6);
        if (_moveButton is not null) buttons.Add(_moveButton);
        if (_attackButton is not null) buttons.Add(_attackButton);
        if (_magicButton is not null) buttons.Add(_magicButton);
        if (_waitButton is not null) buttons.Add(_waitButton);
        if (_skipTurnButton is not null) buttons.Add(_skipTurnButton);
        if (_cancelButton is not null) buttons.Add(_cancelButton);
        return buttons.ToArray();
    }

    private void ConnectActionButtons()
    {
        if (_moveButton is not null) _moveButton.Pressed += OnMovePressed;
        if (_attackButton is not null) _attackButton.Pressed += OnAttackPressed;
        if (_magicButton is not null) _magicButton.Pressed += OnMagicPressed;
        if (_waitButton is not null) _waitButton.Pressed += OnWaitPressed;
        if (_skipTurnButton is not null) _skipTurnButton.Pressed += OnSkipTurnPressed;
        if (_cancelButton is not null) _cancelButton.Pressed += OnCancelPressed;
    }

    private void DisconnectActionButtons()
    {
        if (_moveButton is not null) _moveButton.Pressed -= OnMovePressed;
        if (_attackButton is not null) _attackButton.Pressed -= OnAttackPressed;
        if (_magicButton is not null) _magicButton.Pressed -= OnMagicPressed;
        if (_waitButton is not null) _waitButton.Pressed -= OnWaitPressed;
        if (_skipTurnButton is not null) _skipTurnButton.Pressed -= OnSkipTurnPressed;
        if (_cancelButton is not null) _cancelButton.Pressed -= OnCancelPressed;
    }

    private void BuildSpellPickerUi()
    {
        var panelStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.07f, 0.08f, 0.13f, 0.92f),
            BorderColor = new Color(0.48f, 0.36f, 0.85f, 0.88f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            CornerRadiusBottomLeft = 8,
            CornerRadiusBottomRight = 8,
            ContentMarginLeft = 10,
            ContentMarginTop = 10,
            ContentMarginRight = 10,
            ContentMarginBottom = 10
        };

        _spellPickerPanel = new PanelContainer
        {
            Name = "SpellPicker",
            Visible = false,
            CustomMinimumSize = new Vector2(360, 420),
            SizeFlagsVertical = SizeFlags.ShrinkEnd,
            MouseFilter = MouseFilterEnum.Stop
        };
        _spellPickerPanel.AddThemeStyleboxOverride("panel", panelStyle);

        if (_hbox is not null)
        {
            _hbox.AddChild(_spellPickerPanel);
            if (_hbox.GetChildCount() >= 2)
            {
                _hbox.MoveChild(_spellPickerPanel, 1);
            }
        }
        else
        {
            AddChild(_spellPickerPanel);
        }

        var rootVBox = new VBoxContainer();
        rootVBox.AddThemeConstantOverride("separation", 6);
        _spellPickerPanel.AddChild(rootVBox);

        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 8);
        rootVBox.AddChild(headerRow);

        _spellHeaderLabel = new Label
        {
            Text = "Magic / Skills",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center
        };
        _spellHeaderLabel.AddThemeFontSizeOverride("font_size", 15);
        headerRow.AddChild(_spellHeaderLabel);

        _grimoireToggleButton = new Button
        {
            Text = $"Grimoire (All {SpellBook.All.Count})",
            ToggleMode = true,
            CustomMinimumSize = new Vector2(148, 30),
            TooltipText = $"Toggle all {SpellBook.All.Count} spells with free MP [G]",
            MouseFilter = MouseFilterEnum.Stop
        };
        _grimoireToggleButton.AddThemeFontSizeOverride("font_size", 12);
        _grimoireToggleButton.Toggled += OnGrimoireToggled;
        headerRow.AddChild(_grimoireToggleButton);

        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(340, 310),
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        rootVBox.AddChild(scroll);

        _spellListContainer = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _spellListContainer.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(_spellListContainer);

        _spellDescLabel = new Label
        {
            Text = "Select a spell or skill.",
            CustomMinimumSize = new Vector2(340, 48),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _spellDescLabel.AddThemeFontSizeOverride("font_size", 12);
        _spellDescLabel.Modulate = new Color(0.84f, 0.88f, 0.96f);
        rootVBox.AddChild(_spellDescLabel);
    }

    private void OnGrimoireToggled(bool pressed)
    {
        SetGrimoireMode(pressed);
    }

    private void SetGrimoireMode(bool enabled)
    {
        if (_session is null)
        {
            return;
        }

        _session.GrimoireMode = enabled;
        if (_grimoireToggleButton is not null)
        {
            _grimoireToggleButton.SetPressedNoSignal(enabled);
            _grimoireToggleButton.Text = enabled
                ? $"Grimoire: ALL {SpellBook.All.Count}"
                : $"Grimoire (All {SpellBook.All.Count})";
        }

        if (_spellPickerPanel is { Visible: true } || _session.PlayerStage == PlayerTurnStage.SelectSpell)
        {
            RefreshSpellPicker();
        }
    }

    private void RefreshSpellPicker()
    {
        if (_session is null
            || _spellPickerPanel is null
            || _spellListContainer is null
            || _spellHeaderLabel is null
            || _spellDescLabel is null)
        {
            return;
        }

        TacticsPawn? pawn = _session.CurrPawn;
        if (pawn is null || !GodotObject.IsInstanceValid(pawn))
        {
            HideSpellPicker();
            return;
        }

        _spellPickerPawn = pawn;
        _spellPickerGrimoireState = _session.GrimoireMode;

        if (_grimoireToggleButton is not null)
        {
            _grimoireToggleButton.SetPressedNoSignal(_session.GrimoireMode);
            _grimoireToggleButton.Text = _session.GrimoireMode
                ? $"Grimoire: ALL {SpellBook.All.Count}"
                : $"Grimoire (All {SpellBook.All.Count})";
        }

        string unitName = !string.IsNullOrEmpty(pawn.Stats.OverrideName)
            ? pawn.Stats.OverrideName
            : (!string.IsNullOrEmpty(pawn.ExpertiseName) ? pawn.ExpertiseName : pawn.Name.ToString());
        _spellHeaderLabel.Text = $"{unitName}  MP: {pawn.Stats.CurrMp}/{pawn.Stats.MaxMp}";

        foreach (Node child in _spellListContainer.GetChildren())
        {
            child.QueueFree();
        }

        IEnumerable<SpellDefinition> spells = _session.GrimoireMode
            ? SpellBook.All
            : SpellBook.GetForExpertise(pawn.ExpertiseName);

        int count = 0;
        foreach (SpellDefinition spell in spells)
        {
            count++;
            bool canAfford = _session.GrimoireMode || pawn.Stats.CurrMp >= spell.MpCost;
            string mpText = _session.GrimoireMode ? "FREE" : $"{spell.MpCost} MP";
            var button = new Button
            {
                Text = $"{spell.Name}  [{mpText}]  (R:{spell.Range} {spell.AreaShape})",
                CustomMinimumSize = new Vector2(320, 34),
                Alignment = HorizontalAlignment.Left,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                Disabled = !canAfford,
                MouseFilter = MouseFilterEnum.Stop,
                MouseDefaultCursorShape = CursorShape.PointingHand
            };
            button.AddThemeFontSizeOverride("font_size", 13);

            Color accent = VfxPalettes.Get(spell.Theme).Primary;
            button.SelfModulate = accent.Lerp(Colors.White, 0.45f);

            SpellDefinition capturedSpell = spell;
            button.Pressed += () => OnSpellChosen(capturedSpell);
            button.MouseEntered += () => UpdateSpellDescription(capturedSpell);
            button.FocusEntered += () => UpdateSpellDescription(capturedSpell);

            _spellListContainer.AddChild(button);
        }

        _spellDescLabel.Text = count > 0
            ? (_session.GrimoireMode
                ? $"Grimoire active: {count} spells unlocked (0 MP). Pick a spell!"
                : $"{count} class spells available. Press [G] for Grimoire (All {SpellBook.All.Count}).")
            : $"No class spells for this unit. Press [G] to open Grimoire (All {SpellBook.All.Count})!";

        _spellPickerPanel.Visible = true;
    }

    private void OnSpellChosen(SpellDefinition spell)
    {
        if (_session is null || _session.CurrPawn is null || !GodotObject.IsInstanceValid(_session.CurrPawn))
        {
            return;
        }

        if (!_session.GrimoireMode && _session.CurrPawn.Stats.CurrMp < spell.MpCost)
        {
            return;
        }

        _session.SelectedSpell = spell;
        _session.SpellTargetTile = null;
        UpdateSpellDescription(spell);
        _tileMarkersDirty = true;
        GetViewport()?.GuiReleaseFocus();
        _session.PlayerStage = PlayerTurnStage.DisplaySpellTargets;
    }

    private void UpdateSpellDescription(SpellDefinition spell)
    {
        if (_spellDescLabel is null)
        {
            return;
        }

        string statusPart = spell.StatusApplied != StatusEffectType.None
            ? $" | {spell.StatusApplied} ({spell.StatusDuration}t)"
            : string.Empty;
        _spellDescLabel.Text = $"{spell.Description}\nPow:{spell.Power} | Rng:{spell.Range} | AoE:{spell.AreaShape}({spell.AoeRadius}){statusPart}";
    }

    private void HideSpellPicker()
    {
        if (_spellPickerPanel is not null)
        {
            _spellPickerPanel.Visible = false;
        }

        _spellPickerPawn = null;
    }

    private List<TacticsTile> CollectSideTilesForPreview(TacticsPawn caster, bool sameSide)
    {
        var tiles = new List<TacticsTile>();
        Node? rootNode = caster.GetParent()?.GetParent();
        Node? casterSide = caster.GetParent();
        if (rootNode is null || casterSide is null)
        {
            return tiles;
        }

        foreach (Node side in rootNode.GetChildren())
        {
            if (side is not TacticsParticipant)
            {
                continue;
            }

            bool isSame = side == casterSide;
            if (isSame != sameSide)
            {
                continue;
            }

            foreach (Node child in side.GetChildren())
            {
                if (child is TacticsPawn pawn && pawn.IsAlive())
                {
                    TacticsTile? pt = pawn.GetTile();
                    if (pt is not null && !tiles.Contains(pt))
                    {
                        tiles.Add(pt);
                    }
                }
            }
        }

        return tiles;
    }
}

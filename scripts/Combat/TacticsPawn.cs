using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Arena;
using GodotTacticalRpg.Core;
using PawnStats = GodotTacticalRpg.Stats.Stats;

namespace GodotTacticalRpg.Combat;

/// <summary>
/// Represents an individual tactical unit on the grid, handling path movement,
/// combat attacks, tile occupancy queries, and reactive HUD updates.
/// </summary>
[GlobalClass]
public partial class TacticsPawn : CharacterBody3D
{
    private const float MaxFallSpeed = 16.0f;
    private const float WaypointReachTolerance = 0.05f;
    private const float WaypointSnapDistance = 0.15f;

    private RayCast3D _tileRay = null!;
    private Vector3 _moveDirection = Vector3.Zero;
    private float _fallSpeed;
    private bool _isDescending;
    private float _waitDelay;
    private bool _canMove = true;
    private bool _canAttack = true;

    public PawnStats Stats { get; private set; } = null!;
    public string ExpertiseName { get; private set; } = string.Empty;
    public TacticsPawnSprite Character { get; private set; } = null!;
    public bool PawnHudEnabled { get; set; }

    public bool CanMove
    {
        get => _canMove;
        set
        {
            if (_canMove == value)
            {
                return;
            }

            _canMove = value;
            UpdateTint();
        }
    }

    public bool CanAttack
    {
        get => _canAttack;
        set
        {
            if (_canAttack == value)
            {
                return;
            }

            _canAttack = value;
            UpdateTint();
        }
    }

    public bool IsJumping { get; private set; }
    public bool IsMoving { get; private set; }
    public bool IsAttacking => _waitDelay > 0.0f;
    public Queue<Vector3> PathfindingQueue { get; } = new();
    public bool HasPendingPath => PathfindingQueue.Count > 0;

    public override void _Ready()
    {
        Stats = GetNode<PawnStats>("Expertise/Stats");
        ExpertiseName = Stats.Expertise;
        Character = GetNode<TacticsPawnSprite>("Character");
        _tileRay = GetNode<RayCast3D>("Tile");
        _tileRay.Enabled = false;

        Character.Setup(Stats, ExpertiseName);
        Stats.HealthChanged += OnHealthChanged;
        UpdateTint();
        ShowPawnStats(false);
    }

    public override void _ExitTree()
    {
        if (Stats is not null)
        {
            Stats.HealthChanged -= OnHealthChanged;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        float deltaSec = (float)delta;
        Character.RotateSprite(GlobalBasis);
        MoveAlongPath(deltaSec);
        Character.StartAnimator(_moveDirection, IsJumping);
    }

    public void SetPath(Queue<Vector3> path)
    {
        PathfindingQueue.Clear();
        _moveDirection = Vector3.Zero;
        IsJumping = false;
        _isDescending = false;
        _fallSpeed = 0.0f;

        if (path is null)
        {
            return;
        }

        foreach (Vector3 waypoint in path)
        {
            PathfindingQueue.Enqueue(waypoint);
        }
    }

    public bool Center() => Character.AdjustToCenter(this);

    public void ShowPawnStats(bool visible) => Character.SetStatsVisible(visible);

    public TacticsTile? GetTile()
    {
        _tileRay.ForceRaycastUpdate();
        return _tileRay.GetCollider() as TacticsTile;
    }

    public bool IsAlive() => Stats.CurrHealth > 0;

    public bool CanPawnMove() => CanMove && IsAlive();

    public bool CanPawnAttack() => CanAttack && IsAlive();

    public bool CanAct() => (CanMove || CanAttack) && IsAlive();

    public void ResetTurn()
    {
        CanMove = true;
        CanAttack = true;
        UpdateTint();
    }

    public void EndPawnTurn()
    {
        CanMove = false;
        CanAttack = false;
        UpdateTint();
    }

    public void LookAtDirection(Vector3 dir)
    {
        Vector3 axisMask = Mathf.Abs(dir.X) > Mathf.Abs(dir.Z)
            ? new Vector3(1.0f, 0.0f, 0.0f)
            : new Vector3(0.0f, 0.0f, 1.0f);
        Vector3 fixedDir = dir * axisMask;
        if (fixedDir.LengthSquared() < 0.00001f)
        {
            return;
        }

        float angle = Vector3.Forward.SignedAngleTo(fixedDir.Normalized(), Vector3.Up) + Mathf.Pi;
        Rotation = Vector3.Up * angle;
    }

    public bool AttackTargetPawn(TacticsPawn targetPawn, float delta)
    {
        LookAtDirection(targetPawn.GlobalPosition - GlobalPosition);

        if (CanAttack && _waitDelay > TacticsConfig.MinTimeForAttack / 4.0f)
        {
            targetPawn.Stats.ApplyToCurrHealth(-Stats.AttackPower);
            targetPawn.Character.PlayDamageAnimation();

            if (DebugLog.DebugEnabled)
            {
                GD.PrintRich($"[color=pink]Attacked {targetPawn.Name} for {Stats.AttackPower} damage.[/color]");
            }

            CanAttack = false;
        }

        if (_waitDelay < TacticsConfig.MinTimeForAttack)
        {
            _waitDelay += delta;
            return false;
        }

        _waitDelay = 0.0f;
        return true;
    }

    public void MoveAlongPath(float delta)
    {
        if (PathfindingQueue.Count == 0 || !CanMove)
        {
            return;
        }

        Vector3 targetPos = PathfindingQueue.Peek();
        Vector3 toTarget = targetPos - GlobalPosition;

        if (_moveDirection == Vector3.Zero)
        {
            IsMoving = true;
            _moveDirection = toTarget;
            IsJumping = Mathf.Abs(toTarget.Y) > TacticsConfig.MinHeightToJump;
            _isDescending = toTarget.Y < -TacticsConfig.MinHeightToJump;
            _fallSpeed = 0.0f;
        }

        if (_isDescending)
        {
            MoveDescendingWaypoint(targetPos, toTarget, delta);
            return;
        }

        MoveFlatOrAscendingWaypoint(targetPos, toTarget, delta);
    }

    private void MoveDescendingWaypoint(Vector3 targetPos, Vector3 toTarget, float delta)
    {
        Vector3 horizontalToTarget = new(toTarget.X, 0.0f, toTarget.Z);
        float horizontalDist = horizontalToTarget.Length();

        if (horizontalDist > WaypointSnapDistance)
        {
            LookAtDirection(horizontalToTarget);
            float walkStep = TacticsConfig.BaseWalkSpeed * delta;

            if (horizontalDist <= walkStep + WaypointReachTolerance)
            {
                GlobalPosition = new Vector3(targetPos.X, GlobalPosition.Y, targetPos.Z);
            }
            else
            {
                Vector3 horizDir = horizontalToTarget / horizontalDist;
                Velocity = horizDir * TacticsConfig.BaseWalkSpeed;
                UpDirection = Vector3.Up;
                MoveAndSlide();

                Vector3 remainingHoriz = new(targetPos.X - GlobalPosition.X, 0.0f, targetPos.Z - GlobalPosition.Z);
                if (remainingHoriz.Length() <= WaypointSnapDistance || remainingHoriz.Dot(horizDir) <= 0.0f)
                {
                    GlobalPosition = new Vector3(targetPos.X, GlobalPosition.Y, targetPos.Z);
                }
            }

            return;
        }

        _fallSpeed = Mathf.Min(_fallSpeed + TacticsConfig.GravityStrength * delta, MaxFallSpeed);
        float fallStep = _fallSpeed * delta;
        float remainingY = GlobalPosition.Y - targetPos.Y;

        if (remainingY <= fallStep + WaypointReachTolerance ||
            GlobalPosition.DistanceTo(targetPos) <= fallStep + WaypointReachTolerance)
        {
            CompleteWaypoint(targetPos);
            return;
        }

        GlobalPosition = new Vector3(targetPos.X, GlobalPosition.Y, targetPos.Z);
        Velocity = Vector3.Down * _fallSpeed;
        UpDirection = Vector3.Up;
        MoveAndSlide();

        if (GlobalPosition.Y <= targetPos.Y + WaypointReachTolerance)
        {
            CompleteWaypoint(targetPos);
        }
    }

    private void MoveFlatOrAscendingWaypoint(Vector3 targetPos, Vector3 toTarget, float delta)
    {
        LookAtDirection(_moveDirection);

        float speed = IsJumping
            ? Mathf.Max(Mathf.Abs(_moveDirection.Y) * 2.3f, 3.0f)
            : TacticsConfig.BaseWalkSpeed;
        float step = speed * delta;
        float dist = toTarget.Length();

        if (dist <= step + WaypointReachTolerance)
        {
            CompleteWaypoint(targetPos);
            return;
        }

        Velocity = (toTarget / dist) * speed;
        UpDirection = Vector3.Up;
        MoveAndSlide();

        Vector3 remaining = targetPos - GlobalPosition;
        if (remaining.Length() <= WaypointSnapDistance || remaining.Dot(_moveDirection) <= 0.0f)
        {
            CompleteWaypoint(targetPos);
        }
    }

    private void CompleteWaypoint(Vector3 targetPos)
    {
        GlobalPosition = targetPos;
        PathfindingQueue.Dequeue();
        ResetMovementState();
        CheckMovementCompletion();
    }

    private void ResetMovementState()
    {
        _moveDirection = Vector3.Zero;
        IsJumping = false;
        _isDescending = false;
        _fallSpeed = 0.0f;
        CanMove = PathfindingQueue.Count > 0;
    }

    private void CheckMovementCompletion()
    {
        if (!CanMove)
        {
            IsMoving = false;
            Center();
        }
    }

    private void OnHealthChanged(int currentHealth, int maxHealth)
    {
        Character.UpdateHealthLabel(currentHealth, maxHealth);
        UpdateTint();

        if (currentHealth <= 0)
        {
            CollisionLayer = 0;
            CollisionMask = 0;
            ShowPawnStats(false);
            PawnHudEnabled = false;
            PathfindingQueue.Clear();
            ResetMovementState();
            IsMoving = false;
            _tileRay.Enabled = false;
            Visible = false;
        }
    }

    private void UpdateTint()
    {
        if (Character is null || Stats is null)
        {
            return;
        }

        Character.SetUnableToActTint(!CanAct());
    }
}

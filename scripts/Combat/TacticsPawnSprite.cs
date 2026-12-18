using Godot;
using GodotTacticalRpg.Arena;
using GodotTacticalRpg.Core;
using PawnStats = GodotTacticalRpg.Stats.Stats;

namespace GodotTacticalRpg.Combat;

/// <summary>
/// Manages a pawn's 3D billboard sprite, animation state machine, orientation relative to the camera,
/// and overhead name/health HUD.
/// </summary>
[GlobalClass]
public partial class TacticsPawnSprite : Sprite3D
{
    private AnimationTree _animationTree = null!;
    private Node3D _characterUi = null!;
    private Label3D _nameLabel = null!;
    private Label3D _healthLabel = null!;
    private AnimationNodeStateMachinePlayback? _animator;
    private bool _unableToAct;
    private Tween? _flashTween;

    public int CurrFrame { get; set; }

    public override void _ExitTree()
    {
        _flashTween?.Kill();
        _flashTween = null;
    }

    public override void _Ready()
    {
        _animationTree = GetNode<AnimationTree>("AnimationTree");
        _characterUi = GetNode<Node3D>("CharacterUI");
        _nameLabel = GetNode<Label3D>("CharacterUI/NameLabel");
        _healthLabel = GetNode<Label3D>("CharacterUI/HealthLabel");
    }

    public void Setup(PawnStats stats, string expertise)
    {
        AnimationNodeStateMachinePlayback? playback =
            _animationTree.Get("parameters/playback").As<AnimationNodeStateMachinePlayback>();

        if (playback is null)
        {
            GD.PushError($"Expected AnimationNodeStateMachinePlayback on {GetPath()}, but got null.");
            return;
        }

        _animator = playback;
        _animator.Start("IDLE");
        _animationTree.Active = true;

        if (!string.IsNullOrEmpty(stats.Sprite) && ResourceLoader.Exists(stats.Sprite))
        {
            Texture2D? loadedTexture = GD.Load<Texture2D>(stats.Sprite);
            if (loadedTexture is not null)
            {
                Texture = loadedTexture;
            }
        }

        _nameLabel.Text = !string.IsNullOrEmpty(stats.OverrideName)
            ? stats.OverrideName
            : (!string.IsNullOrEmpty(expertise)
                ? expertise
                : GetParent()?.Name.ToString() ?? "Unit");

        UpdateHealthLabel(stats.CurrHealth, stats.MaxHealth);
    }

    public void StartAnimator(Vector3 moveDirection, bool isJumping)
    {
        if (_animator is null)
        {
            return;
        }

        string? targetState = null;
        if (moveDirection == Vector3.Zero)
        {
            targetState = "IDLE";
        }
        else if (isJumping)
        {
            targetState = "JUMP";
        }

        if (targetState == "IDLE" && _animator.GetCurrentNode() == "DAMAGE")
        {
            return;
        }

        if (targetState is not null && _animator.GetCurrentNode() != targetState)
        {
            _animator.Travel(targetState);
        }
    }

    public void PlayDamageAnimation()
    {
        if (_animator is not null && _animator.GetCurrentNode() != "DAMAGE")
        {
            _animator.Travel("DAMAGE");
        }
    }

    public void RotateSprite(Basis pawnGlobalBasis)
    {
        Camera3D? camera = GetViewport()?.GetCamera3D();
        if (camera is null)
        {
            return;
        }

        Vector3 cameraForward = -camera.GlobalBasis.Z;
        float scalar = pawnGlobalBasis.Z.Dot(cameraForward);
        FlipH = pawnGlobalBasis.X.Dot(cameraForward) > 0.0f;

        if (scalar < -0.306f)
        {
            Frame = CurrFrame;
        }
        else if (scalar > 0.306f)
        {
            Frame = CurrFrame + TacticsConfig.AnimationFrames;
        }
    }

    public void UpdateHealthLabel(int currentHealth, int maxHealth)
    {
        _healthLabel.Text = $"{currentHealth}/{maxHealth}";
    }

    public void SetStatsVisible(bool visible)
    {
        _characterUi.Visible = visible;
    }

    public void SetUnableToActTint(bool unableToAct)
    {
        _unableToAct = unableToAct;
        if (_flashTween is null || !_flashTween.IsRunning())
        {
            Modulate = GetBaseTint();
        }
    }

    public void FlashColor(Color tint, float duration = 0.28f)
    {
        _flashTween?.Kill();
        Modulate = tint;
        _flashTween = CreateTween();
        _flashTween
            .TweenProperty(this, "modulate", GetBaseTint(), Mathf.Max(0.05f, duration))
            .SetTrans(Tween.TransitionType.Quad)
            .SetEase(Tween.EaseType.Out);
        _flashTween.TweenCallback(Callable.From(() =>
        {
            Modulate = GetBaseTint();
            _flashTween = null;
        }));
    }

    private Color GetBaseTint()
    {
        return _unableToAct
            ? new Color(0.5f, 0.5f, 0.5f)
            : new Color(1.0f, 1.0f, 1.0f);
    }

    public bool AdjustToCenter(TacticsPawn pawn)
    {
        TacticsTile? tile = pawn.GetTile();
        if (tile is not null && !pawn.IsMoving)
        {
            pawn.GlobalPosition = tile.GlobalPosition;
            return true;
        }

        return false;
    }
}

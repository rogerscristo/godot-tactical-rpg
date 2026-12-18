using Godot;
using GodotTacticalRpg.Core;

namespace GodotTacticalRpg.Controls;

/// <summary>
/// Manages the folding and unfolding animation of the controller hints overlay.
/// </summary>
[GlobalClass]
public partial class InputHints : Container
{
    private const float AnimationDuration = 0.3f;
    private const float FoldedOffset = -514.0f;
    private const float FoldedAlpha = 0.3f;

    private TacticsSession? _session;
    private Control? _controllerHints;
    private Tween? _activeTween;
    private bool _isFolded = true;

    public override void _Ready()
    {
        _controllerHints = GetNodeOrNull<Control>("ControllerHints");
        if (_controllerHints is null)
        {
            GD.PushError("InputHints requires a child Control node named 'ControllerHints'.");
            return;
        }

        _isFolded = _session?.InputHintsFolded ?? true;
        if (_session is not null)
        {
            _session.InputHintsFolded = _isFolded;
        }

        UpdateHintsVisibility(forceImmediate: true);

        _controllerHints.MouseEntered += OnMouseEntered;
        _controllerHints.MouseExited += OnMouseExited;
    }

    public void BindSession(TacticsSession session)
    {
        _session = session;
        _isFolded = session.InputHintsFolded;
        UpdateHintsVisibility(forceImmediate: true);
    }

    public override void _ExitTree()
    {
        if (_controllerHints is not null)
        {
            _controllerHints.MouseEntered -= OnMouseEntered;
            _controllerHints.MouseExited -= OnMouseExited;
        }

        KillActiveTween();
        _session = null;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("controller_hints"))
        {
            OnMouseEntered();
        }
        else if (@event.IsActionReleased("controller_hints"))
        {
            OnMouseExited();
        }
    }

    private void OnMouseEntered()
    {
        SetFolded(false);
    }

    private void OnMouseExited()
    {
        SetFolded(true);
    }

    private void SetFolded(bool folded)
    {
        _isFolded = folded;
        if (_session is not null)
        {
            _session.InputHintsFolded = folded;
        }

        UpdateHintsVisibility();
    }

    private void UpdateHintsVisibility(bool forceImmediate = false)
    {
        if (_controllerHints is null)
        {
            return;
        }

        float targetX = _isFolded ? FoldedOffset : 0.0f;
        float targetAlpha = _isFolded ? FoldedAlpha : 1.0f;

        KillActiveTween();

        if (forceImmediate)
        {
            Vector2 pos = Position;
            pos.X = targetX;
            Position = pos;

            Color modulate = Modulate;
            modulate.A = targetAlpha;
            Modulate = modulate;
            return;
        }

        _activeTween = CreateTween();
        _activeTween.SetParallel(true);
        _activeTween.SetTrans(Tween.TransitionType.Sine);
        _activeTween.SetEase(Tween.EaseType.InOut);
        _activeTween.TweenProperty(this, "position:x", targetX, AnimationDuration);
        _activeTween.TweenProperty(this, "modulate:a", targetAlpha, AnimationDuration);
    }

    private void KillActiveTween()
    {
        if (_activeTween is not null && _activeTween.IsValid())
        {
            _activeTween.Kill();
        }

        _activeTween = null;
    }
}

using Godot;
using GodotTacticalRpg.Core;

namespace GodotTacticalRpg.Camera;

/// <summary>
/// Tactical camera controller handling bounded panning, target focusing,
/// quaternion cardinal rotation, free look with quadrant snapping, and FOV zoom.
/// </summary>
[GlobalClass]
public partial class TacticsCamera : CharacterBody3D
{
    private const string DefaultConfigPath = "res://data/models/view/camera/tactics/camera.tres";

    private const float MinVelocity = 0.01f;
    private const float MinVelocityThreshold = 0.1f;
    private const float MinFocusDistance = 0.25f;
    private const float SpeedDivider = 4.0f;
    private const float MovementDeltaSmoothing = 8.0f;
    private const float FastSmoothing = 100.0f;
    private const float VelocitySmoothing = 8.0f;

    private const float RotationDeltaSmoothing = 10.0f;
    private const float RotationEpsilon = 0.01f;
    private const float MaxVertRotDeg = 20.0f;
    private const float MinVertRotDeg = -45.0f;
    private const float FreeLookRotFactor = 2.0f;
    private const float FreeLookTimeout = 0.05f;
    private const float PanningDelay = 0.05f;

    private const float ZoomDeltaSmoothing = 10.0f;
    private const float DefaultControllerDeadzone = 0.05f;
    private const float DefaultRightStickSensitivity = 1.0f;

    private static readonly int[] Quadrants = { 45, 135, 225, 315 };

    [Export]
    public TacticsCameraResource? Config { get; set; }

    public Camera3D CamNode { get; private set; } = null!;

    private Node3D _twistPivot = null!;
    private Node3D _pitchPivot = null!;

    private TacticsCameraResource _config = null!;
    private TacticsSession? _session;

    private Vector3 _targetVelocity = Vector3.Zero;
    private float _currentFov = TacticsConfig.DefaultCameraFov;
    private float _targetFov = TacticsConfig.DefaultCameraFov;
    private float _panningTimer;
    private float _freeLookTimer;
    private Vector2 _mousePos = Vector2.Zero;
    private Vector2I _viewportSize = Vector2I.Zero;

    private Tween? _quadSnapTween;
    private Tween? _zoomResetTween;

    private float _shakeIntensity;
    private float _shakeDuration;
    private float _shakeTimer;
    private float _fovPunchOffset;
    private float _fovPunchDuration;
    private float _fovPunchTimer;
    private readonly RandomNumberGenerator _rng = new();

    public override void _Ready()
    {
        _rng.Randomize();
        CacheNodes();
        ResolveConfig();

        if (_session is not null)
        {
            InitializeSessionState(_session);
        }
    }

    public override void _ExitTree()
    {
        _quadSnapTween?.Kill();
        _quadSnapTween = null;
        _zoomResetTween?.Kill();
        _zoomResetTween = null;

        if (CamNode is not null)
        {
            CamNode.HOffset = 0.0f;
            CamNode.VOffset = 0.0f;
        }

        if (_session?.Camera == this)
        {
            _session.Camera = null;
        }
    }

    public override void _Process(double delta)
    {
        if (_session is null)
        {
            return;
        }

        float dt = (float)delta;

        CheckFreeLookActivation(dt);

        if (_session.IsCameraFreeLook)
        {
            ProcessFreeLook(dt);
        }
        else if (!_session.IsSnappingToQuad)
        {
            RotateCamera(dt);
        }

        Vector2 inputDir = _session.CamDirection;
        if (inputDir != Vector2.Zero)
        {
            DirectionalPan(dt, inputDir);
        }
        else if (!_session.IsJoystick && IsCursorNearEdge())
        {
            EdgePan(dt);
        }
        else
        {
            _panningTimer = 0.0f;
            StabilizeCamera(dt);
        }

        if (Velocity.Length() < MinVelocity)
        {
            Velocity = Vector3.Zero;
        }

        FocusOnTarget();
        UpdateCameraShake(dt);
        ApplyZoomSmoothing(dt);
    }

    /// <summary>
    /// Applies a decaying screen shake offset to the camera node.
    /// </summary>
    public void AddShake(float intensity, float duration = 0.25f)
    {
        if (intensity <= 0.0f || duration <= 0.0f)
        {
            return;
        }

        float currentStrength = _shakeTimer > 0.0f && _shakeDuration > 0.0f
            ? _shakeIntensity * (_shakeTimer / _shakeDuration)
            : 0.0f;
        if (intensity >= currentStrength)
        {
            _shakeIntensity = intensity;
            _shakeDuration = duration;
            _shakeTimer = duration;
        }
    }

    /// <summary>
    /// Applies a decaying FOV punch offset layered cleanly over zoom smoothing.
    /// </summary>
    public void AddFovPunch(float deltaFov, float duration = 0.22f)
    {
        if (Mathf.IsZeroApprox(deltaFov) || duration <= 0.0f)
        {
            return;
        }

        _fovPunchOffset = deltaFov;
        _fovPunchDuration = duration;
        _fovPunchTimer = duration;
    }

    /// <summary>
    /// Binds this camera to the active scene session and initializes camera transforms and zoom state.
    /// </summary>
    public void BindSession(TacticsSession session)
    {
        _session = session;
        session.Camera = this;

        ResolveConfig();

        if (IsNodeReady())
        {
            InitializeSessionState(session);
        }
        else
        {
            PopulateSessionFromConfig(session);
        }
    }

    /// <summary>
    /// Moves the camera horizontally/vertically relative to the current twist orientation,
    /// clamping its position within the configured circular boundary.
    /// </summary>
    public void MoveCamera(float h, float v, bool isJoystick, float delta)
    {
        if (_session is null || !IsNodeReady() || TryGetValidCameraTarget(out _) || (Mathf.IsZeroApprox(h) && Mathf.IsZeroApprox(v)))
        {
            return;
        }

        float angle = Mathf.Atan2(-h, v) + _twistPivot.Rotation.Y;
        Vector3 dir = Vector3.Forward.Rotated(Vector3.Up, angle);

        float speedMultiplier = isJoystick ? _config.JoyPanSpeed : _config.MousePanSpeed;
        _targetVelocity = dir * _config.MoveSpeed * speedMultiplier;

        if (isJoystick)
        {
            _targetVelocity *= Mathf.Sqrt(h * h + v * v);
        }

        float alpha = Mathf.Clamp((_config.Smoothing * MovementDeltaSmoothing) * delta, 0.0f, 1.0f);
        Velocity = Velocity.Lerp(_targetVelocity * VelocitySmoothing, alpha);

        if (Velocity.Length() > MinVelocityThreshold)
        {
            Vector3 newPosition = GlobalPosition + Velocity * delta;
            Vector3 distanceFromCenter = newPosition - _session.BoundaryCenter;

            if (distanceFromCenter.Length() > _session.BoundaryRadius)
            {
                GlobalPosition = _session.BoundaryCenter + distanceFromCenter.Normalized() * _session.BoundaryRadius;
                Velocity = Vector3.Zero;
            }
            else
            {
                MoveAndSlide();
            }
        }
    }

    /// <summary>
    /// Smoothly rotates the camera pivots toward the session's target Euler angles using quaternion slerp.
    /// </summary>
    public void RotateCamera(float delta, float twistDeg = 0.0f)
    {
        if (_session is null || !IsNodeReady())
        {
            return;
        }

        if (!Mathf.IsZeroApprox(twistDeg))
        {
            _session.IsCameraRotating = true;
            _session.AddHorizontalRotation(twistDeg);
        }

        Quaternion currQuatT = Quaternion.FromEuler(_twistPivot.Rotation).Normalized();
        Quaternion currQuatP = Quaternion.FromEuler(_pitchPivot.Rotation).Normalized();

        Vector3 destinationT = new(
            0.0f,
            Mathf.DegToRad(_session.HorizontalRotDeg),
            0.0f);
        Vector3 destinationP = new(
            Mathf.DegToRad(_session.VerticalRotDeg),
            0.0f,
            Mathf.DegToRad(_session.ZRotDeg));

        Quaternion targetQuatT = Quaternion.FromEuler(destinationT).Normalized();
        Quaternion targetQuatP = Quaternion.FromEuler(destinationP).Normalized();

        float alpha = Mathf.Clamp((_session.RotationSpeed * RotationDeltaSmoothing) * delta, 0.0f, 1.0f);
        Quaternion newQuatT = currQuatT.Slerp(targetQuatT, alpha);
        Quaternion newQuatP = currQuatP.Slerp(targetQuatP, alpha);

        _twistPivot.Rotation = newQuatT.GetEuler();
        _pitchPivot.Rotation = newQuatP.GetEuler();

        bool twistDone = currQuatT.AngleTo(targetQuatT) < RotationEpsilon
            || newQuatT.AngleTo(targetQuatT) < RotationEpsilon;
        bool pitchDone = currQuatP.AngleTo(targetQuatP) < RotationEpsilon
            || newQuatP.AngleTo(targetQuatP) < RotationEpsilon;
        _session.IsCameraRotating = !(twistDone && pitchDone);
    }

    /// <summary>
    /// Adjusts the target FOV within [MinZoom, MaxZoom].
    /// </summary>
    public void ZoomCamera(float zoomIncrement)
    {
        ResolveConfig();
        _zoomResetTween?.Kill();
        _zoomResetTween = null;
        _targetFov = Mathf.Clamp(_targetFov + zoomIncrement, _config.MinZoom, _config.MaxZoom);
    }

    /// <summary>
    /// Smoothly tweens the camera FOV back to the default tactical camera FOV.
    /// </summary>
    public void ResetCameraZoom()
    {
        if (CamNode is null)
        {
            return;
        }

        ResolveConfig();
        _targetFov = Mathf.Clamp(TacticsConfig.DefaultCameraFov, _config.MinZoom, _config.MaxZoom);
        _zoomResetTween?.Kill();
        _zoomResetTween = CreateTween();
        _zoomResetTween
            .TweenProperty(CamNode, "fov", _targetFov, _config.ZoomDuration)
            .SetTrans(Tween.TransitionType.Sine);
        _zoomResetTween.TweenCallback(Callable.From(() =>
        {
            _currentFov = _targetFov;
            _zoomResetTween = null;
        }));
    }

    private void CacheNodes()
    {
        _twistPivot = GetNode<Node3D>("TwistPivot");
        _pitchPivot = GetNode<Node3D>("TwistPivot/PitchPivot");
        CamNode = GetNode<Camera3D>("TwistPivot/PitchPivot/Camera3D");
    }

    private void ResolveConfig()
    {
        if (_config is not null)
        {
            return;
        }

        _config = Config
            ?? ResourceLoader.Load(DefaultConfigPath) as TacticsCameraResource
            ?? new TacticsCameraResource();
        Config ??= _config;
    }

    private void PopulateSessionFromConfig(TacticsSession session)
    {
        session.BoundaryCenter = GlobalPosition;
        session.BoundaryRadius = _config.BoundaryRadius;
        session.VerticalRotDeg = _config.VerticalRot;
        session.HorizontalRotDeg = _config.HorizontalRot;
        session.ZRotDeg = _config.ZRot;
        session.RotationSpeed = _config.RotationSpeed / 10.0f;
        session.ZoomSpeed = _config.ZoomSpeed;
    }

    private void InitializeSessionState(TacticsSession session)
    {
        PopulateSessionFromConfig(session);

        _currentFov = _targetFov = CamNode.Fov;
        ApplyInitialRotation();
        RefreshViewportSize();
    }

    private void ApplyInitialRotation()
    {
        if (_session is null)
        {
            return;
        }

        _twistPivot.Rotation = new Vector3(
            0.0f,
            Mathf.DegToRad(_session.HorizontalRotDeg),
            0.0f);
        _pitchPivot.Rotation = new Vector3(
            Mathf.DegToRad(_session.VerticalRotDeg),
            0.0f,
            Mathf.DegToRad(_session.ZRotDeg));
        _session.IsCameraRotating = false;
    }

    private bool TryGetValidCameraTarget(out Node3D? target)
    {
        target = _session?.CameraTarget;
        if (target is null)
        {
            return false;
        }

        if (!IsInstanceValid(target))
        {
            if (_session is not null)
            {
                _session.CameraTarget = null;
            }

            target = null;
            return false;
        }

        return true;
    }

    private void FocusOnTarget()
    {
        if (_session is null || !TryGetValidCameraTarget(out Node3D? target) || target is null)
        {
            return;
        }

        Vector3 from = GlobalPosition;
        Vector3 to = target.GlobalPosition;

        Vector3 distanceFromCenter = to - _session.BoundaryCenter;
        if (distanceFromCenter.Length() > _session.BoundaryRadius)
        {
            to = _session.BoundaryCenter + distanceFromCenter.Normalized() * _session.BoundaryRadius;
        }

        if (from.DistanceTo(to) <= MinFocusDistance)
        {
            _session.CameraTarget = null;
            return;
        }

        Velocity = (to - from) * _config.MoveSpeed / SpeedDivider;
        UpDirection = Vector3.Up;
        MoveAndSlide();
    }

    private void StabilizeCamera(float delta)
    {
        if (TryGetValidCameraTarget(out _))
        {
            return;
        }

        _targetVelocity = Vector3.Zero;
        float alpha = Mathf.Clamp((_config.Smoothing * FastSmoothing) * delta, 0.0f, 1.0f);
        Velocity = Velocity.Lerp(Vector3.Zero, alpha);

        if (Velocity.Length() > MinVelocityThreshold)
        {
            MoveAndSlide();
        }
    }

    private void DirectionalPan(float delta, Vector2 inputDir)
    {
        bool isJoystick = _session?.IsJoystick ?? false;
        PerformPan(inputDir.X, -inputDir.Y, isJoystick, delta);
    }

    private void EdgePan(float delta)
    {
        if (!RefreshViewportSize())
        {
            // Keep using cached valid viewport size if unchanged; abort only if viewport size is invalid.
            if (_viewportSize.X <= 0 || _viewportSize.Y <= 0)
            {
                return;
            }
        }

        (float h, float v) = GetMousePanningValues();
        PerformPan(h, v, false, delta);
    }

    private void PerformPan(float h, float v, bool isJoystick, float delta)
    {
        if (!Mathf.IsZeroApprox(h) || !Mathf.IsZeroApprox(v))
        {
            _panningTimer += delta;
            if (_panningTimer >= PanningDelay)
            {
                MoveCamera(h, v, isJoystick, delta);
            }
        }
        else
        {
            _panningTimer = 0.0f;
        }
    }

    private bool IsCursorNearEdge()
    {
        if (_session is null || !_session.HasPointerMoved)
        {
            return false;
        }

        Viewport? viewport = GetViewport();
        if (viewport is null)
        {
            return false;
        }

        if (!RefreshViewportSize() && (_viewportSize.X <= 0 || _viewportSize.Y <= 0))
        {
            return false;
        }

        _mousePos = viewport.GetMousePosition();
        (float h, float v) = GetMousePanningValues();
        return !Mathf.IsZeroApprox(h) || !Mathf.IsZeroApprox(v);
    }

    private bool RefreshViewportSize()
    {
        Viewport? viewport = GetViewport();
        if (viewport is null)
        {
            return false;
        }

        Vector2 visibleSize = viewport.GetVisibleRect().Size;
        Vector2I vpSize = (Vector2I)visibleSize;
        if (vpSize.X <= 0 || vpSize.Y <= 0)
        {
            return false;
        }

        if (vpSize != _viewportSize)
        {
            _viewportSize = vpSize;
            return true;
        }

        return false;
    }

    private (float h, float v) GetMousePanningValues()
    {
        if (_viewportSize.X <= 0 || _viewportSize.Y <= 0)
        {
            return (0.0f, 0.0f);
        }

        float threshold = _config.BorderPanPxThreshold;
        float h = 0.0f;
        float v = 0.0f;

        if (_mousePos.X <= threshold)
        {
            h = -1.0f;
        }
        else if (_mousePos.X >= _viewportSize.X - threshold)
        {
            h = 1.0f;
        }

        if (_mousePos.Y <= threshold)
        {
            v = 1.0f;
        }
        else if (_mousePos.Y >= _viewportSize.Y - threshold)
        {
            v = -1.0f;
        }

        return (h, v);
    }

    private void CheckFreeLookActivation(float delta)
    {
        if (_session is null)
        {
            return;
        }

        if (_session.IsJoystick)
        {
            if (IsJoystickFreeLookActive())
            {
                DebugLog.LogNoSpam("joystick_free_look", true);
                _session.IsCameraFreeLook = true;
                _freeLookTimer = 0.0f;
            }
            else if (_session.IsCameraFreeLook)
            {
                _freeLookTimer += delta;
                if (_freeLookTimer >= FreeLookTimeout)
                {
                    DeactivateFreeLook();
                }
            }
            else
            {
                DebugLog.LogNoSpam("joystick_free_look", false);
            }
        }
        else
        {
            if (_session.FreeLookPressed && !_session.IsCameraFreeLook && !_session.IsCameraRotating)
            {
                _session.IsCameraFreeLook = true;
            }
            else if (!_session.FreeLookPressed && _session.IsCameraFreeLook)
            {
                DeactivateFreeLook();
            }
        }
    }

    private float GetControllerDeadzone()
    {
        return _session?.InputConfig?.ControllerDeadzone ?? DefaultControllerDeadzone;
    }

    private float GetRightStickSensitivity()
    {
        return _session?.InputConfig?.RightStickSensitivity ?? DefaultRightStickSensitivity;
    }

    private bool IsJoystickFreeLookActive()
    {
        if (_session is null)
        {
            return false;
        }

        float deadzone = GetControllerDeadzone();
        return Mathf.Abs(_session.RightStick.X) > deadzone
            || Mathf.Abs(_session.RightStick.Y) > deadzone;
    }

    private void ProcessFreeLook(float delta)
    {
        if (_session is null)
        {
            return;
        }

        if (_quadSnapTween is not null && _quadSnapTween.IsValid())
        {
            _quadSnapTween.Kill();
            _quadSnapTween = null;
            _session.IsSnappingToQuad = false;
        }

        CursorHelper.SetMoveCursor();

        Vector2 input = _session.IsJoystick
            ? GetJoystickFreeLookInput()
            : new Vector2(_session.TwistInput, _session.PitchInput);

        float nextYaw = _twistPivot.Rotation.Y + (input.X * FreeLookRotFactor) * delta;
        _twistPivot.Rotation = new Vector3(0.0f, nextYaw, 0.0f);

        float nextPitch = Mathf.Clamp(
            _pitchPivot.Rotation.X + (input.Y * FreeLookRotFactor) * delta,
            Mathf.DegToRad(MinVertRotDeg),
            Mathf.DegToRad(MaxVertRotDeg));
        _pitchPivot.Rotation = new Vector3(nextPitch, 0.0f, Mathf.DegToRad(_session.ZRotDeg));

        _session.TwistInput = 0.0f;
        _session.PitchInput = 0.0f;
    }

    private Vector2 GetJoystickFreeLookInput()
    {
        if (_session is null)
        {
            return Vector2.Zero;
        }

        float deadzone = GetControllerDeadzone();
        float sensitivity = GetRightStickSensitivity();
        Vector2 input = Vector2.Zero;
        if (Mathf.Abs(_session.RightStick.X) > deadzone)
        {
            input.X = -_session.RightStick.X * _session.RotationSpeed * sensitivity;
        }

        if (Mathf.Abs(_session.RightStick.Y) > deadzone)
        {
            input.Y = -_session.RightStick.Y * _session.RotationSpeed * sensitivity;
        }

        return input;
    }

    private void DeactivateFreeLook()
    {
        if (_session is null)
        {
            return;
        }

        _session.IsCameraFreeLook = false;
        _session.TwistInput = 0.0f;
        _session.PitchInput = 0.0f;
        CursorHelper.SetArrowCursor();
        SnapToNearestQuadrant();
    }

    private void SnapToNearestQuadrant()
    {
        if (_session is null)
        {
            return;
        }

        _session.IsSnappingToQuad = true;
        float nearestQuadrant = CalculateNearestQuadrant();
        float currentTwistY = _twistPivot.RotationDegrees.Y;
        float wrappedDiff = Mathf.Wrap(nearestQuadrant - currentTwistY, -180.0f, 180.0f);
        float targetTwistY = currentTwistY + wrappedDiff;
        Vector3 targetTwistRotation = new(0.0f, targetTwistY, 0.0f);
        Vector3 targetPitchRotation = new(_session.VerticalRotDeg, 0.0f, _session.ZRotDeg);

        TacticsSession session = _session;
        _quadSnapTween?.Kill();
        _quadSnapTween = CreateTween();
        _quadSnapTween
            .TweenProperty(_twistPivot, "rotation_degrees", targetTwistRotation, _config.QuadSnapDuration)
            .SetTrans(Tween.TransitionType.Sine);
        _quadSnapTween
            .Parallel()
            .TweenProperty(_pitchPivot, "rotation_degrees", targetPitchRotation, _config.QuadSnapDuration)
            .SetTrans(Tween.TransitionType.Sine);
        _quadSnapTween.TweenCallback(Callable.From(() =>
        {
            Vector3 twistDeg = _twistPivot.RotationDegrees;
            twistDeg.X = 0.0f;
            twistDeg.Y = Mathf.PosMod(twistDeg.Y, 360.0f);
            twistDeg.Z = 0.0f;
            _twistPivot.RotationDegrees = twistDeg;
            session.IsSnappingToQuad = false;
            _quadSnapTween = null;
        }));

        _session.HorizontalRotDeg = Mathf.PosMod(targetTwistY, 360.0f);
    }

    private float CalculateNearestQuadrant()
    {
        float currentRotation = Mathf.PosMod(_twistPivot.RotationDegrees.Y, 360.0f);
        int nearestQuadrant = Quadrants[0];
        float smallestDifference = 360.0f;

        foreach (int quadrant in Quadrants)
        {
            float difference = Mathf.Abs(currentRotation - quadrant);
            difference = Mathf.Min(difference, 360.0f - difference);
            if (difference < smallestDifference)
            {
                smallestDifference = difference;
                nearestQuadrant = quadrant;
            }
        }

        return nearestQuadrant;
    }

    private void UpdateCameraShake(float delta)
    {
        if (CamNode is null)
        {
            return;
        }

        if (_shakeTimer > 0.0f && _shakeDuration > 0.0f)
        {
            _shakeTimer = Mathf.Max(0.0f, _shakeTimer - delta);
            float decay = _shakeTimer / _shakeDuration;
            float magnitude = _shakeIntensity * decay;
            CamNode.HOffset = _rng.RandfRange(-magnitude, magnitude);
            CamNode.VOffset = _rng.RandfRange(-magnitude, magnitude);

            if (_shakeTimer <= 0.0f)
            {
                _shakeIntensity = 0.0f;
                _shakeDuration = 0.0f;
                CamNode.HOffset = 0.0f;
                CamNode.VOffset = 0.0f;
            }
        }
    }

    private void ApplyZoomSmoothing(float delta)
    {
        float punchOffset = 0.0f;
        bool punchActive = _fovPunchTimer > 0.0f && _fovPunchDuration > 0.0f;
        if (punchActive)
        {
            float t = Mathf.Clamp(_fovPunchTimer / _fovPunchDuration, 0.0f, 1.0f);
            punchOffset = _fovPunchOffset * (t * t);
            _fovPunchTimer = Mathf.Max(0.0f, _fovPunchTimer - delta);
        }
        else if (!Mathf.IsZeroApprox(_fovPunchOffset))
        {
            _fovPunchOffset = 0.0f;
            _fovPunchDuration = 0.0f;
            if (CamNode is not null && (_zoomResetTween is null || !_zoomResetTween.IsRunning()))
            {
                CamNode.Fov = _currentFov;
            }
        }

        if (CamNode is null)
        {
            return;
        }

        if (_zoomResetTween is not null && _zoomResetTween.IsRunning())
        {
            _currentFov = CamNode.Fov;
            return;
        }

        bool fovChanged = false;
        if (!Mathf.IsEqualApprox(_currentFov, _targetFov))
        {
            float alpha = Mathf.Clamp((_config.ZoomSmoothness * ZoomDeltaSmoothing) * delta, 0.0f, 1.0f);
            _currentFov = Mathf.Lerp(_currentFov, _targetFov, alpha);
            fovChanged = true;
        }

        if (fovChanged || punchActive)
        {
            CamNode.Fov = Mathf.Clamp(_currentFov + punchOffset, 10.0f, 120.0f);
        }
    }
}

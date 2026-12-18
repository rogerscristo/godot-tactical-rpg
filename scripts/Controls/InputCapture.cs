using Godot;
using GodotTacticalRpg.Core;

namespace GodotTacticalRpg.Controls;

/// <summary>
/// Captures mouse, keyboard, and gamepad input for camera control and performs 3D pointer raycasting.
/// </summary>
[GlobalClass]
public partial class InputCapture : Node3D
{
    private const string DefaultConfigPath = "res://data/models/view/control/input/capture/capture.tres";
    private const float FreeLookRotSpeedDivider = 0.25f;

    private static readonly StringName[] CameraPanKeys =
    [
        "camera_left",
        "camera_right",
        "camera_forward",
        "camera_backwards"
    ];

    [Export]
    public InputCaptureResource? Config { get; set; }

    private TacticsSession? _session;
    private MeshInstance3D? _debugRayMesh;

    public override void _Ready()
    {
        if (Config is null && ResourceLoader.Exists(DefaultConfigPath))
        {
            Config = ResourceLoader.Load<Resource>(DefaultConfigPath) as InputCaptureResource;
        }

        Config ??= new InputCaptureResource();

        if (_session is not null)
        {
            _session.InputConfig = Config;
        }
    }

    public void BindSession(TacticsSession session)
    {
        _session = session;
        if (Config is not null)
        {
            _session.InputConfig = Config;
        }
    }

    public override void _ExitTree()
    {
        _session = null;
    }

    public override void _Input(InputEvent @event)
    {
        if (_session is null)
        {
            return;
        }

        switch (@event)
        {
            case InputEventMouseButton mouseButton:
                HandleMouseButton(mouseButton);
                break;

            case InputEventMouseMotion mouseMotion:
                HandleMouseMotion(mouseMotion);
                break;

            case InputEventKey keyEvent:
                HandleKey(keyEvent);
                break;

            case InputEventJoypadMotion joyMotion:
                HandleJoypadMotion(joyMotion);
                break;
        }
    }

    public override void _Process(double delta)
    {
        if (!DebugLog.VisualDebug)
        {
            return;
        }

        ProjectMousePosition(1, _session?.IsJoystick ?? false);
    }

    public CollisionObject3D? ProjectMousePosition(uint collisionMask, bool isJoystick)
    {
        Viewport? viewport = GetViewport();
        Camera3D? camera = viewport?.GetCamera3D();
        PhysicsDirectSpaceState3D? spaceState = GetWorld3D()?.DirectSpaceState;

        if (viewport is null || camera is null || spaceState is null)
        {
            return null;
        }

        Vector2 mousePos = viewport.GetMousePosition();

        Vector2 pointerOrigin = isJoystick
            ? viewport.GetVisibleRect().Size * 0.5f
            : mousePos;

        float rayLength = Config?.RayLength ?? 10_000.0f;
        Vector3 from = camera.ProjectRayOrigin(pointerOrigin);
        Vector3 to = from + camera.ProjectRayNormal(pointerOrigin) * rayLength;

        if (DebugLog.VisualDebug)
        {
            DrawDebugRay(from, to);
        }

        PhysicsRayQueryParameters3D query = PhysicsRayQueryParameters3D.Create(from, to, collisionMask);
        Godot.Collections.Dictionary result = spaceState.IntersectRay(query);

        if (result.TryGetValue("collider", out Variant collider))
        {
            return collider.As<CollisionObject3D>();
        }

        return null;
    }

    private void HandleMouseButton(InputEventMouseButton mouseButton)
    {
        if (_session is null)
        {
            return;
        }

        if (mouseButton.Pressed)
        {
            if (mouseButton.IsAction("camera_free_look"))
            {
                _session.FreeLookPressed = true;
                if (!_session.IsCameraRotating)
                {
                    _session.IsCameraFreeLook = true;
                }
            }

            if (mouseButton.ButtonIndex == MouseButton.WheelUp)
            {
                _session.Camera?.ZoomCamera(-_session.ZoomSpeed);
            }
            else if (mouseButton.ButtonIndex == MouseButton.WheelDown)
            {
                _session.Camera?.ZoomCamera(_session.ZoomSpeed);
            }
        }
        else if (mouseButton.IsActionReleased("camera_free_look"))
        {
            _session.FreeLookPressed = false;
        }
    }

    private void HandleMouseMotion(InputEventMouseMotion mouseMotion)
    {
        if (_session is null)
        {
            return;
        }

        _session.HasPointerMoved = true;

        if (!_session.IsCameraFreeLook)
        {
            return;
        }

        float sensitivity = Config?.MouseSensitivity ?? 1.0f;
        float rotFactor = FreeLookRotSpeedDivider * _session.RotationSpeed * sensitivity;
        _session.TwistInput += -mouseMotion.Relative.X * rotFactor;
        _session.PitchInput += -mouseMotion.Relative.Y * rotFactor;
    }

    private void HandleKey(InputEventKey keyEvent)
    {
        if (_session is null)
        {
            return;
        }

        if (keyEvent.Pressed)
        {
            if (keyEvent.IsActionPressed("camera_rotate_left"))
            {
                if (!_session.IsCameraFreeLook)
                {
                    _session.AddHorizontalRotation(-90.0f);
                    _session.IsCameraRotating = true;
                }

                return;
            }

            if (keyEvent.IsActionPressed("camera_rotate_right"))
            {
                if (!_session.IsCameraFreeLook)
                {
                    _session.AddHorizontalRotation(90.0f);
                    _session.IsCameraRotating = true;
                }

                return;
            }

            foreach (StringName action in CameraPanKeys)
            {
                if (keyEvent.IsAction(action))
                {
                    UpdateCameraPanDirection();
                    return;
                }
            }
        }
        else
        {
            foreach (StringName action in CameraPanKeys)
            {
                if (keyEvent.IsActionReleased(action))
                {
                    UpdateCameraPanDirection();
                    return;
                }
            }
        }
    }

    private void HandleJoypadMotion(InputEventJoypadMotion joyMotion)
    {
        if (_session is null)
        {
            return;
        }

        float deadzone = Config?.ControllerDeadzone ?? 0.05f;
        int device = joyMotion.Device;

        if (joyMotion.Axis is JoyAxis.LeftX or JoyAxis.LeftY)
        {
            Vector2 leftStick = new(
                Input.GetJoyAxis(device, JoyAxis.LeftX),
                Input.GetJoyAxis(device, JoyAxis.LeftY));

            _session.CamDirection = leftStick.Length() > deadzone ? leftStick : Vector2.Zero;
        }

        if (joyMotion.Axis is JoyAxis.RightX or JoyAxis.RightY)
        {
            float rx = Input.GetJoyAxis(device, JoyAxis.RightX);
            float ry = Input.GetJoyAxis(device, JoyAxis.RightY);

            _session.RightStick = new Vector2(
                Mathf.Abs(rx) > deadzone ? rx : 0.0f,
                Mathf.Abs(ry) > deadzone ? ry : 0.0f);
        }
    }

    private void UpdateCameraPanDirection()
    {
        if (_session is null)
        {
            return;
        }

        _session.CamDirection = Input.GetVector(
            "camera_left",
            "camera_right",
            "camera_forward",
            "camera_backwards");
    }

    private MeshInstance3D EnsureDebugRayMesh()
    {
        if (_debugRayMesh is not null && GodotObject.IsInstanceValid(_debugRayMesh))
        {
            return _debugRayMesh;
        }

        var meshInstance = new MeshInstance3D
        {
            Mesh = new ImmediateMesh(),
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = Colors.Yellow,
                VertexColorUseAsAlbedo = true
            }
        };

        AddChild(meshInstance);
        _debugRayMesh = meshInstance;
        return _debugRayMesh;
    }

    private void DrawDebugRay(Vector3 from, Vector3 to)
    {
        MeshInstance3D debugRay = EnsureDebugRayMesh();
        if (debugRay.Mesh is not ImmediateMesh immediateMesh)
        {
            return;
        }

        immediateMesh.ClearSurfaces();
        immediateMesh.SurfaceBegin(Mesh.PrimitiveType.Lines);
        immediateMesh.SurfaceAddVertex(ToLocal(from));
        immediateMesh.SurfaceAddVertex(ToLocal(to));
        immediateMesh.SurfaceEnd();
    }
}

using Godot;

namespace GodotTacticalRpg.Controls;

/// <summary>
/// Pure data resource storing input sensitivity, deadzone, raycast, and camera control defaults.
/// </summary>
[GlobalClass]
public partial class InputCaptureResource : Resource
{
    [Export]
    public float MouseSensitivity { get; set; } = 1.0f;

    [Export]
    public float ControllerDeadzone { get; set; } = 0.05f;

    [Export]
    public float RightStickSensitivity { get; set; } = 1.0f;

    [Export]
    public float RayLength { get; set; } = 10_000.0f;

    [Export]
    public float CameraMoveSpeed { get; set; } = 10.0f;

    [Export]
    public float CameraRotateSpeed { get; set; } = 5.0f;

    [Export]
    public float CameraZoomSpeed { get; set; } = 0.1f;
}

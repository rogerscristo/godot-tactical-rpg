using Godot;

namespace GodotTacticalRpg.Camera;

/// <summary>
/// Pure data resource configuring tactical camera movement, zoom, panning, and rotation parameters.
/// </summary>
[GlobalClass]
public partial class TacticsCameraResource : Resource
{
    [ExportCategory("Movement")]
    [Export(PropertyHint.Range, "1,100")]
    public int MoveSpeed { get; set; } = 10;

    [Export(PropertyHint.Range, "1,100")]
    public int RotationSpeed { get; set; } = 10;

    [Export(PropertyHint.Range, "0.01,1")]
    public float Smoothing { get; set; } = 0.1f;

    [ExportCategory("Zoom")]
    [Export(PropertyHint.Range, "0.01,50")]
    public float ZoomSpeed { get; set; } = 10.0f;

    [Export(PropertyHint.Range, "0.01,1")]
    public float ZoomSmoothness { get; set; } = 0.65f;

    [Export(PropertyHint.Range, "0.01,2")]
    public float ZoomDuration { get; set; } = 0.5f;

    [Export(PropertyHint.Range, "0.1,50")]
    public float MinZoom { get; set; } = 10.0f;

    [Export(PropertyHint.Range, "10,100")]
    public float MaxZoom { get; set; } = 65.0f;

    [ExportCategory("Panning")]
    [Export]
    public float BoundaryRadius { get; set; } = 15.0f;

    [Export(PropertyHint.Range, "1,50")]
    public float BorderPanPxThreshold { get; set; } = 1.0f;

    [Export(PropertyHint.Range, "0.01,1")]
    public float MousePanSpeed { get; set; } = 0.5f;

    [Export(PropertyHint.Range, "0.01,1")]
    public float JoyPanSpeed { get; set; } = 0.1f;

    [ExportCategory("Rotation")]
    [Export(PropertyHint.Range, "0.1,10")]
    public float QuadSnapDuration { get; set; } = 0.2f;

    [Export]
    public int VerticalRot { get; set; } = -30;

    [Export]
    public int HorizontalRot { get; set; } = -45;

    [Export]
    public int ZRot { get; set; } = 0;
}

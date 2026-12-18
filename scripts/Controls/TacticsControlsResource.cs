using Godot;

namespace GodotTacticalRpg.Controls;

/// <summary>
/// Pure data resource storing default tactical control mode and hint visibility settings.
/// </summary>
[GlobalClass]
public partial class TacticsControlsResource : Resource
{
    [Export]
    public bool IsJoystick { get; set; }

    [Export]
    public bool InputHintsFolded { get; set; } = true;
}

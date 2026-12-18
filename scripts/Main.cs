using Godot;
using GodotTacticalRpg.Camera;
using GodotTacticalRpg.Combat;
using GodotTacticalRpg.Controls;
using GodotTacticalRpg.Core;

namespace GodotTacticalRpg;

/// <summary>
/// Root scene controller that owns the shared <see cref="TacticsSession"/>,
/// binds persistent camera/control rigs, and loads or unloads tactical levels.
/// </summary>
[GlobalClass]
public partial class Main : Node
{
    private TacticsLevel? _levelInstance;
    private Node3D _world = null!;
    private Control _mapSelector = null!;
    private Button _demoMapButton = null!;

    public TacticsSession Session { get; } = new();

    public override void _Ready()
    {
        _world = GetNode<Node3D>("World");
        _mapSelector = GetNode<Control>("UI/MapSelector");
        _demoMapButton = GetNode<Button>("UI/MapSelector/LoadMap0");

        TacticsCamera camera = GetNode<TacticsCamera>("Camera/TacticsCamera");
        TacticsControls controls = GetNode<TacticsControls>("TacticsControls");

        camera.BindSession(Session);
        controls.BindSession(Session);

        _demoMapButton.GrabFocus();
    }

    public void OnLoadMap0Pressed()
    {
        LoadLevel("test");
    }

    public void UnloadLevel()
    {
        Session.UnbindLevel();

        if (_levelInstance is not null && GodotObject.IsInstanceValid(_levelInstance))
        {
            _levelInstance.GetParent()?.RemoveChild(_levelInstance);
            _levelInstance.QueueFree();
        }

        _levelInstance = null;
    }

    public void LoadLevel(string levelName)
    {
        UnloadLevel();

        string levelPath = $"res://assets/maps/level/{levelName}_level.tscn";
        PackedScene? levelScene = GD.Load<PackedScene>(levelPath);
        if (levelScene is null)
        {
            GD.PushError($"Failed to load level scene at '{levelPath}'.");
            return;
        }

        TacticsLevel level = levelScene.Instantiate<TacticsLevel>();
        level.BindSession(Session);
        _levelInstance = level;

        _world.AddChild(level);
        _mapSelector.Visible = false;
    }
}

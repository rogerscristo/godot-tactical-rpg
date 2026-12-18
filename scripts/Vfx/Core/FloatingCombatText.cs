using Godot;

namespace GodotTacticalRpg.Vfx;

/// <summary>
/// Self-cleaning 3D floating combat text with pop-in bounce, brief hold, and upward fade.
/// </summary>
[GlobalClass]
public partial class FloatingCombatText : Node3D
{
    private const float TotalDuration = 1.15f;
    private const float PopDuration = 0.22f;
    private const float FadeStart = 0.65f;

    private Label3D? _label;
    private Vector3 _origin;
    private Color _baseColor = Colors.White;
    private Color _baseOutlineColor = new(0.05f, 0.04f, 0.08f, 0.96f);
    private float _baseScale = 1.0f;
    private float _elapsed;

    /// <summary>
    /// Creates a configured <see cref="FloatingCombatText"/> positioned at <paramref name="worldPos"/>.
    /// </summary>
    public static FloatingCombatText Create(Vector3 worldPos, string text, Color color, float scale = 1.0f)
    {
        FloatingCombatText instance = new()
        {
            Position = worldPos
        };
        instance.Configure(worldPos, text, color, scale);
        return instance;
    }

    /// <summary>
    /// Configures the label text, color, and animation scale.
    /// </summary>
    public void Configure(Vector3 origin, string text, Color color, float scale = 1.0f)
    {
        _origin = origin;
        _baseColor = color;
        _baseScale = Mathf.Max(0.25f, scale);
        _elapsed = 0.0f;

        if (_label is not null && IsInstanceValid(_label))
        {
            _label.QueueFree();
        }

        _label = new Label3D
        {
            Text = text,
            Modulate = _baseColor,
            OutlineModulate = _baseOutlineColor,
            OutlineSize = 14,
            FontSize = 48,
            PixelSize = 0.0085f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            RenderPriority = 12,
            OutlineRenderPriority = 11,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };

        AddChild(_label);
        Position = _origin;
        Scale = Vector3.One * (0.45f * _baseScale);
    }

    public override void _Process(double delta)
    {
        if (_label is null || !IsInstanceValid(_label))
        {
            QueueFree();
            return;
        }

        _elapsed += (float)delta;
        if (_elapsed >= TotalDuration)
        {
            QueueFree();
            return;
        }

        float popT = VfxKit.Clamp01(_elapsed / PopDuration);
        float popScale = _elapsed < PopDuration
            ? Mathf.Lerp(0.45f, 1.0f, VfxKit.EaseOutBack(popT))
            : 1.0f;

        float risePop = 0.36f * VfxKit.EaseOutCubic(popT);
        float riseDrift = _elapsed > PopDuration
            ? 0.62f * VfxKit.EaseOutQuad((_elapsed - PopDuration) / (TotalDuration - PopDuration))
            : 0.0f;

        Position = _origin + Vector3.Up * ((risePop + riseDrift) * _baseScale);
        Scale = Vector3.One * (popScale * _baseScale);

        float alpha = 1.0f - VfxKit.SmoothStep(FadeStart, TotalDuration, _elapsed);
        _label.Modulate = new Color(_baseColor.R, _baseColor.G, _baseColor.B, _baseColor.A * alpha);
        _label.OutlineModulate = new Color(
            _baseOutlineColor.R,
            _baseOutlineColor.G,
            _baseOutlineColor.B,
            _baseOutlineColor.A * alpha);
    }
}

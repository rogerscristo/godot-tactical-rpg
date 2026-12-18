using System;
using Godot;

namespace GodotTacticalRpg.Core;

/// <summary>
/// Central configuration constants and lazily-created tile overlay materials.
/// </summary>
public static class TacticsConfig
{
    public const float BaseWalkSpeed = 8.0f;
    public const int AnimationFrames = 1;
    public const float MinHeightToJump = 1.0f;
    public const float GravityStrength = 6.0f;
    public const float MinTimeForAttack = 1.0f;
    public const float DefaultCameraFov = 30.0f;

    private static readonly Lazy<StandardMaterial3D> HoverMaterialLazy =
        new(() => CreateMaterial("FFFFFF3F"));

    private static readonly Lazy<StandardMaterial3D> ReachableMaterialLazy =
        new(() => CreateMaterial("008fdbBF"));

    private static readonly Lazy<StandardMaterial3D> ReachableHoverMaterialLazy =
        new(() => CreateMaterial("0aa9ffBF"));

    private static readonly Lazy<StandardMaterial3D> AttackableMaterialLazy =
        new(() => CreateMaterial("d10000BF"));

    private static readonly Lazy<StandardMaterial3D> HoverAttackableMaterialLazy =
        new(() => CreateMaterial("ff4242BF"));

    private static readonly Lazy<StandardMaterial3D> SpellRangeMaterialLazy =
        new(() => CreateMaterial("7a3cffB0"));

    private static readonly Lazy<StandardMaterial3D> SpellAoEMaterialLazy =
        new(() => CreateMaterial("ffb800D0"));

    private static readonly Lazy<StandardMaterial3D> HealRangeMaterialLazy =
        new(() => CreateMaterial("22cc88B0"));

    private static readonly Lazy<StandardMaterial3D> HealAoEMaterialLazy =
        new(() => CreateMaterial("55ffaaD0"));

    public static StandardMaterial3D HoverMaterial => HoverMaterialLazy.Value;
    public static StandardMaterial3D ReachableMaterial => ReachableMaterialLazy.Value;
    public static StandardMaterial3D ReachableHoverMaterial => ReachableHoverMaterialLazy.Value;
    public static StandardMaterial3D AttackableMaterial => AttackableMaterialLazy.Value;
    public static StandardMaterial3D HoverAttackableMaterial => HoverAttackableMaterialLazy.Value;
    public static StandardMaterial3D SpellRangeMaterial => SpellRangeMaterialLazy.Value;
    public static StandardMaterial3D SpellAoEMaterial => SpellAoEMaterialLazy.Value;
    public static StandardMaterial3D HealRangeMaterial => HealRangeMaterialLazy.Value;
    public static StandardMaterial3D HealAoEMaterial => HealAoEMaterialLazy.Value;

    public static StandardMaterial3D CreateMaterial(
        string colorHex,
        Texture2D? texture = null,
        BaseMaterial3D.ShadingModeEnum shadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel)
    {
        return new StandardMaterial3D
        {
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = new Color(colorHex),
            AlbedoTexture = texture,
            ShadingMode = shadingMode
        };
    }
}

using Godot;

namespace GodotTacticalRpg.Vfx;

/// <summary>
/// Elemental and magical visual themes for spell and status VFX.
/// </summary>
public enum VfxTheme
{
    Fire,
    Ice,
    Lightning,
    Earth,
    Wind,
    Water,
    Holy,
    Healing,
    Shadow,
    Arcane,
    Time,
    Cosmic,
    Poison,
    Spirit
}

/// <summary>
/// High-contrast 3-value palette plus dark accent and point-light tint for procedural VFX.
/// </summary>
public readonly record struct VfxPalette(
    Color Core,
    Color Primary,
    Color Secondary,
    Color DarkAccent,
    Color LightColor);

/// <summary>
/// Curated palettes tuned to pop against sunlit stone and grass tactical arenas.
/// </summary>
public static class VfxPalettes
{
    private static readonly VfxPalette FirePalette = new(
        Core: new Color(1.00f, 0.96f, 0.78f, 1.0f),
        Primary: new Color(1.00f, 0.44f, 0.08f, 1.0f),
        Secondary: new Color(0.88f, 0.12f, 0.05f, 1.0f),
        DarkAccent: new Color(0.22f, 0.04f, 0.03f, 1.0f),
        LightColor: new Color(1.00f, 0.56f, 0.18f, 1.0f));

    private static readonly VfxPalette IcePalette = new(
        Core: new Color(0.95f, 0.99f, 1.00f, 1.0f),
        Primary: new Color(0.38f, 0.88f, 1.00f, 1.0f),
        Secondary: new Color(0.10f, 0.46f, 0.94f, 1.0f),
        DarkAccent: new Color(0.04f, 0.14f, 0.34f, 1.0f),
        LightColor: new Color(0.54f, 0.92f, 1.00f, 1.0f));

    private static readonly VfxPalette LightningPalette = new(
        Core: new Color(1.00f, 0.99f, 0.88f, 1.0f),
        Primary: new Color(0.98f, 0.88f, 0.22f, 1.0f),
        Secondary: new Color(0.30f, 0.74f, 1.00f, 1.0f),
        DarkAccent: new Color(0.10f, 0.12f, 0.32f, 1.0f),
        LightColor: new Color(0.86f, 0.94f, 1.00f, 1.0f));

    private static readonly VfxPalette EarthPalette = new(
        Core: new Color(1.00f, 0.88f, 0.58f, 1.0f),
        Primary: new Color(0.84f, 0.54f, 0.20f, 1.0f),
        Secondary: new Color(0.46f, 0.30f, 0.14f, 1.0f),
        DarkAccent: new Color(0.16f, 0.11f, 0.08f, 1.0f),
        LightColor: new Color(0.96f, 0.68f, 0.28f, 1.0f));

    private static readonly VfxPalette WindPalette = new(
        Core: new Color(0.94f, 1.00f, 0.96f, 1.0f),
        Primary: new Color(0.42f, 0.96f, 0.78f, 1.0f),
        Secondary: new Color(0.14f, 0.68f, 0.58f, 1.0f),
        DarkAccent: new Color(0.05f, 0.22f, 0.20f, 1.0f),
        LightColor: new Color(0.62f, 1.00f, 0.86f, 1.0f));

    private static readonly VfxPalette WaterPalette = new(
        Core: new Color(0.92f, 0.99f, 1.00f, 1.0f),
        Primary: new Color(0.16f, 0.76f, 0.98f, 1.0f),
        Secondary: new Color(0.06f, 0.36f, 0.78f, 1.0f),
        DarkAccent: new Color(0.03f, 0.11f, 0.28f, 1.0f),
        LightColor: new Color(0.36f, 0.84f, 1.00f, 1.0f));

    private static readonly VfxPalette HolyPalette = new(
        Core: new Color(1.00f, 0.99f, 0.90f, 1.0f),
        Primary: new Color(1.00f, 0.84f, 0.26f, 1.0f),
        Secondary: new Color(0.94f, 0.60f, 0.14f, 1.0f),
        DarkAccent: new Color(0.32f, 0.18f, 0.04f, 1.0f),
        LightColor: new Color(1.00f, 0.92f, 0.58f, 1.0f));

    private static readonly VfxPalette HealingPalette = new(
        Core: new Color(0.96f, 1.00f, 0.92f, 1.0f),
        Primary: new Color(0.32f, 0.96f, 0.48f, 1.0f),
        Secondary: new Color(0.10f, 0.72f, 0.46f, 1.0f),
        DarkAccent: new Color(0.04f, 0.24f, 0.14f, 1.0f),
        LightColor: new Color(0.54f, 1.00f, 0.66f, 1.0f));

    private static readonly VfxPalette ShadowPalette = new(
        Core: new Color(0.96f, 0.74f, 1.00f, 1.0f),
        Primary: new Color(0.56f, 0.18f, 0.88f, 1.0f),
        Secondary: new Color(0.28f, 0.06f, 0.48f, 1.0f),
        DarkAccent: new Color(0.06f, 0.02f, 0.10f, 1.0f),
        LightColor: new Color(0.70f, 0.34f, 1.00f, 1.0f));

    private static readonly VfxPalette ArcanePalette = new(
        Core: new Color(0.98f, 0.92f, 1.00f, 1.0f),
        Primary: new Color(0.46f, 0.60f, 1.00f, 1.0f),
        Secondary: new Color(0.76f, 0.24f, 0.96f, 1.0f),
        DarkAccent: new Color(0.10f, 0.08f, 0.28f, 1.0f),
        LightColor: new Color(0.68f, 0.72f, 1.00f, 1.0f));

    private static readonly VfxPalette TimePalette = new(
        Core: new Color(1.00f, 0.96f, 0.84f, 1.0f),
        Primary: new Color(0.96f, 0.76f, 0.24f, 1.0f),
        Secondary: new Color(0.24f, 0.82f, 0.92f, 1.0f),
        DarkAccent: new Color(0.12f, 0.14f, 0.22f, 1.0f),
        LightColor: new Color(0.86f, 0.92f, 0.98f, 1.0f));

    private static readonly VfxPalette CosmicPalette = new(
        Core: new Color(1.00f, 0.95f, 0.98f, 1.0f),
        Primary: new Color(0.98f, 0.32f, 0.76f, 1.0f),
        Secondary: new Color(0.26f, 0.38f, 0.98f, 1.0f),
        DarkAccent: new Color(0.06f, 0.04f, 0.18f, 1.0f),
        LightColor: new Color(0.86f, 0.56f, 1.00f, 1.0f));

    private static readonly VfxPalette PoisonPalette = new(
        Core: new Color(0.94f, 1.00f, 0.74f, 1.0f),
        Primary: new Color(0.56f, 0.96f, 0.16f, 1.0f),
        Secondary: new Color(0.42f, 0.18f, 0.64f, 1.0f),
        DarkAccent: new Color(0.10f, 0.18f, 0.06f, 1.0f),
        LightColor: new Color(0.68f, 1.00f, 0.28f, 1.0f));

    private static readonly VfxPalette SpiritPalette = new(
        Core: new Color(0.94f, 1.00f, 1.00f, 1.0f),
        Primary: new Color(0.32f, 0.94f, 0.90f, 1.0f),
        Secondary: new Color(0.38f, 0.58f, 0.98f, 1.0f),
        DarkAccent: new Color(0.06f, 0.16f, 0.24f, 1.0f),
        LightColor: new Color(0.56f, 0.98f, 0.96f, 1.0f));

    /// <summary>
    /// Returns the <see cref="VfxPalette"/> matching <paramref name="theme"/>.
    /// </summary>
    public static VfxPalette Get(VfxTheme theme) => theme switch
    {
        VfxTheme.Fire => FirePalette,
        VfxTheme.Ice => IcePalette,
        VfxTheme.Lightning => LightningPalette,
        VfxTheme.Earth => EarthPalette,
        VfxTheme.Wind => WindPalette,
        VfxTheme.Water => WaterPalette,
        VfxTheme.Holy => HolyPalette,
        VfxTheme.Healing => HealingPalette,
        VfxTheme.Shadow => ShadowPalette,
        VfxTheme.Arcane => ArcanePalette,
        VfxTheme.Time => TimePalette,
        VfxTheme.Cosmic => CosmicPalette,
        VfxTheme.Poison => PoisonPalette,
        VfxTheme.Spirit => SpiritPalette,
        _ => ArcanePalette
    };
}

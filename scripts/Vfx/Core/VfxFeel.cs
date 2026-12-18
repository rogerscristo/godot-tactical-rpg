using System;

namespace GodotTacticalRpg.Vfx;

/// <summary>
/// Decoupled camera-shake and FOV-punch dispatcher for spell and combat impact beats.
/// </summary>
public sealed class VfxFeel
{
    /// <summary>
    /// Callback receiving (intensity, durationSeconds) for camera shake.
    /// </summary>
    public Action<float, float>? ShakeHandler { get; set; }

    /// <summary>
    /// Callback receiving (deltaFovDegrees, durationSeconds) for camera FOV punch.
    /// </summary>
    public Action<float, float>? FovPunchHandler { get; set; }

    /// <summary>
    /// Triggers a camera shake impulse.
    /// </summary>
    public void Shake(float intensity, float duration = 0.25f)
    {
        if (intensity <= 0.0f || duration <= 0.0f)
        {
            return;
        }

        ShakeHandler?.Invoke(intensity, duration);
    }

    /// <summary>
    /// Triggers a transient camera FOV punch.
    /// </summary>
    public void FovPunch(float deltaFov, float duration = 0.22f)
    {
        if (MathF.Abs(deltaFov) <= 0.001f || duration <= 0.0f)
        {
            return;
        }

        FovPunchHandler?.Invoke(deltaFov, duration);
    }

    /// <summary>
    /// Triggers a synchronized impact shake and FOV punch.
    /// </summary>
    public void Impact(float shakeIntensity = 0.28f, float shakeDuration = 0.25f, float fovPunch = -1.6f)
    {
        Shake(shakeIntensity, shakeDuration);
        FovPunch(fovPunch, MathfMax(0.18f, shakeDuration * 0.88f));
    }

    private static float MathfMax(float a, float b) => a > b ? a : b;
}

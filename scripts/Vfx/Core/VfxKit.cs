using System;
using Godot;

namespace GodotTacticalRpg.Vfx;

/// <summary>
/// Deterministic beat-clock, easing, hash, and spline helpers for procedural spell VFX.
/// </summary>
public static class VfxKit
{
    /// <summary>
    /// Clamps <paramref name="x"/> to the [0, 1] range.
    /// </summary>
    public static float Clamp01(float x) => Mathf.Clamp(x, 0.0f, 1.0f);

    /// <summary>
    /// Envelope with a quick rise over <paramref name="rise"/> seconds and exponential decay over <paramref name="decay"/> seconds.
    /// </summary>
    public static float Bell(float age, float rise, float decay)
    {
        if (age <= 0.0f)
        {
            return 0.0f;
        }

        float riseFactor = rise > 0.0001f ? Clamp01(age / rise) : 1.0f;
        float tailAge = Mathf.Max(0.0f, age - Mathf.Max(0.0f, rise));
        float decayFactor = decay > 0.0001f ? Mathf.Exp(-tailAge / decay) : (tailAge <= 0.0f ? 1.0f : 0.0f);
        return riseFactor * decayFactor;
    }

    /// <summary>
    /// Returns 1 between <paramref name="t0"/> and <paramref name="t1"/> with smooth fade-in/out ends.
    /// </summary>
    public static float Span(float t, float t0, float t1, float soft = 0.15f)
    {
        if (t1 <= t0)
        {
            return 0.0f;
        }

        float halfLen = (t1 - t0) * 0.5f;
        float s = Mathf.Clamp(soft, 0.0001f, halfLen);
        float enter = SmoothStep(t0, t0 + s, t);
        float exit = 1.0f - SmoothStep(t1 - s, t1, t);
        return Clamp01(enter * exit);
    }

    /// <summary>
    /// Standard cubic Hermite smoothstep between <paramref name="edge0"/> and <paramref name="edge1"/>.
    /// </summary>
    public static float SmoothStep(float edge0, float edge1, float x)
    {
        float span = edge1 - edge0;
        if (Mathf.Abs(span) < 1e-6f)
        {
            return x >= edge0 ? 1.0f : 0.0f;
        }

        float t = Clamp01((x - edge0) / span);
        return t * t * (3.0f - 2.0f * t);
    }

    /// <summary>
    /// Cubic ease-out curve.
    /// </summary>
    public static float EaseOutCubic(float t)
    {
        float inv = 1.0f - Clamp01(t);
        return 1.0f - (inv * inv * inv);
    }

    /// <summary>
    /// Cubic ease-in curve.
    /// </summary>
    public static float EaseInCubic(float t)
    {
        float u = Clamp01(t);
        return u * u * u;
    }

    /// <summary>
    /// Overshooting ease-out curve.
    /// </summary>
    public static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1.0f;
        float u = Clamp01(t) - 1.0f;
        return 1.0f + (c3 * u * u * u) + (c1 * u * u);
    }

    /// <summary>
    /// Exponential ease-in curve.
    /// </summary>
    public static float EaseInExpo(float t)
    {
        float u = Clamp01(t);
        return u <= 0.0f ? 0.0f : Mathf.Pow(2.0f, 10.0f * u - 10.0f);
    }

    /// <summary>
    /// Quadratic ease-in curve.
    /// </summary>
    public static float EaseInQuad(float t)
    {
        float u = Clamp01(t);
        return u * u;
    }

    /// <summary>
    /// Quadratic ease-out curve.
    /// </summary>
    public static float EaseOutQuad(float t)
    {
        float inv = 1.0f - Clamp01(t);
        return 1.0f - (inv * inv);
    }

    /// <summary>
    /// Sinusoidal ease-in-out curve.
    /// </summary>
    public static float EaseInOutSine(float t)
    {
        float u = Clamp01(t);
        return -(Mathf.Cos(Mathf.Pi * u) - 1.0f) * 0.5f;
    }

    /// <summary>
    /// Deterministic pseudo-random hash in the [0, 1) range.
    /// </summary>
    public static float Hash(int a, int b = 0, int c = 0)
    {
        unchecked
        {
            uint h = (uint)a * 0x9E3779B1u;
            h ^= (uint)b * 0x85EBCA77u;
            h = (h << 13) | (h >> 19);
            h += (uint)c * 0xC2B2AE3Du;
            h ^= h >> 16;
            h *= 0x7FEB352Du;
            h ^= h >> 15;
            h *= 0x846CA68Bu;
            h ^= h >> 16;
            return (h & 0x00FFFFFFu) / 16777216.0f;
        }
    }

    /// <summary>
    /// Non-repeating deterministic flicker in [0, 1] at <paramref name="rate"/> Hz.
    /// </summary>
    public static float Flicker(float t, float rate = 17.0f)
    {
        float phase = t * Mathf.Max(0.01f, rate);
        int idx = Mathf.FloorToInt(phase);
        float frac = phase - idx;
        float smooth = frac * frac * (3.0f - 2.0f * frac);

        float a = Hash(idx, 13, 37);
        float b = Hash(idx + 1, 13, 37);
        float harmonic = 0.5f + 0.5f * Mathf.Sin(phase * 2.13f + Hash(idx, 7, 19) * Mathf.Tau);
        return Clamp01(Mathf.Lerp(a, b, smooth) * 0.72f + harmonic * 0.28f);
    }

    /// <summary>
    /// Evaluates a quadratic Bezier curve at parameter <paramref name="t"/>.
    /// </summary>
    public static Vector3 BezierQuad(Vector3 p0, Vector3 p1, Vector3 p2, float t)
    {
        float u = Clamp01(t);
        float inv = 1.0f - u;
        return (inv * inv * p0) + (2.0f * inv * u * p1) + (u * u * p2);
    }

    /// <summary>
    /// Evaluates a cubic Bezier curve at parameter <paramref name="t"/>.
    /// </summary>
    public static Vector3 BezierCubic(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float u = Clamp01(t);
        float inv = 1.0f - u;
        float inv2 = inv * inv;
        float u2 = u * u;
        return (inv2 * inv * p0)
            + (3.0f * inv2 * u * p1)
            + (3.0f * inv * u2 * p2)
            + (u2 * u * p3);
    }

    /// <summary>
    /// Evaluates a parabolic arc from <paramref name="start"/> to <paramref name="end"/> peaking at <paramref name="arcHeight"/>.
    /// </summary>
    public static Vector3 ArcPoint(Vector3 start, Vector3 end, float arcHeight, float t)
    {
        float u = Clamp01(t);
        Vector3 linear = start.Lerp(end, u);
        float lift = 4.0f * u * (1.0f - u) * arcHeight;
        return linear + Vector3.Up * lift;
    }

    /// <summary>
    /// Returns a unit horizontal vector perpendicular to <paramref name="dir"/>, falling back to <see cref="Vector3.Right"/>.
    /// </summary>
    public static Vector3 HorizontalPerpendicular(Vector3 dir)
    {
        Vector3 flat = new(dir.X, 0.0f, dir.Z);
        if (flat.LengthSquared() < 1e-6f)
        {
            return Vector3.Right;
        }

        return new Vector3(-flat.Z, 0.0f, flat.X).Normalized();
    }
}

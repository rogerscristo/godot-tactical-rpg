using System;
using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Vfx.Spells;

/// <summary>
/// Deterministic 24 Hz jagged polyline generator and ribbon/ring styling helpers for Lightning spell VFX.
/// </summary>
internal static class LightningBoltBuilder
{
    public const float BoltFrameRate = 24.0f;

    /// <summary>
    /// Quantizes continuous time <paramref name="t"/> into discrete frames at <paramref name="fps"/> Hz.
    /// </summary>
    public static int QuantizeFrame(float t, float fps = BoltFrameRate)
    {
        return Mathf.FloorToInt(Mathf.Max(0.0f, t) * fps);
    }

    /// <summary>
    /// Fills <paramref name="buffer"/> with deterministic midpoint-displaced jagged lightning points
    /// between <paramref name="start"/> and <paramref name="end"/> with zero endpoint drift.
    /// </summary>
    public static void FillBoltPoints(
        Span<Vector3> buffer,
        Vector3 start,
        Vector3 end,
        float jaggedness,
        int frame,
        int seed)
    {
        int count = buffer.Length;
        if (count == 0)
        {
            return;
        }

        buffer[0] = start;
        if (count == 1)
        {
            return;
        }

        buffer[count - 1] = end;
        if (count == 2)
        {
            return;
        }

        Vector3 delta = end - start;
        float lenSq = delta.LengthSquared();
        if (lenSq < 1e-6f)
        {
            for (int i = 1; i < count - 1; i++)
            {
                buffer[i] = start;
            }

            return;
        }

        Vector3 dir = delta / Mathf.Sqrt(lenSq);
        Vector3 upRef = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.92f ? Vector3.Right : Vector3.Up;
        Vector3 perpA = dir.Cross(upRef).Normalized();
        Vector3 perpB = dir.Cross(perpA).Normalized();

        Subdivide(buffer, 0, count - 1, jaggedness, perpA, perpB, frame, seed);
    }

    /// <summary>
    /// Fills <paramref name="buffer"/> with a helical jagged lightning bolt spiralling around the vertical
    /// axis from <paramref name="start"/> to <paramref name="end"/>.
    /// </summary>
    public static void FillSpiralBoltPoints(
        Span<Vector3> buffer,
        Vector3 start,
        Vector3 end,
        float radius,
        float turns,
        float angleOffset,
        float jaggedness,
        int frame,
        int seed)
    {
        int count = buffer.Length;
        if (count < 2)
        {
            return;
        }

        for (int i = 0; i < count; i++)
        {
            float u = i / (float)(count - 1);
            Vector3 axisPos = start.Lerp(end, u);
            float envelope = Mathf.Sin(Mathf.Pi * u);
            float angle = angleOffset + u * turns * Mathf.Tau;

            float radialJitter = (VfxKit.Hash(frame, i, seed) * 2.0f - 1.0f) * jaggedness * envelope;
            float heightJitter = (VfxKit.Hash(frame, i, seed + 313) * 2.0f - 1.0f) * jaggedness * 0.35f * envelope;
            float r = Mathf.Max(0.02f, radius * (0.35f + 0.65f * envelope) + radialJitter);

            buffer[i] = axisPos + new Vector3(Mathf.Cos(angle) * r, heightJitter, Mathf.Sin(angle) * r);
        }
    }

    /// <summary>
    /// Configures a <c>vfx_beam_ribbon</c> node for razor-sharp electric discharge rendering.
    /// </summary>
    public static void ConfigureBoltRibbon(
        MeshInstance3D ribbon,
        float coreWidth = 0.34f,
        float fadeEnds = 0.02f)
    {
        VfxPrimitives.SetShaderParam(ribbon, "core_width", coreWidth);
        VfxPrimitives.SetShaderParam(ribbon, "fade_ends", fadeEnds);
    }

    /// <summary>
    /// Updates ribbon shader alpha and emission strength in one call.
    /// </summary>
    public static void SetRibbonIntensity(MeshInstance3D? ribbon, float alpha, float emission)
    {
        if (ribbon is null)
        {
            return;
        }

        VfxPrimitives.SetShaderParam(ribbon, "alpha_scale", VfxKit.Clamp01(alpha));
        VfxPrimitives.SetShaderParam(ribbon, "emission_strength", emission);
    }

    /// <summary>
    /// Updates an unshaded additive <see cref="StandardMaterial3D"/> shock ring's albedo alpha.
    /// </summary>
    public static void SetRingColor(MeshInstance3D? ring, Color color, float alpha)
    {
        if (ring?.MaterialOverride is StandardMaterial3D std)
        {
            std.AlbedoColor = new Color(color.R, color.G, color.B, VfxKit.Clamp01(alpha));
        }
    }

    /// <summary>
    /// Collects up to <paramref name="maxPoints"/> distinct impact positions starting with <paramref name="primary"/>.
    /// </summary>
    public static List<Vector3> CollectDistinctTargets(
        Vector3 primary,
        IReadOnlyList<Vector3> candidates,
        int maxPoints,
        float minSeparationSq = 0.04f)
    {
        List<Vector3> result = new(Mathf.Max(1, maxPoints)) { primary };
        for (int i = 0; i < candidates.Count && result.Count < maxPoints; i++)
        {
            Vector3 candidate = candidates[i];
            bool duplicate = false;
            for (int j = 0; j < result.Count; j++)
            {
                if (result[j].DistanceSquaredTo(candidate) < minSeparationSq)
                {
                    duplicate = true;
                    break;
                }
            }

            if (!duplicate)
            {
                result.Add(candidate);
            }
        }

        return result;
    }

    private static void Subdivide(
        Span<Vector3> buffer,
        int lo,
        int hi,
        float displacement,
        Vector3 perpA,
        Vector3 perpB,
        int frame,
        int seed)
    {
        if (hi - lo <= 1)
        {
            return;
        }

        int mid = (lo + hi) >> 1;
        Vector3 midpoint = (buffer[lo] + buffer[hi]) * 0.5f;

        float ox = VfxKit.Hash(frame, mid, seed) * 2.0f - 1.0f;
        float oy = VfxKit.Hash(frame, mid, seed + 7919) * 2.0f - 1.0f;
        buffer[mid] = midpoint + (perpA * ox + perpB * oy) * displacement;

        float nextDisp = displacement * 0.56f;
        Subdivide(buffer, lo, mid, nextDisp, perpA, perpB, frame, seed);
        Subdivide(buffer, mid, hi, nextDisp, perpA, perpB, frame, seed);
    }
}

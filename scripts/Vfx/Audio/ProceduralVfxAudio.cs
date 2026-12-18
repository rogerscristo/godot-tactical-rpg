using System;
using System.Collections.Generic;
using Godot;
using GodotTacticalRpg.Vfx;

namespace GodotTacticalRpg.Vfx.Audio;

/// <summary>
/// Semantic combat and spell sound cue kinds synthesized by <see cref="ProceduralVfxAudio"/>.
/// </summary>
public enum VfxSoundCue
{
    Cast,
    Impact,
    Slash,
    Heal,
    Step,
    Death
}

/// <summary>
/// Pure-C# procedural PCM sound synthesizer for spell and combat VFX.
/// Lazily generates and caches mono 16-bit 22050 Hz <see cref="AudioStreamWav"/> cues
/// with zero external audio assets and full headless/dummy-driver safety.
/// </summary>
public static class ProceduralVfxAudio
{
    public const int MixRate = 22050;

    private const float TwoPi = MathF.PI * 2.0f;

    private static readonly float[] HolyMajor9Frequencies =
    {
        523.25f, // C5
        659.25f, // E5
        783.99f, // G5
        987.77f, // B5
        1174.66f // D6
    };

    private static readonly float[] IceArpeggioFrequencies =
    {
        1400.0f,
        2100.0f,
        2800.0f
    };

    private static readonly float[] BrassGongPartials =
    {
        110.0f,
        168.0f,
        243.0f,
        355.0f,
        512.0f
    };

    private static readonly float[] SpiritBladePartials =
    {
        660.0f,
        1020.0f,
        1680.0f,
        2490.0f
    };

    private static readonly Dictionary<(VfxTheme Theme, VfxSoundCue Cue), AudioStreamWav> CueCache = new();
    private static readonly object CacheLock = new();

    /// <summary>
    /// Returns a cached procedural <see cref="AudioStreamWav"/> for the given theme and cue.
    /// </summary>
    public static AudioStreamWav GetCue(VfxTheme theme, VfxSoundCue cue)
    {
        (VfxTheme, VfxSoundCue) key = (theme, cue);
        lock (CacheLock)
        {
            if (CueCache.TryGetValue(key, out AudioStreamWav? cached))
            {
                return cached;
            }

            AudioStreamWav created = SynthesizeCue(theme, cue);
            CueCache[key] = created;
            return created;
        }
    }

    /// <summary>
    /// Spawns a self-freeing <see cref="AudioStreamPlayer"/> on <paramref name="host"/> and plays the cue.
    /// Safely no-ops in headless mode, when <paramref name="host"/> is invalid/detached, or when audio is unavailable.
    /// </summary>
    public static void PlayOneShot(Node host, VfxTheme theme, VfxSoundCue cue, float volumeDb = -10.0f)
    {
        if (host is null || !GodotObject.IsInstanceValid(host) || !host.IsInsideTree())
        {
            return;
        }

        try
        {
            if (string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            AudioStreamWav stream = GetCue(theme, cue);
            AudioStreamPlayer player = new()
            {
                Stream = stream,
                VolumeDb = volumeDb
            };
            player.Finished += player.QueueFree;
            host.AddChild(player);
            player.Play();
        }
        catch (Exception)
        {
            // Safe fallback in environments without a live audio or display driver.
        }
    }

    private static AudioStreamWav SynthesizeCue(VfxTheme theme, VfxSoundCue cue)
    {
        float duration = GetCueDuration(cue);
        float[] buffer = new float[Math.Max(1, (int)(MixRate * duration))];
        uint seed = unchecked((uint)theme * 7919u + (uint)cue * 104729u + 0xA5A55A5Au);

        switch (theme)
        {
            case VfxTheme.Fire:
                SynthesizeFire(buffer, duration, cue, seed);
                break;
            case VfxTheme.Ice:
                SynthesizeIce(buffer, duration, cue, seed);
                break;
            case VfxTheme.Lightning:
                SynthesizeLightning(buffer, duration, cue, seed);
                break;
            case VfxTheme.Earth:
                SynthesizeEarth(buffer, duration, cue, seed);
                break;
            case VfxTheme.Wind:
                SynthesizeWind(buffer, duration, cue, seed);
                break;
            case VfxTheme.Water:
                SynthesizeWater(buffer, duration, cue, seed);
                break;
            case VfxTheme.Holy:
                SynthesizeHolyOrHealing(buffer, duration, cue, seed, isHealing: false);
                break;
            case VfxTheme.Healing:
                SynthesizeHolyOrHealing(buffer, duration, cue, seed, isHealing: true);
                break;
            case VfxTheme.Shadow:
                SynthesizeShadowOrPoison(buffer, duration, cue, seed, isPoison: false);
                break;
            case VfxTheme.Poison:
                SynthesizeShadowOrPoison(buffer, duration, cue, seed, isPoison: true);
                break;
            case VfxTheme.Arcane:
                SynthesizeArcaneOrCosmic(buffer, duration, cue, seed, isCosmic: false);
                break;
            case VfxTheme.Cosmic:
                SynthesizeArcaneOrCosmic(buffer, duration, cue, seed, isCosmic: true);
                break;
            case VfxTheme.Time:
                SynthesizeTime(buffer, duration, cue, seed);
                break;
            case VfxTheme.Spirit:
                SynthesizeSpirit(buffer, duration, cue, seed);
                break;
            default:
                SynthesizeArcaneOrCosmic(buffer, duration, cue, seed, isCosmic: false);
                break;
        }

        return FinalizeWav(buffer, GetCueTargetPeak(cue));
    }

    private static float GetCueDuration(VfxSoundCue cue) => cue switch
    {
        VfxSoundCue.Step => 0.15f,
        VfxSoundCue.Slash => 0.30f,
        VfxSoundCue.Cast => 0.48f,
        VfxSoundCue.Impact => 0.62f,
        VfxSoundCue.Heal => 0.78f,
        VfxSoundCue.Death => 0.85f,
        _ => 0.45f
    };

    private static float GetCueTargetPeak(VfxSoundCue cue) => cue switch
    {
        VfxSoundCue.Step => 0.48f,
        VfxSoundCue.Slash => 0.82f,
        VfxSoundCue.Cast => 0.78f,
        VfxSoundCue.Impact => 0.92f,
        VfxSoundCue.Heal => 0.76f,
        VfxSoundCue.Death => 0.86f,
        _ => 0.80f
    };

    private static void SynthesizeFire(float[] buffer, float duration, VfxSoundCue cue, uint seed)
    {
        // Filtered noise whoosh + low sub-bass thump (60Hz -> 28Hz) + ember crackle pops.
        switch (cue)
        {
            case VfxSoundCue.Cast:
                AddFilteredNoiseSweep(buffer, 0.0f, duration, 220.0f, 1500.0f, 1.4f, FilterTap.Band, 0.42f, 0.06f, 1.5f, seed);
                AddToneSweep(buffer, 0.04f, 0.28f, 60.0f, 34.0f, WaveShape.Sine, 0.45f, 0.01f, 1.8f);
                AddCracklePops(buffer, 0.02f, duration * 0.9f, 14, 0.28f, 3200.0f, seed ^ 0x11u);
                break;
            case VfxSoundCue.Impact:
                AddToneSweep(buffer, 0.0f, 0.42f, 60.0f, 28.0f, WaveShape.Sine, 0.95f, 0.004f, 1.9f);
                AddToneSweep(buffer, 0.0f, 0.18f, 120.0f, 44.0f, WaveShape.Triangle, 0.42f, 0.003f, 2.4f);
                AddFilteredNoiseSweep(buffer, 0.0f, duration, 1800.0f, 240.0f, 1.1f, FilterTap.Low, 0.70f, 0.01f, 1.7f, seed);
                AddCracklePops(buffer, 0.03f, duration * 0.95f, 24, 0.45f, 3800.0f, seed ^ 0x22u);
                break;
            case VfxSoundCue.Slash:
                AddFilteredNoiseSweep(buffer, 0.0f, duration, 360.0f, 2600.0f, 2.1f, FilterTap.Band, 0.65f, 0.015f, 2.2f, seed);
                AddToneSweep(buffer, 0.0f, 0.14f, 60.0f, 28.0f, WaveShape.Sine, 0.50f, 0.003f, 2.2f);
                AddCracklePops(buffer, 0.02f, duration * 0.75f, 8, 0.32f, 4200.0f, seed ^ 0x33u);
                break;
            case VfxSoundCue.Heal:
                AddChord(buffer, HolyMajor9Frequencies, 0.0f, duration, 0.045f, 0.22f, 0.008f, 1.4f, WaveShape.Sine);
                AddFilteredNoiseSweep(buffer, 0.0f, duration * 0.8f, 450.0f, 950.0f, 1.5f, FilterTap.Band, 0.18f, 0.08f, 1.6f, seed);
                AddCracklePops(buffer, 0.06f, duration * 0.85f, 10, 0.16f, 3400.0f, seed ^ 0x44u);
                break;
            case VfxSoundCue.Step:
                AddToneSweep(buffer, 0.0f, 0.10f, 60.0f, 28.0f, WaveShape.Sine, 0.45f, 0.003f, 2.4f);
                AddFilteredNoiseSweep(buffer, 0.0f, duration, 900.0f, 340.0f, 1.0f, FilterTap.Low, 0.35f, 0.005f, 2.4f, seed);
                AddCracklePops(buffer, 0.01f, 0.12f, 4, 0.22f, 3500.0f, seed ^ 0x55u);
                break;
            case VfxSoundCue.Death:
                AddToneSweep(buffer, 0.0f, 0.65f, 60.0f, 28.0f, WaveShape.Sine, 0.85f, 0.01f, 1.4f);
                AddFilteredNoiseSweep(buffer, 0.0f, duration, 1400.0f, 160.0f, 1.3f, FilterTap.Low, 0.60f, 0.03f, 1.4f, seed);
                AddCracklePops(buffer, 0.05f, duration * 0.9f, 20, 0.36f, 3000.0f, seed ^ 0x66u);
                break;
        }
    }

    private static void SynthesizeIce(float[] buffer, float duration, VfxSoundCue cue, uint seed)
    {
        // Crystalline high harmonic FM chime arpeggio (1400 / 2100 / 2800 Hz) + crisp high-pass glass shatter burst.
        switch (cue)
        {
            case VfxSoundCue.Cast:
                for (int i = 0; i < IceArpeggioFrequencies.Length; i++)
                {
                    float start = i * 0.085f;
                    AddFmTone(buffer, start, duration - start, IceArpeggioFrequencies[i], IceArpeggioFrequencies[i] * 2.41f, 1.6f, 0.28f, 0.004f, 2.4f);
                }
                AddFilteredNoiseSweep(buffer, 0.0f, duration * 0.7f, 2800.0f, 5200.0f, 1.2f, FilterTap.High, 0.24f, 0.03f, 2.0f, seed);
                break;
            case VfxSoundCue.Impact:
                AddFilteredNoiseSweep(buffer, 0.0f, 0.32f, 3600.0f, 6200.0f, 1.5f, FilterTap.High, 0.82f, 0.002f, 3.0f, seed);
                AddCracklePops(buffer, 0.0f, 0.42f, 22, 0.55f, 5200.0f, seed ^ 0x77u);
                for (int i = 0; i < IceArpeggioFrequencies.Length; i++)
                {
                    AddFmTone(buffer, i * 0.035f, 0.45f, IceArpeggioFrequencies[i], IceArpeggioFrequencies[i] * 1.98f, 2.2f, 0.24f, 0.002f, 2.8f);
                }
                break;
            case VfxSoundCue.Slash:
                AddFilteredNoiseSweep(buffer, 0.0f, 0.24f, 4500.0f, 2400.0f, 2.2f, FilterTap.High, 0.68f, 0.002f, 2.8f, seed);
                AddFmTone(buffer, 0.0f, 0.26f, 2100.0f, 4200.0f, 2.0f, 0.34f, 0.002f, 3.2f);
                AddFmTone(buffer, 0.03f, 0.24f, 2800.0f, 5600.0f, 1.6f, 0.28f, 0.002f, 3.2f);
                break;
            case VfxSoundCue.Heal:
                for (int i = 0; i < IceArpeggioFrequencies.Length; i++)
                {
                    float start = i * 0.095f;
                    AddFmTone(buffer, start, duration - start, IceArpeggioFrequencies[i], IceArpeggioFrequencies[i] * 2.0f, 1.1f, 0.28f, 0.008f, 1.8f);
                }
                AddFmTone(buffer, 0.30f, duration - 0.30f, 1400.0f, 2800.0f, 0.8f, 0.22f, 0.01f, 1.6f);
                break;
            case VfxSoundCue.Step:
                AddFilteredNoiseSweep(buffer, 0.0f, 0.12f, 3200.0f, 4800.0f, 1.2f, FilterTap.High, 0.42f, 0.002f, 3.4f, seed);
                AddFmTone(buffer, 0.0f, 0.11f, 2100.0f, 3150.0f, 1.2f, 0.18f, 0.002f, 3.6f);
                break;
            case VfxSoundCue.Death:
                for (int i = 0; i < IceArpeggioFrequencies.Length; i++)
                {
                    int rev = IceArpeggioFrequencies.Length - 1 - i;
                    float start = i * 0.09f;
                    AddFmTone(buffer, start, duration - start, IceArpeggioFrequencies[rev], IceArpeggioFrequencies[rev] * 2.41f, 2.0f, 0.28f, 0.004f, 1.8f);
                }
                AddFilteredNoiseSweep(buffer, 0.04f, 0.55f, 4600.0f, 1800.0f, 1.4f, FilterTap.High, 0.55f, 0.01f, 2.0f, seed);
                break;
        }
    }

    private static void SynthesizeLightning(float[] buffer, float duration, VfxSoundCue cue, uint seed)
    {
        // Sharp white-noise electric snap + sawtooth buzz crack + rolling thunder rumble.
        switch (cue)
        {
            case VfxSoundCue.Cast:
                AddToneSweep(buffer, 0.0f, duration * 0.8f, 180.0f, 520.0f, WaveShape.Sawtooth, 0.30f, 0.02f, 1.5f);
                AddFilteredNoiseSweep(buffer, 0.0f, duration * 0.85f, 2200.0f, 6800.0f, 1.6f, FilterTap.Band, 0.44f, 0.015f, 1.8f, seed);
                AddCracklePops(buffer, 0.03f, duration * 0.8f, 16, 0.38f, 4800.0f, seed ^ 0x88u);
                break;
            case VfxSoundCue.Impact:
                AddNoiseBurst(buffer, 0.0f, 0.085f, 0.95f, 0.001f, 4.2f, seed);
                AddToneSweep(buffer, 0.0f, 0.20f, 440.0f, 95.0f, WaveShape.Sawtooth, 0.48f, 0.001f, 2.6f);
                AddFilteredNoiseSweep(buffer, 0.05f, duration - 0.05f, 480.0f, 110.0f, 1.1f, FilterTap.Low, 0.72f, 0.04f, 1.4f, seed ^ 0x99u);
                AddToneSweep(buffer, 0.04f, 0.48f, 74.0f, 32.0f, WaveShape.Sine, 0.52f, 0.01f, 1.6f);
                break;
            case VfxSoundCue.Slash:
                AddNoiseBurst(buffer, 0.0f, 0.065f, 0.85f, 0.001f, 4.5f, seed);
                AddToneSweep(buffer, 0.0f, 0.18f, 920.0f, 160.0f, WaveShape.Sawtooth, 0.44f, 0.001f, 2.8f);
                AddFilteredNoiseSweep(buffer, 0.02f, 0.22f, 5200.0f, 1200.0f, 1.8f, FilterTap.Band, 0.46f, 0.002f, 2.5f, seed ^ 0xAAu);
                break;
            case VfxSoundCue.Heal:
                AddChord(buffer, HolyMajor9Frequencies, 0.0f, duration, 0.03f, 0.19f, 0.0f, 1.8f, WaveShape.Sine);
                AddToneSweep(buffer, 0.0f, 0.25f, 220.0f, 440.0f, WaveShape.Sawtooth, 0.12f, 0.01f, 2.4f);
                AddCracklePops(buffer, 0.02f, 0.45f, 8, 0.18f, 5000.0f, seed);
                break;
            case VfxSoundCue.Step:
                AddNoiseBurst(buffer, 0.0f, 0.04f, 0.42f, 0.001f, 5.0f, seed);
                AddToneSweep(buffer, 0.0f, 0.08f, 240.0f, 110.0f, WaveShape.Sawtooth, 0.26f, 0.001f, 3.2f);
                break;
            case VfxSoundCue.Death:
                AddToneSweep(buffer, 0.0f, 0.45f, 340.0f, 55.0f, WaveShape.Sawtooth, 0.42f, 0.005f, 1.6f);
                AddCracklePops(buffer, 0.02f, 0.55f, 18, 0.42f, 4200.0f, seed);
                AddFilteredNoiseSweep(buffer, 0.12f, duration - 0.12f, 360.0f, 90.0f, 1.0f, FilterTap.Low, 0.65f, 0.06f, 1.3f, seed ^ 0xBBu);
                break;
        }
    }

    private static void SynthesizeEarth(float[] buffer, float duration, VfxSoundCue cue, uint seed)
    {
        // Deep seismic sub-rumble + crunchy low-passed gravel bursts.
        switch (cue)
        {
            case VfxSoundCue.Cast:
                AddToneSweep(buffer, 0.0f, duration, 42.0f, 74.0f, WaveShape.Triangle, 0.62f, 0.04f, 1.4f);
                AddFilteredNoiseSweep(buffer, 0.02f, duration - 0.02f, 260.0f, 780.0f, 1.1f, FilterTap.Low, 0.52f, 0.04f, 1.6f, seed);
                AddCracklePops(buffer, 0.04f, duration * 0.85f, 12, 0.34f, 850.0f, seed ^ 0xCCu);
                break;
            case VfxSoundCue.Impact:
                AddToneSweep(buffer, 0.0f, 0.50f, 92.0f, 26.0f, WaveShape.Sine, 0.96f, 0.004f, 1.8f);
                AddToneSweep(buffer, 0.0f, 0.25f, 145.0f, 48.0f, WaveShape.Triangle, 0.50f, 0.003f, 2.2f);
                AddFilteredNoiseSweep(buffer, 0.0f, duration, 920.0f, 160.0f, 1.2f, FilterTap.Low, 0.78f, 0.006f, 1.7f, seed);
                AddCracklePops(buffer, 0.02f, duration * 0.9f, 22, 0.45f, 1100.0f, seed ^ 0xDDu);
                break;
            case VfxSoundCue.Slash:
                AddToneSweep(buffer, 0.0f, 0.18f, 115.0f, 42.0f, WaveShape.Triangle, 0.62f, 0.003f, 2.3f);
                AddFilteredNoiseSweep(buffer, 0.0f, duration, 1250.0f, 240.0f, 1.4f, FilterTap.Low, 0.68f, 0.004f, 2.4f, seed);
                break;
            case VfxSoundCue.Heal:
                AddToneSweep(buffer, 0.0f, duration * 0.85f, 110.0f, 110.0f, WaveShape.Sine, 0.36f, 0.04f, 1.4f);
                AddChord(buffer, new[] { 220.0f, 277.18f, 329.63f, 440.0f }, 0.04f, duration - 0.04f, 0.06f, 0.20f, 0.0f, 1.4f, WaveShape.Sine);
                AddFilteredNoiseSweep(buffer, 0.0f, 0.35f, 420.0f, 180.0f, 1.0f, FilterTap.Low, 0.22f, 0.04f, 2.0f, seed);
                break;
            case VfxSoundCue.Step:
                AddToneSweep(buffer, 0.0f, 0.11f, 88.0f, 34.0f, WaveShape.Sine, 0.56f, 0.002f, 2.8f);
                AddFilteredNoiseSweep(buffer, 0.0f, 0.13f, 650.0f, 180.0f, 1.1f, FilterTap.Low, 0.44f, 0.003f, 2.8f, seed);
                break;
            case VfxSoundCue.Death:
                AddToneSweep(buffer, 0.0f, duration * 0.9f, 68.0f, 22.0f, WaveShape.Sine, 0.88f, 0.01f, 1.3f);
                AddFilteredNoiseSweep(buffer, 0.03f, duration - 0.03f, 760.0f, 130.0f, 1.1f, FilterTap.Low, 0.72f, 0.02f, 1.3f, seed);
                AddCracklePops(buffer, 0.05f, duration * 0.92f, 26, 0.46f, 950.0f, seed ^ 0xEEu);
                break;
        }
    }

    private static void SynthesizeWind(float[] buffer, float duration, VfxSoundCue cue, uint seed)
    {
        // Swept bandpass airy whoosh.
        switch (cue)
        {
            case VfxSoundCue.Cast:
                AddFilteredNoiseSweep(buffer, 0.0f, duration, 320.0f, 1950.0f, 2.8f, FilterTap.Band, 0.76f, 0.06f, 1.6f, seed);
                AddToneSweep(buffer, 0.04f, duration * 0.7f, 440.0f, 880.0f, WaveShape.Sine, 0.14f, 0.05f, 1.8f);
                break;
            case VfxSoundCue.Impact:
                AddFilteredNoiseSweep(buffer, 0.0f, duration, 2200.0f, 340.0f, 2.4f, FilterTap.Band, 0.84f, 0.008f, 1.9f, seed);
                AddToneSweep(buffer, 0.0f, 0.22f, 110.0f, 44.0f, WaveShape.Sine, 0.42f, 0.005f, 2.2f);
                break;
            case VfxSoundCue.Slash:
                AddFilteredNoiseSweep(buffer, 0.0f, duration * 0.65f, 420.0f, 2900.0f, 3.2f, FilterTap.Band, 0.78f, 0.008f, 2.0f, seed);
                AddFilteredNoiseSweep(buffer, duration * 0.35f, duration * 0.65f, 2900.0f, 480.0f, 2.6f, FilterTap.Band, 0.56f, 0.006f, 2.4f, seed ^ 0x12u);
                break;
            case VfxSoundCue.Heal:
                AddFilteredNoiseSweep(buffer, 0.0f, duration, 520.0f, 1300.0f, 2.5f, FilterTap.Band, 0.45f, 0.10f, 1.5f, seed);
                AddChord(buffer, new[] { 523.25f, 783.99f, 1046.50f }, 0.06f, duration - 0.06f, 0.08f, 0.16f, 0.0f, 1.5f, WaveShape.Sine);
                break;
            case VfxSoundCue.Step:
                AddFilteredNoiseSweep(buffer, 0.0f, duration, 680.0f, 1450.0f, 2.2f, FilterTap.Band, 0.48f, 0.006f, 2.6f, seed);
                break;
            case VfxSoundCue.Death:
                AddFilteredNoiseSweep(buffer, 0.0f, duration, 1600.0f, 180.0f, 2.8f, FilterTap.Band, 0.80f, 0.03f, 1.3f, seed);
                break;
        }
    }

    private static void SynthesizeWater(float[] buffer, float duration, VfxSoundCue cue, uint seed)
    {
        // Resonant bubbling pitch-modulated droplets + splash noise.
        switch (cue)
        {
            case VfxSoundCue.Cast:
                AddDroplets(buffer, 0.0f, duration * 0.88f, 10, 380.0f, 920.0f, 0.38f, upward: true, seed);
                AddFilteredNoiseSweep(buffer, 0.02f, duration - 0.02f, 450.0f, 1500.0f, 1.6f, FilterTap.Band, 0.36f, 0.05f, 1.6f, seed ^ 0x23u);
                break;
            case VfxSoundCue.Impact:
                AddFilteredNoiseSweep(buffer, 0.0f, duration, 2400.0f, 520.0f, 1.3f, FilterTap.Band, 0.78f, 0.006f, 1.9f, seed);
                AddToneSweep(buffer, 0.0f, 0.18f, 140.0f, 54.0f, WaveShape.Sine, 0.44f, 0.004f, 2.2f);
                AddDroplets(buffer, 0.04f, duration * 0.85f, 12, 420.0f, 1150.0f, 0.40f, upward: true, seed ^ 0x34u);
                break;
            case VfxSoundCue.Slash:
                AddFilteredNoiseSweep(buffer, 0.0f, duration, 850.0f, 3100.0f, 2.2f, FilterTap.Band, 0.68f, 0.006f, 2.3f, seed);
                AddDroplets(buffer, 0.02f, duration * 0.75f, 5, 580.0f, 1300.0f, 0.34f, upward: true, seed ^ 0x45u);
                break;
            case VfxSoundCue.Heal:
                AddDroplets(buffer, 0.0f, duration * 0.85f, 9, 480.0f, 1080.0f, 0.34f, upward: true, seed);
                AddChord(buffer, new[] { 523.25f, 659.25f, 783.99f, 1046.50f }, 0.05f, duration - 0.05f, 0.04f, 0.15f, 0.0f, 1.6f, WaveShape.Sine);
                break;
            case VfxSoundCue.Step:
                AddFilteredNoiseSweep(buffer, 0.0f, 0.11f, 1600.0f, 620.0f, 1.4f, FilterTap.Band, 0.42f, 0.003f, 2.8f, seed);
                AddDroplets(buffer, 0.01f, 0.13f, 2, 500.0f, 900.0f, 0.36f, upward: true, seed ^ 0x56u);
                break;
            case VfxSoundCue.Death:
                AddDroplets(buffer, 0.0f, duration * 0.9f, 14, 720.0f, 220.0f, 0.42f, upward: false, seed);
                AddFilteredNoiseSweep(buffer, 0.05f, duration - 0.05f, 1200.0f, 260.0f, 1.4f, FilterTap.Low, 0.48f, 0.04f, 1.4f, seed ^ 0x67u);
                break;
        }
    }

    private static void SynthesizeHolyOrHealing(float[] buffer, float duration, VfxSoundCue cue, uint seed, bool isHealing)
    {
        // Shimmering major-9th bell/harp chord (C5-E5-G5-B5-D6) with warm bell decay.
        float arpSpacing = isHealing ? 0.070f : 0.032f;
        float bellDecay = isHealing ? 1.55f : 1.85f;
        float subWeight = isHealing ? 0.24f : 0.16f;

        switch (cue)
        {
            case VfxSoundCue.Cast:
                AddBellChord(buffer, HolyMajor9Frequencies, 0.0f, duration, arpSpacing, 0.24f, 0.012f, bellDecay, isHealing);
                AddToneSweep(buffer, 0.0f, duration * 0.7f, 261.63f, 261.63f, WaveShape.Sine, subWeight, 0.04f, 1.6f);
                break;
            case VfxSoundCue.Impact:
                AddBellChord(buffer, HolyMajor9Frequencies, 0.0f, duration, 0.008f, 0.28f, 0.003f, bellDecay + 0.3f, isHealing);
                AddToneSweep(buffer, 0.0f, 0.22f, 130.81f, 65.41f, WaveShape.Sine, 0.45f, 0.003f, 2.2f);
                AddFilteredNoiseSweep(buffer, 0.0f, 0.25f, 2800.0f, 5400.0f, 1.8f, FilterTap.Band, 0.28f, 0.004f, 2.4f, seed);
                break;
            case VfxSoundCue.Slash:
                AddBellChord(buffer, new[] { 783.99f, 987.77f, 1174.66f }, 0.0f, duration, 0.012f, 0.28f, 0.002f, 2.6f, isHealing);
                AddFilteredNoiseSweep(buffer, 0.0f, duration * 0.8f, 900.0f, 3800.0f, 2.4f, FilterTap.Band, 0.42f, 0.004f, 2.4f, seed);
                break;
            case VfxSoundCue.Heal:
                AddBellChord(buffer, HolyMajor9Frequencies, 0.0f, duration, arpSpacing, 0.26f, 0.008f, 1.45f, isHealing);
                AddToneSweep(buffer, 0.0f, duration * 0.85f, 261.63f, 261.63f, WaveShape.Sine, subWeight, 0.05f, 1.4f);
                break;
            case VfxSoundCue.Step:
                AddBellChord(buffer, new[] { 523.25f, 783.99f }, 0.0f, duration, 0.01f, 0.20f, 0.002f, 3.2f, isHealing);
                break;
            case VfxSoundCue.Death:
                float[] desc = { 1174.66f, 987.77f, 783.99f, 659.25f, 523.25f };
                AddBellChord(buffer, desc, 0.0f, duration, 0.065f, 0.24f, 0.01f, 1.5f, isHealing);
                AddToneSweep(buffer, 0.08f, duration - 0.08f, 261.63f, 130.81f, WaveShape.Sine, 0.30f, 0.04f, 1.4f);
                break;
        }
    }

    private static void SynthesizeShadowOrPoison(float[] buffer, float duration, VfxSoundCue cue, uint seed, bool isPoison)
    {
        // Eerie detuned minor/tritone drone sweep + dark sub impact (+ toxic acid fizz for Poison).
        float[] tritoneCluster = { 110.0f, 113.5f, 130.81f, 155.56f, 159.0f };

        switch (cue)
        {
            case VfxSoundCue.Cast:
                AddChord(buffer, tritoneCluster, 0.0f, duration, 0.0f, 0.22f, 0.05f, 1.4f, WaveShape.Sawtooth, pitchRatioEnd: 0.90f);
                AddFilteredNoiseSweep(buffer, 0.0f, duration, isPoison ? 1800.0f : 700.0f, isPoison ? 3400.0f : 260.0f, 2.0f, FilterTap.Band, isPoison ? 0.38f : 0.30f, 0.04f, 1.5f, seed);
                if (isPoison)
                {
                    AddDroplets(buffer, 0.04f, duration * 0.8f, 8, 520.0f, 1250.0f, 0.24f, upward: true, seed ^ 0x78u);
                }
                break;
            case VfxSoundCue.Impact:
                AddToneSweep(buffer, 0.0f, 0.45f, 76.0f, 24.0f, WaveShape.Sine, 0.92f, 0.004f, 1.8f);
                AddChord(buffer, tritoneCluster, 0.0f, duration, 0.0f, 0.24f, 0.008f, 1.8f, WaveShape.Triangle, pitchRatioEnd: 0.78f);
                AddFilteredNoiseSweep(buffer, 0.0f, duration * 0.8f, isPoison ? 2800.0f : 900.0f, 220.0f, 1.5f, isPoison ? FilterTap.Band : FilterTap.Low, 0.50f, 0.006f, 1.8f, seed);
                break;
            case VfxSoundCue.Slash:
                AddToneSweep(buffer, 0.0f, 0.22f, 220.0f, 88.0f, WaveShape.Sawtooth, 0.36f, 0.003f, 2.4f);
                AddToneSweep(buffer, 0.0f, 0.22f, 311.13f, 124.0f, WaveShape.Sawtooth, 0.28f, 0.003f, 2.4f);
                AddFilteredNoiseSweep(buffer, 0.0f, duration, 1800.0f, 450.0f, 2.1f, FilterTap.Band, 0.50f, 0.004f, 2.4f, seed);
                break;
            case VfxSoundCue.Heal:
                AddChord(buffer, new[] { 146.83f, 174.61f, 220.0f, 223.0f }, 0.0f, duration, 0.04f, 0.20f, 0.05f, 1.4f, WaveShape.Sine);
                if (isPoison)
                {
                    AddDroplets(buffer, 0.05f, duration * 0.8f, 6, 440.0f, 860.0f, 0.22f, upward: true, seed);
                }
                break;
            case VfxSoundCue.Step:
                AddToneSweep(buffer, 0.0f, 0.11f, 82.0f, 38.0f, WaveShape.Sine, 0.42f, 0.002f, 2.8f);
                AddFilteredNoiseSweep(buffer, 0.0f, 0.12f, isPoison ? 2400.0f : 650.0f, 280.0f, 1.4f, FilterTap.Band, 0.32f, 0.003f, 2.8f, seed);
                break;
            case VfxSoundCue.Death:
                AddToneSweep(buffer, 0.0f, duration, 68.0f, 20.0f, WaveShape.Sine, 0.82f, 0.01f, 1.3f);
                AddChord(buffer, tritoneCluster, 0.0f, duration, 0.0f, 0.24f, 0.02f, 1.3f, WaveShape.Sawtooth, pitchRatioEnd: 0.55f);
                break;
        }
    }

    private static void SynthesizeArcaneOrCosmic(float[] buffer, float duration, VfxSoundCue cue, uint seed, bool isCosmic)
    {
        // Sweeping sci-fi/celestial FM shimmer + resonant harmonic bloom.
        float baseFreq = isCosmic ? 220.0f : 330.0f;
        float modRatio = isCosmic ? 1.414f : 2.5f;

        switch (cue)
        {
            case VfxSoundCue.Cast:
                AddFmTone(buffer, 0.0f, duration, baseFreq, baseFreq * 2.2f, modRatio, 0.36f, 0.04f, 1.4f, modIndex: 2.2f);
                AddFmTone(buffer, 0.04f, duration - 0.04f, baseFreq * 1.5f, baseFreq * 3.0f, modRatio, 0.28f, 0.05f, 1.5f, modIndex: 1.8f);
                AddFilteredNoiseSweep(buffer, 0.0f, duration, 600.0f, 3400.0f, 3.0f, FilterTap.Band, 0.26f, 0.05f, 1.6f, seed);
                break;
            case VfxSoundCue.Impact:
                AddToneSweep(buffer, 0.0f, 0.36f, 110.0f, 34.0f, WaveShape.Sine, 0.72f, 0.004f, 1.9f);
                AddFmTone(buffer, 0.0f, duration, baseFreq * 2.0f, baseFreq * 0.75f, modRatio, 0.38f, 0.004f, 1.7f, modIndex: 2.8f);
                AddChord(buffer, new[] { baseFreq, baseFreq * 1.5f, baseFreq * 2.0f, baseFreq * 2.99f }, 0.02f, duration - 0.02f, 0.01f, 0.20f, 0.02f, 1.6f, WaveShape.Sine);
                break;
            case VfxSoundCue.Slash:
                AddFmTone(buffer, 0.0f, duration, baseFreq * 2.8f, baseFreq * 0.9f, modRatio, 0.42f, 0.002f, 2.5f, modIndex: 2.4f);
                AddFilteredNoiseSweep(buffer, 0.0f, duration, 1200.0f, 4400.0f, 2.8f, FilterTap.Band, 0.45f, 0.003f, 2.4f, seed);
                break;
            case VfxSoundCue.Heal:
                AddChord(buffer, new[] { baseFreq, baseFreq * 1.25f, baseFreq * 1.5f, baseFreq * 2.25f }, 0.0f, duration, 0.045f, 0.22f, 0.04f, 1.4f, WaveShape.Sine);
                AddFmTone(buffer, 0.05f, duration - 0.05f, baseFreq * 2.0f, baseFreq * 2.0f, 2.0f, 0.18f, 0.06f, 1.5f, modIndex: 1.1f);
                break;
            case VfxSoundCue.Step:
                AddFmTone(buffer, 0.0f, duration, baseFreq * 1.5f, baseFreq * 2.2f, modRatio, 0.28f, 0.002f, 3.2f, modIndex: 1.5f);
                break;
            case VfxSoundCue.Death:
                AddFmTone(buffer, 0.0f, duration, baseFreq * 1.8f, baseFreq * 0.35f, modRatio, 0.38f, 0.02f, 1.3f, modIndex: 2.5f);
                AddToneSweep(buffer, 0.0f, duration * 0.85f, 95.0f, 26.0f, WaveShape.Sine, 0.56f, 0.02f, 1.4f);
                break;
        }
    }

    private static void SynthesizeTime(float[] buffer, float duration, VfxSoundCue cue, uint seed)
    {
        // Crisp rhythmic mechanical clock ticks + resonant brass gong.
        switch (cue)
        {
            case VfxSoundCue.Cast:
                AddClockTicks(buffer, 0.0f, 0.085f, 4, 0.55f);
                AddBrassGong(buffer, 0.06f, duration - 0.06f, 1.0f, 0.32f, 0.04f, 1.6f);
                break;
            case VfxSoundCue.Impact:
                AddClockTicks(buffer, 0.0f, 0.045f, 2, 0.65f);
                AddBrassGong(buffer, 0.0f, duration, 1.0f, 0.44f, 0.004f, 1.7f);
                AddToneSweep(buffer, 0.0f, 0.30f, 84.0f, 32.0f, WaveShape.Sine, 0.58f, 0.003f, 2.0f);
                break;
            case VfxSoundCue.Slash:
                AddClockTicks(buffer, 0.0f, 0.055f, 2, 0.70f);
                AddFilteredNoiseSweep(buffer, 0.0f, duration, 1400.0f, 4600.0f, 2.4f, FilterTap.Band, 0.42f, 0.003f, 2.4f, seed);
                AddBrassGong(buffer, 0.0f, duration, 2.0f, 0.24f, 0.002f, 2.6f);
                break;
            case VfxSoundCue.Heal:
                AddClockTicks(buffer, 0.0f, 0.11f, 3, 0.40f);
                AddBrassGong(buffer, 0.02f, duration - 0.02f, 1.5f, 0.30f, 0.03f, 1.4f);
                AddChord(buffer, HolyMajor9Frequencies, 0.10f, duration - 0.10f, 0.05f, 0.15f, 0.02f, 1.6f, WaveShape.Sine);
                break;
            case VfxSoundCue.Step:
                AddClockTicks(buffer, 0.0f, 0.065f, 2, 0.55f);
                break;
            case VfxSoundCue.Death:
                // Slowing-down clock ticks into a deep descending gong.
                AddClockTick(buffer, 0.00f, 0.55f, 2100.0f);
                AddClockTick(buffer, 0.12f, 0.48f, 1850.0f);
                AddClockTick(buffer, 0.28f, 0.42f, 1600.0f);
                AddClockTick(buffer, 0.49f, 0.34f, 1400.0f);
                AddBrassGong(buffer, 0.04f, duration - 0.04f, 0.75f, 0.40f, 0.03f, 1.3f);
                break;
        }
    }

    private static void SynthesizeSpirit(float[] buffer, float duration, VfxSoundCue cue, uint seed)
    {
        // Metallic singing blade ring + sharp high-velocity air cut.
        switch (cue)
        {
            case VfxSoundCue.Cast:
                AddSingingBlade(buffer, 0.0f, duration, 0.90f, 1.08f, 0.34f, 0.03f, 1.6f);
                AddFilteredNoiseSweep(buffer, 0.0f, duration * 0.7f, 600.0f, 2800.0f, 2.5f, FilterTap.Band, 0.32f, 0.04f, 1.8f, seed);
                break;
            case VfxSoundCue.Impact:
                AddFilteredNoiseSweep(buffer, 0.0f, 0.20f, 3800.0f, 700.0f, 2.6f, FilterTap.Band, 0.65f, 0.002f, 2.6f, seed);
                AddSingingBlade(buffer, 0.0f, duration, 1.15f, 0.98f, 0.44f, 0.002f, 1.9f);
                AddToneSweep(buffer, 0.0f, 0.18f, 120.0f, 44.0f, WaveShape.Sine, 0.46f, 0.002f, 2.3f);
                break;
            case VfxSoundCue.Slash:
                AddFilteredNoiseSweep(buffer, 0.0f, duration * 0.75f, 420.0f, 3600.0f, 3.0f, FilterTap.Band, 0.78f, 0.002f, 2.4f, seed);
                AddSingingBlade(buffer, 0.01f, duration - 0.01f, 1.25f, 1.02f, 0.42f, 0.002f, 2.4f);
                break;
            case VfxSoundCue.Heal:
                AddSingingBlade(buffer, 0.0f, duration, 0.80f, 0.80f, 0.26f, 0.04f, 1.5f);
                AddChord(buffer, new[] { 523.25f, 659.25f, 783.99f }, 0.05f, duration - 0.05f, 0.05f, 0.16f, 0.03f, 1.5f, WaveShape.Sine);
                break;
            case VfxSoundCue.Step:
                AddFilteredNoiseSweep(buffer, 0.0f, duration, 1100.0f, 2400.0f, 2.2f, FilterTap.Band, 0.36f, 0.002f, 3.0f, seed);
                AddSingingBlade(buffer, 0.0f, duration, 1.40f, 1.35f, 0.18f, 0.002f, 3.4f);
                break;
            case VfxSoundCue.Death:
                AddSingingBlade(buffer, 0.0f, duration, 1.05f, 0.55f, 0.40f, 0.01f, 1.4f);
                AddFilteredNoiseSweep(buffer, 0.02f, duration - 0.02f, 2400.0f, 300.0f, 2.2f, FilterTap.Band, 0.45f, 0.03f, 1.4f, seed);
                break;
        }
    }

    private static void AddToneSweep(
        float[] buffer,
        float startTime,
        float length,
        float startFreq,
        float endFreq,
        WaveShape shape,
        float gain,
        float attack,
        float decayCurve)
    {
        int startIdx = ToSampleIndex(startTime);
        int endIdx = Math.Min(buffer.Length, startIdx + ToSampleCount(length));
        int count = endIdx - startIdx;
        if (count <= 0)
        {
            return;
        }

        float phase = 0.0f;
        float invCount = 1.0f / count;
        for (int i = 0; i < count; i++)
        {
            float u = i * invCount;
            float t = i / (float)MixRate;
            float freq = ExpSweep(startFreq, endFreq, u);
            float env = AttackDecayEnvelope(t, length, attack, decayCurve);
            buffer[startIdx + i] += SampleWave(shape, phase) * env * gain;
            phase = WrapPhase(phase + freq / MixRate);
        }
    }

    private static void AddFmTone(
        float[] buffer,
        float startTime,
        float length,
        float startCarrierFreq,
        float endCarrierFreq,
        float modRatio,
        float gain,
        float attack,
        float decayCurve,
        float modIndex = 1.8f)
    {
        int startIdx = ToSampleIndex(startTime);
        int endIdx = Math.Min(buffer.Length, startIdx + ToSampleCount(length));
        int count = endIdx - startIdx;
        if (count <= 0)
        {
            return;
        }

        float carrierPhase = 0.0f;
        float modPhase = 0.0f;
        float invCount = 1.0f / count;
        for (int i = 0; i < count; i++)
        {
            float u = i * invCount;
            float t = i / (float)MixRate;
            float carrierFreq = ExpSweep(startCarrierFreq, endCarrierFreq, u);
            float modFreq = carrierFreq * modRatio;
            float env = AttackDecayEnvelope(t, length, attack, decayCurve);
            float indexEnv = modIndex * (1.0f - 0.65f * u);
            float mod = MathF.Sin(TwoPi * modPhase) * indexEnv;
            float sample = MathF.Sin(TwoPi * carrierPhase + mod);
            buffer[startIdx + i] += sample * env * gain;
            carrierPhase = WrapPhase(carrierPhase + carrierFreq / MixRate);
            modPhase = WrapPhase(modPhase + modFreq / MixRate);
        }
    }

    private static void AddChord(
        float[] buffer,
        float[] frequencies,
        float startTime,
        float length,
        float stagger,
        float perVoiceGain,
        float attack,
        float decayCurve,
        WaveShape shape,
        float pitchRatioEnd = 1.0f)
    {
        for (int i = 0; i < frequencies.Length; i++)
        {
            float voiceStart = startTime + i * stagger;
            float voiceLength = length - i * stagger;
            if (voiceLength <= 0.01f)
            {
                continue;
            }

            float f0 = frequencies[i];
            float f1 = f0 * pitchRatioEnd;
            AddToneSweep(buffer, voiceStart, voiceLength, f0, f1, shape, perVoiceGain, attack, decayCurve);
        }
    }

    private static void AddBellChord(
        float[] buffer,
        float[] frequencies,
        float startTime,
        float length,
        float stagger,
        float perVoiceGain,
        float attack,
        float decayCurve,
        bool warmHarp)
    {
        for (int i = 0; i < frequencies.Length; i++)
        {
            float voiceStart = startTime + i * stagger;
            float voiceLength = length - i * stagger;
            if (voiceLength <= 0.01f)
            {
                continue;
            }

            float f = frequencies[i];
            float modRatio = warmHarp ? 2.0f : 3.0f;
            float modIndex = warmHarp ? 0.55f : 1.05f;
            AddFmTone(buffer, voiceStart, voiceLength, f, f, modRatio, perVoiceGain, attack, decayCurve, modIndex);
        }
    }

    private static void AddNoiseBurst(
        float[] buffer,
        float startTime,
        float length,
        float gain,
        float attack,
        float decayCurve,
        uint seed)
    {
        int startIdx = ToSampleIndex(startTime);
        int endIdx = Math.Min(buffer.Length, startIdx + ToSampleCount(length));
        int count = endIdx - startIdx;
        if (count <= 0)
        {
            return;
        }

        NoiseRng rng = new(seed);
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)MixRate;
            float env = AttackDecayEnvelope(t, length, attack, decayCurve);
            buffer[startIdx + i] += rng.NextSigned() * env * gain;
        }
    }

    private static void AddFilteredNoiseSweep(
        float[] buffer,
        float startTime,
        float length,
        float startCutoffHz,
        float endCutoffHz,
        float q,
        FilterTap tap,
        float gain,
        float attack,
        float decayCurve,
        uint seed)
    {
        int startIdx = ToSampleIndex(startTime);
        int endIdx = Math.Min(buffer.Length, startIdx + ToSampleCount(length));
        int count = endIdx - startIdx;
        if (count <= 0)
        {
            return;
        }

        NoiseRng rng = new(seed);
        SvfFilter svf = new();
        float invCount = 1.0f / count;
        for (int i = 0; i < count; i++)
        {
            float u = i * invCount;
            float t = i / (float)MixRate;
            float cutoff = ExpSweep(startCutoffHz, endCutoffHz, u);
            float filtered = svf.Process(rng.NextSigned(), cutoff, q, tap);
            float env = AttackDecayEnvelope(t, length, attack, decayCurve);
            buffer[startIdx + i] += filtered * env * gain;
        }
    }

    private static void AddCracklePops(
        float[] buffer,
        float startTime,
        float span,
        int popCount,
        float gain,
        float centerFreqHz,
        uint seed)
    {
        NoiseRng rng = new(seed);
        for (int p = 0; p < popCount; p++)
        {
            float offset = startTime + (rng.NextSigned() * 0.5f + 0.5f) * span;
            float popGain = gain * (0.45f + 0.55f * (rng.NextSigned() * 0.5f + 0.5f));
            float freq = centerFreqHz * (0.75f + 0.55f * (rng.NextSigned() * 0.5f + 0.5f));
            AddFilteredNoiseSweep(buffer, offset, 0.022f, freq, freq * 0.65f, 2.2f, FilterTap.Band, popGain, 0.001f, 4.5f, seed ^ unchecked((uint)p * 2654435761u));
        }
    }

    private static void AddDroplets(
        float[] buffer,
        float startTime,
        float span,
        int count,
        float minFreq,
        float maxFreq,
        float gain,
        bool upward,
        uint seed)
    {
        NoiseRng rng = new(seed);
        for (int i = 0; i < count; i++)
        {
            float normalizedIndex = count <= 1 ? 0.0f : i / (float)(count - 1);
            float jitter = (rng.NextSigned() * 0.5f + 0.5f) * (span / Math.Max(1, count));
            float dropStart = startTime + normalizedIndex * span * 0.85f + jitter * 0.35f;
            float f0 = minFreq + (maxFreq - minFreq) * (rng.NextSigned() * 0.5f + 0.5f);
            float f1 = upward ? f0 * 1.75f : f0 * 0.58f;
            AddToneSweep(buffer, dropStart, 0.068f, f0, f1, WaveShape.Sine, gain, 0.003f, 2.8f);
        }
    }

    private static void AddClockTicks(float[] buffer, float startTime, float interval, int count, float gain)
    {
        for (int i = 0; i < count; i++)
        {
            float freq = (i & 1) == 0 ? 2200.0f : 1750.0f;
            AddClockTick(buffer, startTime + i * interval, gain, freq);
        }
    }

    private static void AddClockTick(float[] buffer, float startTime, float gain, float primaryFreq)
    {
        AddToneSweep(buffer, startTime, 0.024f, primaryFreq, primaryFreq * 0.88f, WaveShape.Triangle, gain * 0.65f, 0.001f, 5.5f);
        AddToneSweep(buffer, startTime, 0.014f, primaryFreq * 1.9f, primaryFreq * 1.4f, WaveShape.Sine, gain * 0.50f, 0.001f, 6.0f);
    }

    private static void AddBrassGong(
        float[] buffer,
        float startTime,
        float length,
        float pitchScale,
        float gain,
        float attack,
        float decayCurve)
    {
        for (int i = 0; i < BrassGongPartials.Length; i++)
        {
            float freq = BrassGongPartials[i] * pitchScale;
            float partialGain = gain / (1.0f + i * 0.55f);
            AddFmTone(buffer, startTime, length, freq * 0.98f, freq, 1.414f, partialGain, attack, decayCurve + i * 0.2f, modIndex: 1.5f);
        }
    }

    private static void AddSingingBlade(
        float[] buffer,
        float startTime,
        float length,
        float startPitchScale,
        float endPitchScale,
        float gain,
        float attack,
        float decayCurve)
    {
        for (int i = 0; i < SpiritBladePartials.Length; i++)
        {
            float f0 = SpiritBladePartials[i] * startPitchScale;
            float f1 = SpiritBladePartials[i] * endPitchScale;
            float partialGain = gain / (1.0f + i * 0.45f);
            AddFmTone(buffer, startTime, length, f0, f1, 1.618f, partialGain, attack, decayCurve + i * 0.25f, modIndex: 1.2f);
        }
    }

    private static AudioStreamWav FinalizeWav(float[] buffer, float targetPeak)
    {
        int fadeInSamples = Math.Min(buffer.Length / 4, MixRate / 1000); // ~1 ms
        for (int i = 0; i < fadeInSamples; i++)
        {
            buffer[i] *= i / (float)fadeInSamples;
        }

        int fadeOutSamples = Math.Min(buffer.Length / 3, (int)(MixRate * 0.018f)); // ~18 ms
        for (int i = 0; i < fadeOutSamples; i++)
        {
            int idx = buffer.Length - 1 - i;
            float t = i / (float)fadeOutSamples;
            buffer[idx] *= 0.5f * (1.0f - MathF.Cos(MathF.PI * t));
        }

        float peak = 0.0f;
        for (int i = 0; i < buffer.Length; i++)
        {
            float abs = MathF.Abs(buffer[i]);
            if (abs > peak)
            {
                peak = abs;
            }
        }

        byte[] pcm = new byte[buffer.Length * 2];
        if (peak > 1e-5f)
        {
            float scale = targetPeak / peak;
            float tanhNorm = 1.0f / MathF.Tanh(1.15f);
            for (int i = 0; i < buffer.Length; i++)
            {
                float normalized = buffer[i] * scale;
                float shaped = MathF.Tanh(normalized * 1.15f) * tanhNorm;
                short sample = (short)Math.Clamp(MathF.Round(shaped * 32767.0f), -32768.0f, 32767.0f);
                pcm[i * 2] = (byte)(sample & 0xFF);
                pcm[i * 2 + 1] = (byte)((sample >> 8) & 0xFF);
            }
        }

        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = MixRate,
            Stereo = false,
            LoopMode = AudioStreamWav.LoopModeEnum.Disabled,
            Data = pcm
        };
    }

    private static int ToSampleIndex(float seconds) => Math.Max(0, (int)MathF.Round(seconds * MixRate));

    private static int ToSampleCount(float seconds) => Math.Max(0, (int)MathF.Round(seconds * MixRate));

    private static float ExpSweep(float startFreq, float endFreq, float u)
    {
        float clampedU = Math.Clamp(u, 0.0f, 1.0f);
        float safeStart = Math.Max(16.0f, startFreq);
        float safeEnd = Math.Max(16.0f, endFreq);
        return Math.Clamp(safeStart * MathF.Pow(safeEnd / safeStart, clampedU), 16.0f, MixRate * 0.43f);
    }

    private static float AttackDecayEnvelope(float elapsed, float duration, float attack, float decayCurve)
    {
        if (elapsed < 0.0f || elapsed >= duration || duration <= 0.0f)
        {
            return 0.0f;
        }

        float env = 1.0f;
        if (attack > 0.0f && elapsed < attack)
        {
            env = elapsed / attack;
        }

        float decayDenom = Math.Max(1e-4f, duration - attack);
        float decayProgress = Math.Clamp((elapsed - attack) / decayDenom, 0.0f, 1.0f);
        return env * MathF.Pow(1.0f - decayProgress, decayCurve);
    }

    private static float WrapPhase(float phase) => phase - MathF.Floor(phase);

    private static float SampleWave(WaveShape shape, float phase) => shape switch
    {
        WaveShape.Sine => MathF.Sin(TwoPi * phase),
        WaveShape.Triangle => 4.0f * MathF.Abs(phase - 0.5f) - 1.0f,
        WaveShape.Sawtooth => 2.0f * (phase - MathF.Floor(phase + 0.5f)),
        _ => MathF.Sin(TwoPi * phase)
    };

    private enum WaveShape
    {
        Sine,
        Triangle,
        Sawtooth
    }

    private enum FilterTap
    {
        Low,
        Band,
        High
    }

    private struct NoiseRng
    {
        private uint _state;

        public NoiseRng(uint seed)
        {
            _state = seed == 0u ? 0x9E3779B9u : seed;
        }

        public float NextSigned()
        {
            uint x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return ((x >> 8) / 8388608.0f) - 1.0f;
        }
    }

    private struct SvfFilter
    {
        private float _low;
        private float _band;

        public float Process(float input, float cutoffHz, float q, FilterTap tap)
        {
            float clampedCutoff = Math.Clamp(cutoffHz, 20.0f, MixRate * 0.43f);
            float f = Math.Min(0.85f, 2.0f * MathF.Sin(MathF.PI * clampedCutoff / (MixRate * 4.0f)));
            float damp = Math.Clamp(1.0f / Math.Max(0.55f, q), 0.12f, 2.0f);

            float high = 0.0f;
            for (int pass = 0; pass < 4; pass++)
            {
                _low += f * _band;
                high = input - _low - damp * _band;
                _band += f * high;
            }

            return tap switch
            {
                FilterTap.Low => _low,
                FilterTap.Band => _band,
                FilterTap.High => high,
                _ => _low
            };
        }
    }
}

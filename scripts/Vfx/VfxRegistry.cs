using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace GodotTacticalRpg.Vfx;

/// <summary>
/// Thread-safe registry mapping spell VFX identifiers to concrete <see cref="VfxBaseEffect"/> factories,
/// discovered automatically via <see cref="VfxSpellAttribute"/> reflection or registered manually.
/// </summary>
public static class VfxRegistry
{
    private static readonly object SyncRoot = new();
    private static readonly Dictionary<string, Func<VfxBaseEffect>> Factories = new(StringComparer.OrdinalIgnoreCase);

    private static bool _initialized;

    public static IReadOnlyCollection<string> RegisteredIds
    {
        get
        {
            EnsureInitialized();
            lock (SyncRoot)
            {
                return Factories.Keys.ToArray();
            }
        }
    }

    public static void Register(string id, Func<VfxBaseEffect> factory)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("VFX id cannot be null or whitespace.", nameof(id));
        }

        ArgumentNullException.ThrowIfNull(factory);

        EnsureInitialized();
        lock (SyncRoot)
        {
            Factories[id.Trim()] = factory;
        }
    }

    public static VfxBaseEffect Create(string vfxId)
    {
        EnsureInitialized();
        if (!string.IsNullOrWhiteSpace(vfxId))
        {
            Func<VfxBaseEffect>? factory;
            lock (SyncRoot)
            {
                Factories.TryGetValue(vfxId.Trim(), out factory);
            }

            if (factory is not null)
            {
                return factory();
            }
        }

        return new FallbackSpellVfx();
    }

    public static bool HasCustomEffect(string vfxId)
    {
        if (string.IsNullOrWhiteSpace(vfxId))
        {
            return false;
        }

        EnsureInitialized();
        lock (SyncRoot)
        {
            return Factories.ContainsKey(vfxId.Trim());
        }
    }

    private static void EnsureInitialized()
    {
        if (_initialized)
        {
            return;
        }

        lock (SyncRoot)
        {
            if (_initialized)
            {
                return;
            }

            DiscoverEffectsLocked();
            _initialized = true;
        }
    }

    private static void DiscoverEffectsLocked()
    {
        Assembly assembly = typeof(VfxRegistry).Assembly;
        Type baseType = typeof(VfxBaseEffect);

        foreach (Type type in assembly.GetTypes())
        {
            if (type.IsAbstract || type.IsInterface || !baseType.IsAssignableFrom(type))
            {
                continue;
            }

            VfxSpellAttribute[] attributes = (VfxSpellAttribute[])type.GetCustomAttributes(typeof(VfxSpellAttribute), inherit: false);
            if (attributes.Length == 0)
            {
                continue;
            }

            if (type.GetConstructor(Type.EmptyTypes) is null)
            {
                continue;
            }

            Type capturedType = type;
            Func<VfxBaseEffect> factory = () => (VfxBaseEffect)Activator.CreateInstance(capturedType)!;

            foreach (VfxSpellAttribute attr in attributes)
            {
                if (!string.IsNullOrWhiteSpace(attr.Id))
                {
                    Factories.TryAdd(attr.Id.Trim(), factory);
                }
            }
        }
    }
}

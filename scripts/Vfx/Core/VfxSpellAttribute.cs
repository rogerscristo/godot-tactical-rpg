using System;

namespace GodotTacticalRpg.Vfx;

/// <summary>
/// Registers a <see cref="VfxBaseEffect"/> subclass against one or more spell IDs for reflection-based lookup.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = true)]
public sealed class VfxSpellAttribute : Attribute
{
    public string Id { get; }

    public VfxSpellAttribute(string id) => Id = id;
}

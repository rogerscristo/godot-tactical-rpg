using Godot;

namespace GodotTacticalRpg.Core;

/// <summary>
/// Horizontal-plane vector helpers.
/// </summary>
public static class VectorMath
{
    public static Vector3 RemoveY(Vector3 vector) => new(vector.X, 0.0f, vector.Z);

    public static float DistanceWithoutY(Vector3 a, Vector3 b) => RemoveY(a).DistanceTo(RemoveY(b));
}

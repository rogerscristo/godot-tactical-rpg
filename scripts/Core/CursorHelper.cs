using Godot;

namespace GodotTacticalRpg.Core;

/// <summary>
/// Helpers for switching the OS mouse cursor shape without redundant calls.
/// </summary>
public static class CursorHelper
{
    public static void SetMoveCursor()
    {
        if (Input.GetCurrentCursorShape() != Input.CursorShape.Move)
        {
            Input.SetDefaultCursorShape(Input.CursorShape.Move);
        }
    }

    public static void SetArrowCursor()
    {
        if (Input.GetCurrentCursorShape() != Input.CursorShape.Arrow)
        {
            Input.SetDefaultCursorShape(Input.CursorShape.Arrow);
        }
    }
}

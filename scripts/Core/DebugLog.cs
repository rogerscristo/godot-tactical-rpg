using System.Collections.Generic;
using Godot;

namespace GodotTacticalRpg.Core;

/// <summary>
/// Deduplicated, color-coded rich-text debug logger that avoids per-frame console spam.
/// </summary>
public static class DebugLog
{
    public static bool DebugEnabled { get; set; } = true;
    public static bool VisualDebug { get; set; } = false;

    private sealed class DebugEntry
    {
        public string Message { get; init; } = string.Empty;
        public string ColorHex { get; init; } = "FFFFFF";
        public bool IsBool { get; init; }
        public string TrueLabel { get; init; } = "TRUE";
        public string FalseLabel { get; init; } = "FALSE";
        public object? LastValue { get; set; }
        public bool HasValue { get; set; }
    }

    private static readonly Dictionary<string, DebugEntry> Entries = new()
    {
        ["participant_turn"] = new DebugEntry
        {
            Message = "[ --- Turn Update --- ] Switched participant: ",
            ColorHex = "FF00FF",
            IsBool = true,
            TrueLabel = "Player",
            FalseLabel = "Opponent"
        },
        ["turn_stage"] = new DebugEntry
        {
            Message = "-> Turn stage: ",
            ColorHex = "FFFF00"
        },
        ["pawn"] = new DebugEntry
        {
            Message = "[ Pawn ] New pawn selected: ",
            ColorHex = "00FF00"
        },
        ["cam"] = new DebugEntry
        {
            Message = "[ Camera ] Camera focuses on: ",
            ColorHex = "00FFFF"
        },
        ["player_can_act"] = new DebugEntry
        {
            Message = "[ Turn ] Can player act? ",
            ColorHex = "800080",
            IsBool = true,
            TrueLabel = "-> YES",
            FalseLabel = "-x NO"
        },
        ["nearest_target_found"] = new DebugEntry
        {
            Message = "[ AI ] Destination found: ",
            ColorHex = "FFA500"
        },
        ["nearest_target"] = new DebugEntry
        {
            Message = "[ AI ] Not moving. No nearest target found for ",
            ColorHex = "FF0000"
        },
        ["quad_snap"] = new DebugEntry
        {
            Message = "[ Camera ] Quadrant Snapping: ",
            ColorHex = "00FFFF",
            IsBool = true,
            TrueLabel = "Enabled (TRUE)",
            FalseLabel = "Disabled (FALSE)"
        },
        ["cam_rotating"] = new DebugEntry
        {
            Message = "[ Camera ] Camera Rotating: ",
            ColorHex = "00FFFF",
            IsBool = true,
            TrueLabel = "Enabled (TRUE)",
            FalseLabel = "Disabled (FALSE)"
        },
        ["in_free_look"] = new DebugEntry
        {
            Message = "[ Camera ] Free Look: ",
            ColorHex = "00FFFF",
            IsBool = true,
            TrueLabel = "Enabled (TRUE)",
            FalseLabel = "Disabled (FALSE)"
        },
        ["joystick_free_look"] = new DebugEntry
        {
            Message = "[ Gamepad ] Joystick Free Look: ",
            ColorHex = "00FFFF",
            IsBool = true,
            TrueLabel = "Enabled (TRUE)",
            FalseLabel = "Disabled (FALSE)"
        }
    };

    public static void LogNoSpam(string key, object? value)
    {
        if (!DebugEnabled || !Entries.TryGetValue(key, out DebugEntry? entry))
        {
            return;
        }

        if (entry.HasValue && Equals(entry.LastValue, value))
        {
            return;
        }

        entry.LastValue = value;
        entry.HasValue = true;

        string formatted = entry.IsBool && value is bool flag
            ? (flag ? entry.TrueLabel : entry.FalseLabel)
            : (value?.ToString() ?? "null");

        GD.PrintRich($"[color=#{entry.ColorHex}]{entry.Message}[i][u]{formatted}[/u][/i][/color]");
    }

    public static void ResetHistory()
    {
        foreach (DebugEntry entry in Entries.Values)
        {
            entry.LastValue = null;
            entry.HasValue = false;
        }
    }
}

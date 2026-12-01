using static Sts2Harness.RewardSnapshot;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

using static Sts2Harness.ModelExporter;
using static Sts2Harness.GameText;
using static Sts2Harness.GameAccess;
using static Sts2Harness.RequestArgs;

namespace Sts2Harness;

internal static class DebugSnapshot
{
    internal static Dictionary<string, object?> DebugState()
    {
        var executor = RunManager.Instance?.ActionExecutor;
        if (executor == null) return Err("no action executor");
        var player = Player0;

        // 房间链与 overlay 栈透视（多波次/嵌套房间排障）。
        List<string> overlayScreens = null;
        try
        {
            var stackField = typeof(MegaCrit.Sts2.Core.Nodes.Screens.Overlays.NOverlayStack)
                .GetField("_stack", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (MegaCrit.Sts2.Core.Nodes.Screens.Overlays.NOverlayStack.Instance != null && stackField != null)
            {
                var stack = stackField.GetValue(MegaCrit.Sts2.Core.Nodes.Screens.Overlays.NOverlayStack.Instance) as IEnumerable<GodotObject>;
                overlayScreens = stack?.Select(o => o?.GetType().Name).ToList();
            }
        }
        catch (Exception ex) { GD.PrintErr($"[Sts2Harness] debug overlay export: {ex.Message}"); }

        var room = RunSession.State?.CurrentRoom;
        return new Dictionary<string, object?>
        {
            ["type"] = "debug_state",
            ["executor_running"] = executor.IsRunning,
            ["executor_paused"] = executor.IsPaused,
            ["current_action"] = executor.CurrentlyRunningAction?.GetType().Name,
            ["current_action_full"] = executor.CurrentlyRunningAction?.ToString(),
            ["phase"] = player?.PlayerCombatState?.Phase.ToString(),
            ["combat_in_progress"] = CombatManager.Instance.IsInProgress,
            ["non_interactive"] = NonInteractiveMode.IsActive,
            ["room_count"] = RunSession.State?.CurrentRoomCount ?? 0,
            ["room_type"] = room?.RoomType.ToString(),
            ["room_encounter"] = (room as CombatRoom)?.Encounter?.Id?.ToString(),
            ["encounter_should_give_rewards"] = (room as CombatRoom)?.Encounter?.ShouldGiveRewards,
            ["room_pre_finished"] = (room as CombatRoom)?.IsPreFinished,
            ["overlay_screens"] = overlayScreens,
        };
    }
}

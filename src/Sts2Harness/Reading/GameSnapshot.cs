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

internal static class GameSnapshot
{
    internal static Dictionary<string, object?> GetState()
    {
        if (RunSession.State == null) return Err("no run active");
        var player = RunSession.State.Players.FirstOrDefault();
        bool mapOpen = MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapScreen.Instance?.IsOpen == true;

        var state = new Dictionary<string, object?>
        {
            ["type"] = "state",
            ["run"] = RunRulesSnapshot.ReadRun(),
            ["dominion"] = RunRulesSnapshot.ReadDominion(),
            ["act"] = RunSession.State.CurrentActIndex + 1,
            ["floor"] = RunSession.State.ActFloor,
            ["room_type"] = mapOpen ? "Map" : RunSession.State.CurrentRoom?.RoomType.ToString(),
            ["underlying_room_type"] = RunSession.State.CurrentRoom?.RoomType.ToString(),
            ["player"] = player == null ? null : new Dictionary<string, object?>
            {
                ["character"] = player.Character?.Id.Entry,
                ["hp"] = player.Creature?.CurrentHp ?? 0,
                ["max_hp"] = player.Creature?.MaxHp ?? 0,
                ["block"] = player.Creature?.Block ?? 0,
                ["gold"] = player.Gold,
                ["deck_size"] = player.Deck?.Cards?.Count ?? 0,
                ["relics"] = player.Relics.Select(ExportRelic).ToList(),
                ["potions"] = ExportPotionSlots(),
                ["potion_slots"] = player.MaxPotionCount,

            },
        };

        if (!mapOpen) RoomSnapshot.Attach(state);
        var pending = HarnessSelector.Pending;
        if (pending != null)
            state["card_select"] = new Dictionary<string, object?> {
                ["min"] = pending.MinSelect, ["max"] = pending.MaxSelect,
                ["kind"] = pending.Context.Kind, ["prompt"] = pending.Context.Prompt,
                ["source"] = pending.Context.Source, ["cancelable"] = pending.Context.Cancelable,
                ["options"] = pending.Options.Select((c, i) => ExportCardBrief(c, i)).ToList(),
            };
        if (HarnessSelector.Bundle != null)
            state["bundle_select"] = new Dictionary<string, object?> {
                ["bundles"] = HarnessSelector.Bundle.Bundles.Select((b, i) => new Dictionary<string, object?> {
                    ["index"] = i, ["cards"] = b.Select((c, j) => ExportCardBrief(c, j)).ToList() }).ToList() };
        if (CrystalDecision.Active != null) state["crystal_sphere"] = CrystalDecision.Read();
        if (RewardDecision.Pending != null) state["card_reward"] = RewardSnapshot.ExportCardReward(RewardDecision.Pending.Reward);
        var overlay = mapOpen ? null : MegaCrit.Sts2.Core.Nodes.Screens.Overlays.NOverlayStack.Instance?.Peek();
        if (overlay is MegaCrit.Sts2.Core.Nodes.Screens.NRewardsScreen rewards)
        {
            var skipped = SkippedRewardButtons(rewards);
            state["rewards_screen"] = new Dictionary<string, object?> {
                ["complete"] = rewards.IsComplete,
                ["can_proceed"] = MegaCrit.Sts2.Core.AutoSlay.Helpers.UiHelper.FindFirst<MegaCrit.Sts2.Core.Nodes.CommonUi.NProceedButton>(rewards)?.IsEnabled == true,
                ["rewards"] = MegaCrit.Sts2.Core.AutoSlay.Helpers.UiHelper
                    .FindAll<MegaCrit.Sts2.Core.Nodes.Rewards.NRewardButton>(rewards)
                    .Select((b, i) => ExportRewardButton(b, i, skipped.Contains(b))).ToList(),
            };
        }
        state["overlay_type"] = overlay?.GetType().Name;
        state["combat_in_progress"] = CombatManager.Instance.IsInProgress;
        state["loading"] = IsLoading;
        state["can_travel"] = MapNavigation.CanTravel(out var travelReason);
        state["travel_blocked_reason"] = travelReason;
        state["status"] = RewardDecision.Pending != null ? "card_reward" : HarnessSelector.Bundle != null ? "bundle_select" : pending != null ? "card_select" : overlay is MegaCrit.Sts2.Core.Nodes.Screens.NRewardsScreen
            ? "rewards" : CrystalDecision.Active != null ? "crystal_sphere" : overlay != null ? "unsupported_screen" : IsLoading ? "waiting" : mapOpen ? "map"
            : player.PlayerCombatState != null ? (InPlayPhase(player) ? "combat" : "waiting")
            : state.ContainsKey("shop") ? "shop" : state.ContainsKey("rest_site") ? "rest_site"
            : state.ContainsKey("event") ? "event" : "waiting";

        // 终局：死亡或胜利屏。权威读数是 RunManager.History。
        if (player?.Creature?.IsDead == true ||
            MegaCrit.Sts2.Core.Nodes.Screens.Overlays.NOverlayStack.Instance?.Peek()
                is MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen.NGameOverScreen)
        {
            var history = RunManager.Instance.History;
            state["status"] = "game_over";
            state["game_over"] = new Dictionary<string, object?>
            {
                ["victory"] = history?.Win ?? (RunSession.State.CurrentRoom?.IsVictoryRoom ?? false),
                ["seed"] = history?.Seed ?? RunSession.LastSeed,
                ["killed_by_encounter"] = history?.KilledByEncounter?.ToString(),
                ["killed_by_event"] = history?.KilledByEvent?.ToString(),
                ["act"] = RunSession.State.CurrentActIndex + 1,
                ["floor"] = RunSession.State.ActFloor,
            };
        }
        return state;
    }

}

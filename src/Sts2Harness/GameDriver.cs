using System;
using static Sts2Harness.MapSnapshot;
using static Sts2Harness.DebugSnapshot;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Debug;

using static Sts2Harness.RunSession;
using static Sts2Harness.GameSnapshot;
using static Sts2Harness.CombatSnapshot;
using static Sts2Harness.CodexSnapshot;
using static Sts2Harness.GameText;
using static Sts2Harness.MapCommands;
using static Sts2Harness.EventCommands;
using static Sts2Harness.RestCommands;
using static Sts2Harness.ShopCommands;
using static Sts2Harness.RewardCommands;
using static Sts2Harness.RoomFlow;
using static Sts2Harness.TreasureCommands;
using static Sts2Harness.RecoveryCommands;
using static Sts2Harness.SelectionCommands;
using static Sts2Harness.CombatCommands;
using static Sts2Harness.RequestArgs;

namespace Sts2Harness;

public static class GameDriver
{
    private static bool _paused;
    private static int _delayMs = 500;
    private static DateTime _lastAction;

    public static async Task<Dictionary<string, object?>> Handle(string cmd, JsonElement args)
    {
        if (!ModEntry.Testing && (cmd.StartsWith("debug_") || cmd is "give_rewards" or "load_checkpoint" or "save_checkpoint"))
            return Err("command requires an explicit test session");
        if (!ModEntry.Testing && cmd == "watch_control")
        {
            var delay = ArgInt(args, "delay_ms") ?? _delayMs;
            if (delay < 0 || delay > 10000) return Err("delay_ms must be 0..10000");
            _delayMs = delay;
            _paused = ArgBool(args, "paused") ?? _paused;
            return new() { ["paused"] = _paused, ["delay_ms"] = _delayMs };
        }
        if (!ModEntry.Testing && cmd != "ping" && !cmd.StartsWith("get_") && !cmd.StartsWith("inspect_"))
        {
            if (_paused) return Err("spectator paused player decisions");
            int remaining = _delayMs - (int)Math.Clamp((DateTime.UtcNow - _lastAction).TotalMilliseconds, 0, 10000);
            if (remaining > 0) await Task.Delay(remaining);
            _lastAction = DateTime.UtcNow;
        }
        switch (cmd)
        {
            case "ping":
                return new Dictionary<string, object?>
                {
                    ["type"] = "pong",
                    ["session_mode"] = ModEntry.Mode,
                    ["protocol_version"] = "0.3",
#if STS2_STABLE
                    ["dread_supported"] = false,
#else
                    ["dread_supported"] = true,
#endif
                    ["harness_version"] = ModEntry.Version,
                    ["game_version"] = ReleaseInfoManager.Instance.SemVer?.ToString() ?? "unknown",
                    ["patches_applied"] = HarnessPatches.Applied,
                };
            case "start_run":
                await StartRun(RunStartOptions.Parse(args));
                return GetState();
            case "get_state":
                return GetState();
            case "get_deck":
                return CardInspection.GetDeck();
            case "get_pile":
                return CardInspection.GetPile(ArgString(args, "pile"));
            case "inspect_card":
                return CardInspection.InspectCard(args);
            case "inspect_model":
                return ModelInspection.InspectModel(ArgString(args, "id"));
            case "get_codex":
                return GetCodex(ArgString(args, "character"));
            case "advance_dialogue":
                return await AdvanceDialogue();
            case "choose_event":
                return await ChooseEvent(ArgInt(args, "option_index") ?? -1);
            case "get_map":
                return GetMap();
            case "travel":
                return await Travel(ArgInt(args, "col") ?? -1, ArgInt(args, "row") ?? -1);
            case "get_combat":
                return GetCombat();
            case "play_card":
                return await PlayCard(args);
            case "end_turn":
                return await EndTurn();
            case "use_potion":
                return await UsePotion(args);
            case "discard_potion":
                return await DiscardPotion(args);
            case "debug_state":
                return DebugState();
            case "cancel_selection":
                return await CancelSelection();
            case "select_bundle":
                return await SelectBundle(ArgInt(args, "index") ?? -1);
            case "select_cards":
                return await SelectCards(args);
            case "pick_reward_card":
                return PickRewardCard(args);
            case "set_lang":
                return SetLang(ArgString(args, "lang") ?? "zhs");
            case "rest_option":
                return await RestOption(ArgInt(args, "index") ?? 0);
            case "leave":
                return await Leave();
            case "buy_card":
                return await BuyCard(args);
            case "buy_relic":
                return await BuyRelic(args);
            case "buy_potion":
                return await BuyPotion(args);
            case "remove_card":
                return await RemoveCard();
            case "crystal_set_tool":
                CrystalDecision.SetTool(ArgString(args, "tool"));
                return GetState();
            case "crystal_click":
                await CrystalDecision.Click(ArgInt(args, "x") ?? -1, ArgInt(args, "y") ?? -1);
                return GetState();
            case "crystal_proceed":
                await CrystalDecision.Proceed();
                return GetState();
            case "treasure_claim_relic":
                return await ClaimRelic(ArgInt(args, "index") ?? -1);
            case "treasure_open":
                return await TreasureOpen();
            case "debug_travel":
                return await DebugTravel(ArgInt(args, "col") ?? -1, ArgInt(args, "row") ?? -1);
            case "debug_console":
                return await DebugConsole(ArgString(args, "command"));
            case "debug_force_leave":
                return await ForceLeave();
            case "give_rewards":
            case "debug_give_rewards":
                return await GiveRewards();
            case "skip_rewards":
                return await SkipRewards();
            case "abandon":
                return Abandon();
            case "save_checkpoint":
                return SaveCheckpoint(ArgString(args, "path"));
            case "load_checkpoint":
                await LoadCheckpoint(ArgString(args, "path"));
                return GetState();
            case "take_reward":
                return await TakeReward(ArgInt(args, "index") ?? -1);
            case "proceed":
                return await Proceed();
            default:
                return new Dictionary<string, object?>
                {
                    ["type"] = "error",
                    ["message"] = $"unknown command: {cmd}",
                };
        }
    }

    public static void ScheduleQuit(int code)
    {
        GD.Print($"[Sts2Harness] quit(code={code})");
        MainThread.RunAsync(() =>
        {
            ((SceneTree)Engine.GetMainLoop()).Quit(code);
            return Task.CompletedTask;
        });
    }
}

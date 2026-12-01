using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

using static Sts2Harness.GameSnapshot;
using static Sts2Harness.GameAccess;
using static Sts2Harness.RequestArgs;

namespace Sts2Harness;

internal static class RecoveryCommands
{
    internal static async Task<Dictionary<string, object?>> DebugTravel(int col, int row)
    {
        var point = RunSession.State?.Map?.GetPoint(col, row);
        if (point == null) return Err("debug_travel: map point does not exist");
        GD.Print($"[Sts2Harness][RECOVERY] debug travel ({col},{row})");
        await RunManager.Instance.EnterMapCoord(point.coord);
        return GetState();
    }

    internal static async Task<Dictionary<string, object?>> GiveRewards()
    {
        if (RunSession.State?.CurrentRoom is not CombatRoom room)
            return Err("current room is not a combat room");
        if (MegaCrit.Sts2.Core.Nodes.Screens.Overlays.NOverlayStack.Instance?.Peek()
            is MegaCrit.Sts2.Core.Nodes.Screens.NRewardsScreen openScreen)
        {
            var existing = MegaCrit.Sts2.Core.AutoSlay.Helpers.UiHelper
                .FindAll<MegaCrit.Sts2.Core.Nodes.Rewards.NRewardButton>(openScreen);
            if (existing.Count > 0)
                return Err("rewards screen already open (with items — use take_reward)");
            // 空奖励屏（引擎空集变体）：强关后走补发。
            GD.Print("[Sts2Harness] give_rewards: removing empty rewards screen");
            MegaCrit.Sts2.Core.Nodes.Screens.Overlays.NOverlayStack.Instance.Remove(openScreen);
            await Task.Delay(300);
        }
        // 楔死态下 pcs 已拆但 combatState.Enemies 可能残留"僵尸活敌"（协议与内部
        // 状态不一致正是病症），战斗结束以驱动端观察为准，不做敌人门槛。

        // 多波次竞态下 CombatWon 不触发、win 序列楔死（MarkPreFinished 不落账）。
        // 绕开死掉的引擎流：直接构造新 RewardsSet 生成真实奖励并 Offer
        // （官方后端路径，推真屏，卡牌奖励走 selector）。
        var player = Player0;
        GD.Print($"[Sts2Harness][RECOVERY] give_rewards for {room.Encounter?.Id}");
        var set = new MegaCrit.Sts2.Core.Rewards.RewardsSet(player).WithRewardsFromRoom(room);
        var offerTask = set.Offer(); // 屏幕交互完成前挂起，不 await 到底
        for (int i = 0; i < 50; i++)
        {
            await Task.Delay(100);
            if (offerTask.IsFaulted)
            {
                GD.PrintErr($"[Sts2Harness] give_rewards offer faulted: {offerTask.Exception?.GetBaseException()}");
                return Err($"reward generation failed: {offerTask.Exception?.GetBaseException()?.Message}");
            }
            if (MegaCrit.Sts2.Core.Nodes.Screens.Overlays.NOverlayStack.Instance?.Peek()
                is MegaCrit.Sts2.Core.Nodes.Screens.NRewardsScreen)
            {
                break;
            }
        }
        return GetState();
    }
    internal static async Task<Dictionary<string, object?>> DebugConsole(string command)
    {
        if (string.IsNullOrWhiteSpace(command)) return Err("debug_console requires command");
        GD.Print($"[Sts2Harness][RECOVERY] console: {command}");
        string verb = command.Split(' ', 2)[0];
        if (verb is "event" or "room" or "fight") MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapScreen.Instance?.Close();
        var result = new MegaCrit.Sts2.Core.DevConsole.DevConsole(true).ProcessCommand(command);
        if (!result.success) return Err(result.msg);
        if (result.task != null) await GameAccess.AwaitDecisionOrCompletion(result.task);
        await GameAccess.WaitForActionExecutor();
        var state = GetState();
        state["debug_command"] = command;
        state["debug_message"] = result.msg;
        return state;
    }

    internal static async Task<Dictionary<string, object?>> ForceLeave()
    {
        if (RunSession.State == null) return Err("no run active");
        GD.Print("[Sts2Harness][RECOVERY] force leave");
        await RunManager.Instance.EnterRoom(new MegaCrit.Sts2.Core.Rooms.MapRoom());
        return GetState();
    }
}

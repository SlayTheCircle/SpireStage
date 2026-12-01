using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

using static Sts2Harness.GameSnapshot;
using static Sts2Harness.GameAccess;
using static Sts2Harness.RequestArgs;

namespace Sts2Harness;

internal static class EventCommands
{
    internal static async Task<Dictionary<string, object?>> ChooseEvent(int optionIndex)
    {
        if (RunSession.State?.CurrentRoom is not EventRoom) return Err("not in an event room");
        var localEvent = RunManager.Instance.EventSynchronizer?.GetLocalEvent();
        if (localEvent == null || localEvent.IsFinished) return Err("no active event options");
        if (HarnessSelector.HasPending || RewardDecision.Pending != null)
            return Err("finish the pending decision before choosing an event option");
        if (AncientDialogueSnapshot.HasMore) return Err("advance_dialogue before choosing the ancient's offer");
        var options = localEvent.CurrentOptions;
        if (optionIndex < 0 || optionIndex >= options.Count)
            return Err($"option_index out of range (0..{options.Count - 1})");

        if (options[optionIndex].IsLocked) return Err("event option is locked");
        var buttons = MegaCrit.Sts2.Core.Nodes.Rooms.NEventRoom.Instance.Layout.OptionButtons.ToList();
        if (optionIndex >= buttons.Count || !buttons[optionIndex].IsEnabled) return Err("event option is not ready");
        GD.Print($"[Sts2Harness] choose_event[{optionIndex}] event={localEvent.Id} key={options[optionIndex].TextKey}");
        // 建筑师最后的继续选项只剩视觉收尾。无专属对白的 mod 角色会在原版
        // TheArchitect.WinRun 的 Dialogue.EndAttackers 处空引用；headless 直接走
        // 原版胜利结算，保留此前的对白选择与真实战斗结果。
        if (localEvent.Id.Entry == "THE_ARCHITECT" && options[optionIndex].TextKey == "PROCEED")
        {
            await RunManager.Instance.WinRun();
            return GetState();
        }
        // sts2-cli 教训②：选项效果可能触发选牌挂起，await 到底会把响应阻塞到 Agent
        // 完成后续决议为止（表现为 choose_event 超时但实际生效）。触发后短暂观察，
        // 挂起出现或选项完成即返回，决策点由 get_state 承载。
        Task chosen;
        try
        {
            EventDecision.Begin(options[optionIndex]);
            try { await MegaCrit.Sts2.Core.AutoSlay.Helpers.UiHelper.Click(buttons[optionIndex]); }
            finally { chosen = EventDecision.End(); }
        }
        catch (Exception ex)
        {
            return Err($"event option failed: {ex.Message}");
        }
        await AwaitDecisionOrCompletion(chosen);
        await WaitForActionExecutor();
        return GetState();
    }
    internal static async Task<Dictionary<string, object?>> AdvanceDialogue()
    {
        if (!AncientDialogueSnapshot.HasMore) return Err("no ancient dialogue to advance");
        var layout = MegaCrit.Sts2.Core.Nodes.Rooms.NEventRoom.Instance.Layout;
        var hitbox = layout.GetNode<MegaCrit.Sts2.Core.Nodes.Events.NAncientDialogueHitbox>("%DialogueHitbox");
        await MegaCrit.Sts2.Core.AutoSlay.Helpers.UiHelper.Click(hitbox);
        return GetState();
    }
}

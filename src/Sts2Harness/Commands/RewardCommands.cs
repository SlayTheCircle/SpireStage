using System;
using MegaCrit.Sts2.Core.Models;
using static Sts2Harness.RewardSnapshot;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Runs;

using static Sts2Harness.GameSnapshot;
using static Sts2Harness.ModelExporter;
using static Sts2Harness.InstanceIds;
using static Sts2Harness.GameAccess;
using static Sts2Harness.RequestArgs;

namespace Sts2Harness;

internal static class RewardCommands
{
    internal static async Task<Dictionary<string, object?>> TakeReward(int index)
    {
        if (MegaCrit.Sts2.Core.Nodes.Screens.Overlays.NOverlayStack.Instance?.Peek()
            is not MegaCrit.Sts2.Core.Nodes.Screens.NRewardsScreen screen)
        {
            return Err("rewards screen not open");
        }
        var buttons = MegaCrit.Sts2.Core.AutoSlay.Helpers.UiHelper
            .FindAll<MegaCrit.Sts2.Core.Nodes.Rewards.NRewardButton>(screen);
        if (index < 0 || index >= buttons.Count)
            return Err($"reward index out of range (0..{buttons.Count - 1})");
        // 与 get_state 的 rewards 导出同序（全量按钮），避免禁用项造成索引错位。
        var button = buttons[index];
        if (SkippedRewardButtons(screen).Contains(button))
            return Err($"reward {index} ({button.Reward?.GetType().Name}) already skipped — 处理其余奖励，或 proceed/skip_rewards 离开");
        if (!button.IsEnabled)
            return Err($"reward {index} ({button.Reward?.GetType().Name}) is not enabled");
        // 首次领取须先声明选择；重掷后的异步选择由 RewardDecision 挂起。
        if (button.Reward is MegaCrit.Sts2.Core.Rewards.CardReward && !RewardDecision.HasChoice((MegaCrit.Sts2.Core.Rewards.CardReward)button.Reward))
            return Err($"reward {index} is a CardReward — 先 pick_reward_card {{card: uid|id 或 skip:true}} 预注册决策，再 take_reward");
        if (button.Reward is MegaCrit.Sts2.Core.Rewards.PotionReward && !(Player0?.HasOpenPotionSlots ?? false))
            return Err("potion slots full — discard a potion (discard_potion) or skip");
        GD.Print($"[Sts2Harness] take_reward[{index}] {button.Reward?.GetType().Name}");
        await MegaCrit.Sts2.Core.AutoSlay.Helpers.UiHelper.Click(button);
        if (button.Reward is MegaCrit.Sts2.Core.Rewards.CardReward && RewardDecision.ActiveTask != null)
            await GameAccess.AwaitDecisionOrCompletion(RewardDecision.ActiveTask);
        await Task.Yield();
        return GetState();
    }

    internal static Dictionary<string, object?> PickRewardCard(JsonElement args)
    {
        var reward = FindCardReward(args);
        var cards = reward.Cards.ToList();
        string alternative = ArgBool(args, "skip") == true ? "Skip" : ArgString(args, "alternative");
        CardModel card = null;
        if (alternative != null)
        {
            var alternatives = RewardDecision.Pending?.Reward == reward
                ? RewardDecision.Pending.Alternatives : MegaCrit.Sts2.Core.Entities.CardRewardAlternatives.CardRewardAlternative.Generate(reward);
            if (!alternatives.Any(a => a.OptionId.Equals(alternative, StringComparison.OrdinalIgnoreCase)))
                return Err("reward alternative is unavailable");
            if (alternative.Equals("REROLL", StringComparison.OrdinalIgnoreCase) && !reward.CanReroll)
                return Err("reward has already been rerolled");
        }
        else
        {
            try { card = ResolveCardArg(args, cards); }
            catch (ArgumentException ex) { return Err(ex.Message); }
        }
        bool resolving = RewardDecision.Pending?.Reward == reward;
        RewardDecision.Choose(reward, card, alternative);
        return resolving ? GetState() : new() { ["type"] = "ok", ["predeclared"] = alternative ?? card.Id.ToString() };
    }

    private static MegaCrit.Sts2.Core.Rewards.CardReward FindCardReward(JsonElement args)
    {
        int? index = ArgInt(args, "reward_index");
        if (RewardDecision.Pending != null && !index.HasValue) return RewardDecision.Pending.Reward;
        if (MegaCrit.Sts2.Core.Nodes.Screens.Overlays.NOverlayStack.Instance?.Peek()
            is not MegaCrit.Sts2.Core.Nodes.Screens.NRewardsScreen screen)
            throw new ArgumentException("rewards screen not open");
        var buttons = MegaCrit.Sts2.Core.AutoSlay.Helpers.UiHelper
            .FindAll<MegaCrit.Sts2.Core.Nodes.Rewards.NRewardButton>(screen);
        if (index.HasValue && index >= 0 && index < buttons.Count
            && buttons[index.Value].Reward is MegaCrit.Sts2.Core.Rewards.CardReward selected)
        {
            if (RewardDecision.Pending != null && RewardDecision.Pending.Reward != selected)
                throw new ArgumentException("another card reward is awaiting a choice");
            if (RewardDecision.Pending?.Reward == selected) return selected;
            if (!buttons[index.Value].IsEnabled || SkippedRewardButtons(screen).Contains(buttons[index.Value]))
                throw new ArgumentException("card reward is no longer available");
            return selected;
        }
        if (index.HasValue) throw new ArgumentException("reward_index is not a card reward");
        var skipped = SkippedRewardButtons(screen);
        var candidates = buttons.Where(b => b.IsEnabled && !skipped.Contains(b)).Select(b => b.Reward)
            .OfType<MegaCrit.Sts2.Core.Rewards.CardReward>().ToList();
        if (candidates.Count != 1) throw new ArgumentException("specify reward_index when multiple card rewards are present");
        return candidates[0];
    }

    internal static async Task<Dictionary<string, object?>> SkipRewards() => await RoomFlow.Proceed(allowSkip: true);
}

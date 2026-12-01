using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Rewards;
using static Sts2Harness.GameText;
using static Sts2Harness.ModelExporter;
using static Sts2Harness.GameAccess;

namespace Sts2Harness;

internal static class RewardSnapshot
{
    private static System.Reflection.FieldInfo _skippedButtonsField;
    internal static HashSet<Godot.Control> SkippedRewardButtons(
        MegaCrit.Sts2.Core.Nodes.Screens.NRewardsScreen screen)
    {
        _skippedButtonsField ??= typeof(MegaCrit.Sts2.Core.Nodes.Screens.NRewardsScreen)
            .GetField("_skippedRewardButtons",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var list = _skippedButtonsField?.GetValue(screen) as List<Godot.Control>;
        return list == null ? new HashSet<Godot.Control>() : new HashSet<Godot.Control>(list);
    }

    internal static Dictionary<string, object?> ExportRewardButton(
        MegaCrit.Sts2.Core.Nodes.Rewards.NRewardButton b, int index, bool skipped)
    {
        try
        {
            var reward = new Dictionary<string, object?>
            {
                ["index"] = index,
                ["type"] = b.Reward?.GetType().Name,
                ["enabled"] = b.IsEnabled,
                ["skipped"] = skipped,
                ["description"] = TryFormatted(b.Reward.Description),
            };
            if (b.Reward is MegaCrit.Sts2.Core.Rewards.CardReward cr && cr.Cards != null)
            {
                foreach (var field in ExportCardReward(cr)) reward[field.Key] = field.Value;
            }
            if (b.Reward is GoldReward gold) reward["amount"] = gold.Amount;
            if (b.Reward is RelicReward relic) reward["relic"] = ExportRelic(relic.Relic);
            if (b.Reward is PotionReward potion) reward["potion"] = ExportPotion(potion.Potion, owned: false);
            if (b.Reward is MegaCrit.Sts2.Core.Rewards.PotionReward)
            {
                // AutoSlay 同款检查：无空药水位时点击无效，驱动会无限重试。
                reward["can_take"] = Player0?.HasOpenPotionSlots ?? false;
            }
            return reward;
        }
        catch (System.Exception ex)
        {
            return new() { ["index"] = index, ["type"] = b.Reward?.GetType().Name, ["export_error"] = ex.Message };
        }
    }
    internal static Dictionary<string, object?> ExportCardReward(CardReward reward)
    {
        var alternatives = RewardDecision.Pending?.Reward == reward ? RewardDecision.Pending.Alternatives
            : MegaCrit.Sts2.Core.Entities.CardRewardAlternatives.CardRewardAlternative.Generate(reward);
        return new() {
            ["cards"] = reward.Cards.Select((c, i) => ExportCardBrief(c, i)).ToList(),
            ["can_skip"] = reward.CanSkip, ["can_reroll"] = reward.CanReroll,
            ["alternatives"] = alternatives.Select(a => new Dictionary<string, object?> {
                ["id"] = a.OptionId, ["name"] = TryFormatted(a.Title),
                ["enabled"] = !a.OptionId.Equals("REROLL", System.StringComparison.OrdinalIgnoreCase) || reward.CanReroll,
            }).ToList(),
        };
    }
}

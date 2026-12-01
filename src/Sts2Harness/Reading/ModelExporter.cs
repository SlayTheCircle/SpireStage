using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Potions;
using static Sts2Harness.HoverTipExporter;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

using static Sts2Harness.GameText;
using static Sts2Harness.InstanceIds;
using static Sts2Harness.GameAccess;

namespace Sts2Harness;

internal static class ModelExporter
{
    private static readonly HashSet<string> StatMainKeys = new()
    {
        "damage", "block", "cards", "energy", "repeat", "heal", "gold", "hploss", "maxhp",
    };



    internal static List<Dictionary<string, object?>> ExportPowers(IEnumerable<PowerModel> powers) =>
        powers?.Where(pw => pw.IsVisible).Select(pw =>
        {
            // Native tips bind Amount, owner, target and dynamic variables exactly as the UI does.
            var tips = ExportHoverTips(pw.HoverTips);
            var primary = tips.FirstOrDefault();
            return new Dictionary<string, object?> {
                ["id"] = pw.Id.ToString(), ["name"] = primary?.GetValueOrDefault("title"),
                ["description"] = primary?.GetValueOrDefault("description"), ["amount"] = pw.Amount,
                ["display_amount"] = pw.DisplayAmount, ["hover_tips"] = tips,
            };
        }).ToList();

    internal static (Dictionary<string, object?> Stats, Dictionary<string, object?> StatsBase) BuildCardStats(CardModel c)
    {
        var stats = new Dictionary<string, object?>();
        var statsBase = new Dictionary<string, object?>();
        try
        {
            c.DynamicVars.ClearPreview();
            c.UpdateDynamicVarPreview(CardPreviewMode.Normal, c.CurrentTarget, c.DynamicVars);
            foreach (var dv in c.DynamicVars.Values)
            {
                string key = dv.Name.ToLowerInvariant();
                statsBase[key] = (int)dv.PreviewValue;
                // 结算型变量后写覆盖同名组件；普通组件仅标准主值兜底进 stats
                if (dv is MegaCrit.Sts2.Core.Localization.DynamicVars.CalculatedVar)
                {
                    stats[key] = (int)dv.PreviewValue;
                }
                else if (StatMainKeys.Contains(key))
                {
                    stats.TryAdd(key, (int)dv.PreviewValue);
                }
            }
            if (statsBase.TryGetValue("calculateddamage", out var cd)) stats["damage"] = cd;
            if (statsBase.TryGetValue("calculatedblock", out var cb)) stats["block"] = cb;
            c.DynamicVars.ClearPreview();
        }
        finally { c.DynamicVars.ClearPreview(); }
        return (stats, statsBase);
    }

    internal static Dictionary<string, object?> ExportCardBrief(CardModel c, int index) => ExportCard(c, index);

    internal static Dictionary<string, object?> ExportCard(CardModel c, int index = 0,
        PileType? pile = null, bool includeTips = true, bool includeUid = true)
    {
        var (stats, statsBase) = BuildCardStats(c);
        var row = new Dictionary<string, object?>
        {
            ["index"] = index, ["id"] = c.Id.ToString(), ["name"] = StripBbCode(c.Title),
            ["description"] = CardDescription(c, pile ?? c.Pile?.Type ?? PileType.None),
            ["cost"] = c.EnergyCost.GetResolved(), ["costs_x"] = c.EnergyCost.CostsX,
            ["star_cost"] = System.Math.Max(0, c.CombatState == null ? c.CurrentStarCost : c.GetStarCostWithModifiers()), ["has_star_cost"] = c.CurrentStarCost >= 0 || c.HasStarCostX, ["stars_x"] = c.HasStarCostX,
            ["type"] = c.Type.ToString(), ["rarity"] = c.Rarity.ToString(),
            ["target_type"] = c.TargetType.ToString(), ["upgrade_level"] = c.CurrentUpgradeLevel,
            ["can_upgrade"] = c.IsUpgradable, ["keywords"] = c.Keywords.Select(k => k.ToString()).ToList(),
            ["stats"] = stats, ["stats_base"] = statsBase,
        };
        if (includeUid) row["uid"] = UidOf(c);
        if (c.Pile?.Type == PileType.Hand)
        {
            row["can_play"] = c.CanPlay(out var reason, out var preventer);
            row["unplayable_reason"] = reason.ToString();
            row["prevented_by"] = preventer?.Id.ToString();
        }
        if (c.Enchantment != null)
            row["enchantment"] = new Dictionary<string, object?> {
                ["id"] = c.Enchantment.Id.ToString(), ["name"] = TryFormatted(c.Enchantment.Title),
                ["amount"] = c.Enchantment.Amount, ["description"] = TryFormatted(c.Enchantment.DynamicDescription) };
        if (c.Affliction != null)
            row["affliction"] = new Dictionary<string, object?> {
                ["id"] = c.Affliction.Id.ToString(), ["name"] = TryFormatted(c.Affliction.Title),
                ["amount"] = c.Affliction.Amount, ["description"] = TryFormatted(c.Affliction.DynamicDescription) };
        if (includeTips) row["hover_tips"] = ExportHoverTips(c.HoverTips);
        return row;
    }

    internal static Dictionary<string, object?> ExportRelic(RelicModel relic) => new()
    {
        ["id"] = relic.Id.ToString(), ["name"] = TryFormatted(relic.Title),
        ["description"] = TryFormatted(relic.DynamicDescription), ["rarity"] = relic.Rarity.ToString(),
        ["show_counter"] = relic.IsMutable && relic.Owner != null && relic.ShowCounter,
        ["counter"] = relic.IsMutable && relic.Owner != null ? relic.DisplayAmount : null,
        ["status"] = relic.Status.ToString(), ["hover_tips"] = ExportHoverTips(relic.HoverTips),
    };

    internal static bool CanUsePotion(PotionModel potion) => potion.Usage is not (PotionUsage.Automatic or PotionUsage.None)
        && !potion.IsQueued && potion.Owner?.CanUseOrRemovePotions == true && potion.PassesCustomUsabilityCheck
        && HarnessSelector.Pending == null
        && (potion.Usage == PotionUsage.AnyTime || (CombatManager.Instance.IsInProgress
            && GameAccess.InPlayPhase(potion.Owner) && !CombatManager.Instance.PlayerActionsDisabled));

    internal static Dictionary<string, object?> ExportPotion(PotionModel potion, int index = 0, bool owned = true)
    {
        var row = new Dictionary<string, object?> {
            ["index"] = index, ["id"] = potion.Id.ToString(), ["name"] = TryFormatted(potion.Title),
            ["description"] = PotionDescription(potion), ["rarity"] = potion.Rarity.ToString(),
            ["usage"] = potion.Usage.ToString(), ["target_type"] = potion.TargetType.ToString(),
            ["hover_tips"] = ExportHoverTips(potion.HoverTips),
        };
        if (owned) { row["uid"] = UidOf(potion); row["can_use"] = CanUsePotion(potion); }
        return row;
    }

    internal static List<Dictionary<string, object?>> ExportPotionSlots() => Player0.PotionSlots
        .Select((p, i) => p == null ? new Dictionary<string, object?> { ["index"] = i, ["empty"] = true } : ExportPotion(p, i))
        .ToList();
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using static Sts2Harness.ModelExporter;
using static Sts2Harness.GameAccess;
using static Sts2Harness.RequestArgs;

namespace Sts2Harness;

internal static class CardInspection
{
    internal static Dictionary<string, object?> GetDeck()
    {
        if (Player0 == null) return Err("no run active");
        return new() { ["type"] = "deck", ["cards"] = Player0.Deck.Cards.Select((c, i) => ExportCard(c, i, PileType.Deck)).ToList() };
    }

    internal static Dictionary<string, object?> GetPile(string name)
    {
        if (Player0?.PlayerCombatState == null) return Err("not in combat");
        var pcs = Player0.PlayerCombatState;
        CardPile pile = name switch { "draw" => pcs.DrawPile, "discard" => pcs.DiscardPile, "exhaust" => pcs.ExhaustPile, _ => null };
        if (pile == null) return Err("pile must be draw, discard or exhaust");
        var cards = pile.Cards.ToList();
        if (name == "draw") cards.Sort((a, b) => a.Rarity != b.Rarity ? a.Rarity.CompareTo(b.Rarity) : string.Compare(a.Id.Entry, b.Id.Entry, StringComparison.Ordinal));
        return new() { ["type"] = "pile", ["pile"] = name, ["cards"] = cards.Select((c, i) => ExportCard(c, i, pile.Type)).ToList() };
    }

    internal static Dictionary<string, object?> InspectCard(JsonElement args)
    {
        var pool = KnownCards().Distinct().ToList();
        CardModel card;
        try { card = InstanceIds.ResolveCardArg(args, pool); }
        catch (ArgumentException ex) { return Err(ex.Message); }
        var result = new Dictionary<string, object?> { ["type"] = "card_inspection", ["card"] = ExportCard(card) };
        if (ArgString(args, "preview") == "upgrade")
        {
            if (!card.IsUpgradable) return Err("card cannot be upgraded");
            result["upgraded"] = UpgradePreview(card);
        }
        if (ArgString(args, "preview") == "enchant")
        {
            var context = HarnessSelector.Pending?.Context;
            if (context?.Enchantment == null || !HarnessSelector.Pending.Options.Contains(card))
                return Err("enchant preview requires the current enchantment selection");
            result["enchanted"] = EnchantPreview(card, context.Enchantment, context.EnchantmentAmount);
        }
        if (ArgString(args, "preview") == "transform")
        {
            var context = HarnessSelector.Pending?.Context;
            if (context?.Kind != "transform" || !HarnessSelector.Pending.Options.Contains(card))
                return Err("transform preview requires the current transformation selection");
            var transformation = context.Transformation?.Invoke(card) ?? new CardTransformation(card);
            result["transformation"] = new Dictionary<string, object?> {
                ["replacement"] = transformation.Replacement == null ? null : ExportCard(transformation.Replacement, includeUid: false),
                ["options"] = transformation.ReplacementOptions?.Select(c => ExportCard(c, includeUid: false)).ToList(),
                ["random"] = transformation.Replacement == null,
            };
        }
        return result;
    }

    internal static Dictionary<string, object?> EnchantPreview(CardModel card, EnchantmentModel enchantment, int amount)
    {
        var copy = (CardModel)card.ClonePreservingMutability();
        var effect = enchantment.IsMutable ? (EnchantmentModel)enchantment.ClonePreservingMutability() : enchantment.ToMutable();
        copy.EnchantInternal(effect, amount); copy.IsEnchantmentPreview = true;
        effect.ModifyCard();
        return ExportCard(copy, includeUid: false);
    }

    internal static Dictionary<string, object?> UpgradePreview(CardModel card)
    {
        // Same model clone/upgrade as NUpgradePreview, without registering a preview in run/combat state.
        var copy = card.IsMutable ? (CardModel)card.ClonePreservingMutability() : card.ToMutable();
        copy.UpgradeInternal();
        copy.UpgradePreviewType = card.Pile?.IsCombatPile == true ? CardUpgradePreviewType.Combat : CardUpgradePreviewType.Deck;
        return ExportCard(copy, includeUid: false);
    }

    private static IEnumerable<CardModel> KnownCards()
    {
        if (Player0 == null) return Enumerable.Empty<CardModel>();
        var cards = Player0.Deck.Cards.AsEnumerable();
        var pcs = Player0.PlayerCombatState;
        if (pcs != null) cards = cards.Concat(pcs.Hand.Cards).Concat(pcs.DrawPile.Cards).Concat(pcs.DiscardPile.Cards).Concat(pcs.ExhaustPile.Cards);
        if (HarnessSelector.Pending != null) cards = cards.Concat(HarnessSelector.Pending.Options);
        var inv = ShopContext.ShopInventory();
        if (inv != null) cards = cards.Concat(inv.CharacterCardEntries.Concat(inv.ColorlessCardEntries)
            .Where(e => e.IsStocked).Select(e => e.CreationResult.Card));
        var screen = MegaCrit.Sts2.Core.Nodes.Screens.Overlays.NOverlayStack.Instance?.Peek();
        if (screen is MegaCrit.Sts2.Core.Nodes.Screens.NRewardsScreen rewards)
            cards = cards.Concat(MegaCrit.Sts2.Core.AutoSlay.Helpers.UiHelper.FindAll<MegaCrit.Sts2.Core.Nodes.Rewards.NRewardButton>(rewards)
                .Select(b => b.Reward).OfType<MegaCrit.Sts2.Core.Rewards.CardReward>().SelectMany(r => r.Cards));
        return cards;
    }
}

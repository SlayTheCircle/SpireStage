using static Sts2Harness.ShopContext;
using MegaCrit.Sts2.Core.Runs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Rooms;

using static Sts2Harness.GameSnapshot;
using static Sts2Harness.GameAccess;
using static Sts2Harness.RequestArgs;

namespace Sts2Harness;

internal static class ShopCommands
{
    internal static int ResolveShopIndex(JsonElement args, string key, Func<int, string> idOf, int count)
    {
        string id = ArgString(args, key);
        if (!string.IsNullOrEmpty(id))
        {
            var matches = Enumerable.Range(0, count).Where(i => idOf(i) == id).ToList();
            if (matches.Count == 0) throw new ArgumentException($"no shop entry matching '{id}'");
            if (matches.Count > 1) throw new ArgumentException($"'{id}' matches {matches.Count} entries — use 'index'");
            return matches[0];
        }
        int? idx = ArgInt(args, "index");
        if (idx.HasValue && idx.Value >= 0 && idx.Value < count) return idx.Value;
        throw new ArgumentException($"need '{key}' (id) or 'index'");
    }

    internal static async Task<Dictionary<string, object?>> BuyCard(JsonElement args)
    {
        var inv = ShopInventory();
        if (inv == null) return Err("not in a shop");
        var entries = inv.CharacterCardEntries.Concat(inv.ColorlessCardEntries).ToList();
        int index;
        try { index = ResolveShopIndex(args, "card", i => entries[i].CreationResult?.Card?.Id.ToString(), entries.Count); }
        catch (ArgumentException ex) { return Err(ex.Message); }
        var entry = entries[index];
        if (!entry.IsStocked) return Err("card already purchased");
        if (Player0.Gold < entry.Cost) return Err($"not enough gold ({Player0.Gold} < {entry.Cost})");
        GD.Print($"[Sts2Harness] buy_card[{index}] {entry.Cost}g");
#if STS2_STABLE
        await PurchaseWithPendingWatch(() => entry.OnTryPurchaseWrapper(inv));
#else
        await PurchaseWithPendingWatch(() => RunManager.Instance.MerchantSynchronizer.PurchaseLocalEntry(entry));
#endif
        return GetState();
    }

    internal static async Task<Dictionary<string, object?>> BuyRelic(JsonElement args)
    {
        var inv = ShopInventory();
        if (inv == null) return Err("not in a shop");
        var entries = inv.RelicEntries;
        int index;
        try { index = ResolveShopIndex(args, "relic", i => entries[i].Model?.Id.ToString(), entries.Count); }
        catch (ArgumentException ex) { return Err(ex.Message); }
        var entry = entries[index];
        if (!entry.IsStocked) return Err("relic already purchased");
        if (Player0.Gold < entry.Cost) return Err($"not enough gold ({Player0.Gold} < {entry.Cost})");
        GD.Print($"[Sts2Harness] buy_relic[{index}] {entry.Cost}g");
        // 拾取效果可能触发选牌（如奇福袋附魔）——早返回模式。
#if STS2_STABLE
        await PurchaseWithPendingWatch(() => entry.OnTryPurchaseWrapper(inv));
#else
        await PurchaseWithPendingWatch(() => RunManager.Instance.MerchantSynchronizer.PurchaseLocalEntry(entry));
#endif
        return GetState();
    }

    internal static async Task<Dictionary<string, object?>> BuyPotion(JsonElement args)
    {
        var inv = ShopInventory();
        if (inv == null) return Err("not in a shop");
        var entries = inv.PotionEntries;
        int index;
        try { index = ResolveShopIndex(args, "potion", i => entries[i].Model?.Id.ToString(), entries.Count); }
        catch (ArgumentException ex) { return Err(ex.Message); }
        var entry = entries[index];
        if (!entry.IsStocked) return Err("potion already purchased");
        if (!Player0.HasOpenPotionSlots) return Err("potion slots full — discard a potion first");
        if (Player0.Gold < entry.Cost) return Err($"not enough gold ({Player0.Gold} < {entry.Cost})");
        GD.Print($"[Sts2Harness] buy_potion[{index}] {entry.Cost}g");
#if STS2_STABLE
        await entry.OnTryPurchaseWrapper(inv);
#else
        await RunManager.Instance.MerchantSynchronizer.PurchaseLocalEntry(entry);
#endif
        return GetState();
    }

    internal static async Task<Dictionary<string, object?>> RemoveCard()
    {
        var inv = ShopInventory();
        if (inv == null) return Err("not in a shop");
        var removal = inv.CardRemovalEntry;
        if (removal == null) return Err("no card removal available");
        if (Player0.Gold < removal.Cost) return Err($"not enough gold ({Player0.Gold} < {removal.Cost})");
        GD.Print($"[Sts2Harness] remove_card {removal.Cost}g");
#if STS2_STABLE
        await PurchaseWithPendingWatch(() => removal.OnTryPurchaseWrapper(inv));
#else
        await PurchaseWithPendingWatch(() => RunManager.Instance.MerchantSynchronizer.PurchaseLocalEntry(removal));
#endif
        return GetState();
    }

    internal static async Task PurchaseWithPendingWatch(Func<Task> purchase)
    {
        await AwaitDecisionOrCompletion(purchase());
        await WaitForActionExecutor();
    }

}

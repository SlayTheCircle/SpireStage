using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace Sts2Harness;

[HarmonyPatch]
internal static class SelectionContextPatches
{
    private static readonly HashSet<string> Entries = new() {
        "FromChooseACardScreen", "FromSimpleGridForRewards", "FromSimpleGrid", "FromCombatPile",
        "FromDeckForUpgrade", "FromDeckForTransformation", "FromDeckForEnchantment", "FromDeckForRemoval",
        "FromDeckGeneric", "FromHand", "FromHandForDiscard", "FromHandForUpgrade",
    };

    private static IEnumerable<MethodBase> TargetMethods() => typeof(CardSelectCmd).GetMethods()
        .Where(m => Entries.Contains(m.Name));

    private static void Prefix(MethodBase __originalMethod, object[] __args, out HarnessSelector.SelectionContext __state)
    {
        __state = HarnessSelector.Context;
        var context = new HarnessSelector.SelectionContext();
        var parameters = __originalMethod.GetParameters();
        for (int i = 0; i < parameters.Length; i++)
        {
            if (__args[i] is CardSelectorPrefs prefs)
            {
                context.Prompt = GameText.TryFormatted(prefs.Prompt);
                context.Cancelable = prefs.Cancelable;
                context.Kind = prefs.Prompt?.LocEntryKey?.Replace("TO_", "").ToLowerInvariant() ?? "select";
            }
            if (parameters[i].Name == "source" && __args[i] is AbstractModel source) context.Source = source.Id.ToString();
            if (parameters[i].Name == "enchantment") context.Enchantment = __args[i] as EnchantmentModel;
            if (parameters[i].Name == "cardToTransformation") context.Transformation = __args[i] as Func<CardModel, CardTransformation>;
            if (parameters[i].Name == "amount" && __args[i] is int amount) context.EnchantmentAmount = amount;
            if (parameters[i].Name == "canSkip" && __args[i] is bool canSkip) context.MinOverride = canSkip ? 0 : 1;
        }
        if (__originalMethod.Name.Contains("Upgrade")) context.Kind = "upgrade";
        if (__originalMethod.Name.Contains("Enchantment")) context.Kind = "enchant";
        if (__originalMethod.Name.Contains("Transformation")) context.Kind = "transform";
        if (__originalMethod.Name.Contains("Removal")) context.Kind = "remove";
        if (__originalMethod.Name == "FromHandForDiscard") context.Kind = "discard";
        if (__originalMethod.Name == "FromHand" && __state?.Kind == "discard") context.Kind = "discard";
        HarnessSelector.Context = context;
    }

    private static void Postfix(HarnessSelector.SelectionContext __state) => HarnessSelector.Context = __state;
}

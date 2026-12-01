using System.Collections.Generic;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Rewards;

namespace Sts2Harness;

[HarmonyPatch(typeof(CardReward), "OnSelect")]
internal static class RewardOwnerPatch
{
    private static void Prefix(CardReward __instance, out CardReward __state)
    { __state = RewardDecision.StartingReward; RewardDecision.StartingReward = __instance; }
    private static void Postfix(Task<bool> __result, CardReward __state)
    { RewardDecision.ActiveTask = __result; RewardDecision.StartingReward = __state; }
}

[HarmonyPatch(typeof(NCardRewardSelectionScreen), "ShowScreen")]
internal static class RewardViewPatch
{
    private static bool Prefix(IReadOnlyList<CardCreationResult> options, IReadOnlyList<CardRewardAlternative> extraOptions,
        ref NCardRewardSelectionScreen __result)
    {
        if (!ModEntry.Testing) return true;
        __result = RewardDecision.Create(options, extraOptions);
        return false;
    }

    private static void Postfix(IReadOnlyList<CardCreationResult> options, IReadOnlyList<CardRewardAlternative> extraOptions,
        NCardRewardSelectionScreen __result)
    {
        if (!ModEntry.Testing && __result != null) RewardDecision.TrackVisible(__result, options, extraOptions);
    }
}

[HarmonyPatch(typeof(NCardRewardSelectionScreen), "OptionSelected")]
internal static class RewardWaitPatch
{
    private static bool Prefix(NCardRewardSelectionScreen __instance, ref Task<int?> __result)
    {
        if (!RewardDecision.IsTracked(__instance)) return true;
        __result = RewardDecision.Wait(__instance); return false;
    }
}

[HarmonyPatch(typeof(NCardRewardSelectionScreen), "RefreshOptions")]
internal static class RewardRefreshPatch
{
    private static bool Prefix(NCardRewardSelectionScreen __instance, IReadOnlyList<CardCreationResult> options)
    {
        if (!RewardDecision.IsTracked(__instance)) return true;
        RewardDecision.Refresh(__instance, options); return !ModEntry.Testing;
    }
}

[HarmonyPatch(typeof(NCardRewardSelectionScreen), "GetCardHolder")]
internal static class RewardCardHolderPatch
{
    private static bool Prefix(NCardRewardSelectionScreen __instance, ref NCardHolder __result)
    {
        if (!RewardDecision.IsDetached(__instance)) return true;
        __result = null; return false;
    }
}

[HarmonyPatch(typeof(NOverlayStack), "Remove")]
internal static class RewardClosePatch
{
    private static bool Prefix(IOverlayScreen screen)
    {
        if (screen is not NCardRewardSelectionScreen reward || !RewardDecision.IsTracked(reward)) return true;
        RewardDecision.Remove(reward); return !ModEntry.Testing;
    }
}

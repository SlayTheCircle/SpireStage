#if !STS2_STABLE
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace Sts2Harness;

// 0.113 no longer keeps _hasChestBeenOpened. Observe the native input instead
// of guessing from the relic collection, which also closes after a selection.
[HarmonyPatch(typeof(NTreasureRoom), "OnChestButtonReleased")]
internal static class TreasureInputPatch
{
    private sealed class OpenState { }
    private static readonly ConditionalWeakTable<NTreasureRoom, OpenState> Opened = new();

    internal static bool WasOpened(NTreasureRoom room) => Opened.TryGetValue(room, out _);

    private static void Prefix(NTreasureRoom __instance) => Opened.GetOrCreateValue(__instance);
}
#endif

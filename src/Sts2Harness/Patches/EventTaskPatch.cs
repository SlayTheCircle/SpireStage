using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Events;

namespace Sts2Harness;

[HarmonyPatch(typeof(EventOption), "Chosen")]
internal static class EventTaskPatch
{
    private static void Postfix(EventOption __instance, Task __result) => EventDecision.Observe(__instance, __result);
}

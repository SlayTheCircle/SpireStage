using HarmonyLib;
using MegaCrit.Sts2.Core.Events.Custom.CrystalSphereEvent;
using MegaCrit.Sts2.Core.Nodes.Events.Custom.CrystalSphere;

namespace Sts2Harness;

[HarmonyPatch(typeof(NCrystalSphereScreen), "ShowScreen")]
internal static class CrystalInputPatch
{
    private static bool Prefix(CrystalSphereMinigame grid, ref NCrystalSphereScreen __result)
    {
        CrystalDecision.Open(grid);
        __result = null;
        return false;
    }
}

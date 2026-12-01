#if !STS2_STABLE
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;

namespace Sts2Harness;

[HarmonyPatch(typeof(NMerchantCard), nameof(NMerchantCard.OnInventoryOpened))]
internal static class MerchantVisualPatch
{
    private static bool Prefix()
    {
        // v0.111.0 的 DoRelicFlash 在 0.4 秒后读取 CreationResult。
        // Harness 跳过 Cmd.Wait，阳伞此时已购买并清空商品；只禁用这个视觉回调，
        // 购买、卡牌修改、拾取钩子和强制删牌仍由原版执行。
        return RunSession.State == null || !NonInteractiveMode.IsActive;
    }
}
#endif

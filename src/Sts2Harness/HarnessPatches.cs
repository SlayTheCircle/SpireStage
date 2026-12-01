using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Saves;

namespace Sts2Harness;

/// <summary>
/// harness 专用 Harmony 补丁。测试工具语境下的合理化改写：
/// ① 所有 FTUE（新手引导）视为已读——未读路径会实例化未预载的教学场景，
///    在 headless 下炸断战斗启动异步链（战斗卡死在 Start 相位的根因）；
/// ② ScrollBoxes 类"选一捆卡"不经 ICardSelector，将其挂起交给 Agent。
/// </summary>
internal static class HarnessPatches
{
    public static bool Applied { get; private set; }

    public static void Apply()
    {
        try
        {
            // Linux 上 MonoMod native detour 依赖 libgcc_s 的 _Unwind_* 符号，
            // 不预载会报 mm-exhelper.so: undefined symbol（Watcher mod 同款坑与解法）。
            if (OperatingSystem.IsLinux()) EnsureLibGccPreloaded();

            var harmony = new Harmony("Sts2Harness.patches");
            harmony.PatchAll(typeof(HarnessPatches).Assembly);
            Applied = true;
            GD.Print("[Sts2Harness] patches applied");
        }
        catch (Exception ex)
        {
            // 非致命：服务端照常启动，ping 可查补丁状态，战斗相关命令会退化。
            GD.PrintErr($"[Sts2Harness] patch apply FAILED (combat flows will stall): {ex}");
        }
    }

    private const int RTLD_NOW = 0x2;
    private const int RTLD_GLOBAL = 0x100;

    [DllImport("libdl.so.2", SetLastError = true)]
    private static extern IntPtr dlopenViaLibdl(string filename, int flags);

    [DllImport("libc.so.6", SetLastError = true)]
    private static extern IntPtr dlopen(string filename, int flags);

    private static void EnsureLibGccPreloaded()
    {
        foreach (var candidate in new[] { "libgcc_s.so.1", "/usr/lib/x86_64-linux-gnu/libgcc_s.so.1" })
        {
            IntPtr handle;
            try
            {
                handle = dlopenViaLibdl(candidate, RTLD_NOW | RTLD_GLOBAL);
            }
            catch (TypeLoadException)
            {
                // glibc ≥ 2.34：dlopen 并入 libc。
                handle = dlopen(candidate, RTLD_NOW | RTLD_GLOBAL);
            }
            if (handle != IntPtr.Zero)
            {
                GD.Print($"[Sts2Harness] preloaded {candidate} for MonoMod detours");
                return;
            }
        }
        GD.PrintErr("[Sts2Harness] libgcc_s.so.1 preload failed; Harmony native detours will fail");
    }

    [HarmonyPatch(typeof(SaveManager), nameof(SaveManager.SeenFtue))]
    private static class SeenFtue_AlwaysTrue
    {
        private static bool Prefix(ref bool __result)
        {
            __result = true;
            return false;
        }
    }

    /// <summary>奖励发放观测：多波次空奖励屏排障。</summary>
    [HarmonyPatch(typeof(MegaCrit.Sts2.Core.Rewards.RewardsSet), "Offer")]
    private static class RewardsSet_Offer_Observe
    {
        private static void Postfix(MegaCrit.Sts2.Core.Rewards.RewardsSet __instance)
        {
            try
            {
                GD.Print($"[Sts2Harness] RewardsSet.Offer: room={__instance.Room?.RoomType} " +
                         $"rewards=[{string.Join(", ", __instance.Rewards.Select(r => r?.GetType().Name))}] " +
                         $"player_dead={__instance.Player.Creature.IsDead}");
            }
            catch (Exception ex) { GD.PrintErr($"[Sts2Harness] reward observation: {ex.Message}"); }
        }
    }

    [HarmonyPatch(typeof(CardSelectCmd), nameof(CardSelectCmd.FromChooseABundleScreen))]
    private static class BundleSelection_Agent
    {
        private static bool Prefix(
            IReadOnlyList<IReadOnlyList<CardModel>> bundles,
            ref Task<IEnumerable<CardModel>> __result)
        {
            __result = HarnessSelector.ChooseBundle(bundles);
            return false;
        }
    }
}

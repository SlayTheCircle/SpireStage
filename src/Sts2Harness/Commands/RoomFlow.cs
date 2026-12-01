using static Sts2Harness.MapNavigation;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.AutoSlay.Helpers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using static Sts2Harness.GameSnapshot;
using static Sts2Harness.GameAccess;
using static Sts2Harness.RequestArgs;

namespace Sts2Harness;

internal static class RoomFlow
{
    internal static async Task<Dictionary<string, object?>> Proceed(bool allowSkip = false)
    {
        if (RunSession.State == null) return Err("no run active");
        if (HarnessSelector.HasPending || RewardDecision.Pending != null || CrystalDecision.Active != null) return Err("card selection pending");
        var top = NOverlayStack.Instance?.Peek();
        if (top is NRewardsScreen rewards)
        {
            if (!rewards.IsComplete && !allowSkip) return Err("rewards remain: claim them or use skip_rewards before proceed");
            var button = UiHelper.FindFirst<NProceedButton>(rewards);
            if (button == null || !button.IsEnabled) return Err("proceed is not available yet");
            // Original callback handles A10's second Boss and last-Boss act transition.
            await UiHelper.Click(button);
            await WaitForActionExecutor();
            return GetState();
        }
        if (top != null) return Err($"finish {top.GetType().Name} before proceeding");
        if (RunSession.State.CurrentRoom is TreasureRoom && TreasureSnapshot.Node is { } treasure)
        {
            if (!treasure.ProceedButton.IsEnabled) return Err("treasure proceed is not ready");
            await UiHelper.Click(treasure.ProceedButton);
            return GetState();
        }
        return await Leave();
    }

    internal static async Task<Dictionary<string, object?>> Leave()
    {
        if (!HarnessSelector.HasPending && RunSession.State?.CurrentRoom is EventRoom &&
            RunManager.Instance.EventSynchronizer.GetLocalEvent()?.IsFinished == true)
            await MegaCrit.Sts2.Core.Nodes.Rooms.NEventRoom.Proceed();
        if (!CanTravel(out var reason)) return Err(reason);
#if STS2_STABLE
        await RunManager.Instance.ProceedFromTerminalRewardsScreen();
#else
        await RunManager.Instance.ProceedFromTerminalRewardsScreenAsync();
#endif
        await WaitForActionExecutor();
        return GetState();
    }
}

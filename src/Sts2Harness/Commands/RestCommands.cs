using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

using static Sts2Harness.GameSnapshot;
using static Sts2Harness.GameAccess;
using static Sts2Harness.RequestArgs;

namespace Sts2Harness;

internal static class RestCommands
{
    internal static async Task<Dictionary<string, object?>> RestOption(int index)
    {
        if (RunSession.State?.CurrentRoom is not RestSiteRoom) return Err("not in a rest site");
        GD.Print($"[Sts2Harness] rest_option[{index}]");
        var room = (RestSiteRoom)RunSession.State.CurrentRoom;
        if (index < 0 || index >= room.Options.Count || !room.Options[index].IsEnabled)
            return Err("rest option is unavailable");
        if (HarnessSelector.HasPending) return Err("selection pending");
        await AwaitDecisionOrCompletion(RunManager.Instance.RestSiteSynchronizer.ChooseLocalOption(index));
        return GetState();
    }
}

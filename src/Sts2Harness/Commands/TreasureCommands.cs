using static Sts2Harness.TreasureSnapshot;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.AutoSlay.Helpers;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;
using MegaCrit.Sts2.Core.Rooms;

namespace Sts2Harness;

internal static class TreasureCommands
{
    internal static async Task<Dictionary<string, object?>> TreasureOpen()
    {
        var room = TreasureSnapshot.Node;
        if (room == null) return RequestArgs.Err("not in a treasure room");
#if STS2_STABLE
        if ((bool)Opened.GetValue(room)) return RequestArgs.Err("chest is already open");
#else
        if (TreasureInputPatch.WasOpened(room)) return RequestArgs.Err("chest is already open");
#endif
        var chest = room.GetNode<NClickableControl>("%Chest");
        if (!chest.IsEnabled) return RequestArgs.Err("chest is not ready");
        await UiHelper.Click(chest);
        return GameSnapshot.GetState();
    }

    internal static async Task<Dictionary<string, object?>> ClaimRelic(int index)
    {
        var room = TreasureSnapshot.Node;
#if STS2_STABLE
        if (room == null || !(bool)Opened.GetValue(room)) return RequestArgs.Err("open the chest first");
#else
        if (room == null || !TreasureInputPatch.WasOpened(room)) return RequestArgs.Err("open the chest first");
#endif
        var holders = Holders(room);
        if (index < 0 || index >= holders.Count || !holders[index].IsEnabled) return RequestArgs.Err("relic is unavailable");
        await UiHelper.Click(holders[index]);
        await GameAccess.WaitForActionExecutor();
        return GameSnapshot.GetState();
    }
}

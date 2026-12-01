using System.Collections.Generic;
using System.Linq;
#if STS2_STABLE
using System.Reflection;
using System.Threading.Tasks;
#endif
using Godot;
using MegaCrit.Sts2.Core.AutoSlay.Helpers;
#if STS2_STABLE
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
#endif
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;
using MegaCrit.Sts2.Core.Rooms;

namespace Sts2Harness;

internal static class TreasureSnapshot
{
#if STS2_STABLE
    internal static readonly FieldInfo Opened = typeof(NTreasureRoom).GetField("_hasChestBeenOpened", BindingFlags.NonPublic | BindingFlags.Instance);
#endif
    internal static NTreasureRoom Node => RunSession.State?.CurrentRoom is TreasureRoom
        ? UiHelper.FindFirst<NTreasureRoom>(((SceneTree)Engine.GetMainLoop()).Root) : null;

    internal static Dictionary<string, object?> Read()
    {
        var room = Node;
        if (room == null) return null;
#if STS2_STABLE
        bool opened = (bool)Opened.GetValue(room);
#else
        bool opened = TreasureInputPatch.WasOpened(room);
#endif
        return new() {
            ["opened"] = opened,
            ["relics"] = opened ? Holders(room).Select((h, i) => {
                var row = ModelExporter.ExportRelic(h.Relic.Model); row["index"] = i;
                row["enabled"] = h.IsEnabled; return row;
            }).ToList() : new List<Dictionary<string, object?>>(),
        };
    }

#if STS2_STABLE
    internal static List<NTreasureRoomRelicHolder> Holders(NTreasureRoom room) =>
        UiHelper.FindAll<NTreasureRoomRelicHolder>(room).Where(h => h.Visible).ToList();
#else
    // Other layouts contain visible-by-default holders without a Relic model.
    internal static IReadOnlyList<NTreasureRoomRelicHolder> Holders(NTreasureRoom room) =>
        UiHelper.FindFirst<NTreasureRoomRelicCollection>(room).HoldersInUse;
#endif

}

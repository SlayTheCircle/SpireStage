using static Sts2Harness.MapNavigation;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Runs;

using static Sts2Harness.GameSnapshot;
using static Sts2Harness.GameAccess;
using static Sts2Harness.RequestArgs;

namespace Sts2Harness;

internal static class MapCommands
{
    internal static async Task<Dictionary<string, object?>> Travel(int col, int row)
    {
        if (RunSession.State == null) return Err("no run active");
        if (!CanTravel(out var reason)) return Err(reason);
        if (col < 0 || row < 0) return Err("travel requires 'col' and 'row'");

        // 非法坐标会让引擎硬崩溃（EnterMapCoord 对不存在的节点直接进程消亡，
        // Dehya 二征 3/3 复现）——先按地图 DAG 校验可达，非法返回业务错误并列出可达集。
        var reachable = TravelablePoints().ToList();
        if (reachable.Count == 0)
            return Err("no travelable nodes (act transition? poll get_state/get_map)");
        if (!reachable.Any(c => (int)c.coord.col == col && (int)c.coord.row == row))
        {
            var list = string.Join(", ", reachable.Select(c => $"({(int)c.coord.col},{(int)c.coord.row}){c.PointType}"));
            return Err($"({col},{row}) is not travelable. Reachable: {list}");
        }

        var coord = new MapCoord((byte)col, (byte)row);
        GD.Print($"[Sts2Harness] travel -> ({col},{row})");
        await RunManager.Instance.EnterMapCoord(coord);
        await WaitForActionExecutor();
        return GetState();
    }
}

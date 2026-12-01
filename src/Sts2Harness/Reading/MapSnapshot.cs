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

internal static class MapSnapshot
{
    internal static Dictionary<string, object?> GetMap()
    {
        if (RunSession.State?.Map == null) return Err("no map available");

        var map = RunSession.State.Map;
        var nodes = new List<Dictionary<string, object?>>();
        var seen = new HashSet<string>();
        void Walk(MapPoint p)
        {
            var key = $"{p.coord.col},{p.coord.row}";
            if (!seen.Add(key)) return;
            nodes.Add(new Dictionary<string, object?>
            {
                ["col"] = (int)p.coord.col,
                ["row"] = (int)p.coord.row,
                ["type"] = p.PointType.ToString(),
                ["children"] = (p.Children ?? Enumerable.Empty<MapPoint>())
                    .Select(c => $"{c.coord.col},{c.coord.row}").ToList(),
            });
            foreach (var c in p.Children ?? Enumerable.Empty<MapPoint>()) Walk(c);
        }
        if (map.StartingMapPoint != null) Walk(map.StartingMapPoint);

        var travelable = TravelablePoints()
            .Select(c => new Dictionary<string, object?>
            {
                ["col"] = (int)c.coord.col,
                ["row"] = (int)c.coord.row,
                ["type"] = c.PointType.ToString(),
            }).ToList();

        var current = RunSession.State.CurrentMapCoord;
        return new Dictionary<string, object?>
        {
            ["type"] = "map",
            ["run"] = RunRulesSnapshot.ReadRun(),
            ["dominion"] = RunRulesSnapshot.ReadDominion(),
            ["act"] = RunSession.State.CurrentActIndex + 1,
            ["boss"] = new Dictionary<string, object?> { ["id"] = RunSession.State.Act.BossEncounter.Id.ToString(), ["name"] = GameText.TryFormatted(RunSession.State.Act.BossEncounter.Title) },
            ["second_boss"] = RunSession.State.Act.SecondBossEncounter == null ? null : new Dictionary<string, object?> { ["id"] = RunSession.State.Act.SecondBossEncounter.Id.ToString(), ["name"] = GameText.TryFormatted(RunSession.State.Act.SecondBossEncounter.Title) },
            ["current"] = current.HasValue
                ? new Dictionary<string, object?> { ["col"] = (int)current.Value.col, ["row"] = (int)current.Value.row }
                : null,
            ["nodes"] = nodes,
            ["travelable"] = travelable,
        };
    }

}

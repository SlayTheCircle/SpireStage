using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using static Sts2Harness.GameAccess;

namespace Sts2Harness;

internal static class MapNavigation
{
    internal static IEnumerable<MapPoint> TravelablePoints()
    {
        var map = RunSession.State?.Map;
        if (map == null) return Enumerable.Empty<MapPoint>();
        var current = RunSession.State.CurrentMapCoord;
        MapPoint currentPoint = current.HasValue ? map.GetPoint(current.Value) : null;
        if (currentPoint == null) return map.StartingMapPoint != null ? new[] { map.StartingMapPoint } : Enumerable.Empty<MapPoint>();
        // NMapScreen has explicit Boss routing before its generic free-travel branch.
        if (currentPoint == map.BossMapPoint && map.SecondBossMapPoint != null) return new[] { map.SecondBossMapPoint };
        if (currentPoint.coord.row == map.GetRowCount() - 1) return new[] { map.BossMapPoint };
        return MapTravel.GetTravelablePointsFrom(RunSession.State, currentPoint);
    }

    internal static bool CanTravel(out string reason)
    {
        reason = null;
        if (RunSession.State == null) reason = "no run active";
        else if (HarnessSelector.HasPending || RewardDecision.Pending != null || CrystalDecision.Active != null) reason = "card selection pending";
        else if (IsLoading) reason = "game is loading";
        else if (Player0.Creature.IsDead) reason = "run has ended";
        else if (CombatManager.Instance.IsInProgress) reason = "combat is still in progress";
        else if (NOverlayStack.Instance?.Peek() is { } overlay &&
            (overlay is not NRewardsScreen || NMapScreen.Instance?.IsOpen != true))
            reason = "finish the current overlay before travel";
        else if (NMapScreen.Instance?.IsTravelEnabled != true) reason = "current room does not allow travel yet";
        return reason == null;
    }

}

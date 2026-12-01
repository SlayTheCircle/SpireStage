using MegaCrit.Sts2.Core.Runs;

namespace Sts2Harness;

internal static class ShopContext
{
    internal static MegaCrit.Sts2.Core.Entities.Merchant.MerchantInventory ShopInventory() =>
        RunSession.State?.CurrentRoom as MegaCrit.Sts2.Core.Rooms.MerchantRoom is { } room
#if STS2_STABLE
            ? room.GetLocalInventory()
            : RunSession.State?.CurrentRoom is MegaCrit.Sts2.Core.Rooms.EventRoom
            && RunManager.Instance.EventSynchronizer?.GetLocalEvent() is MegaCrit.Sts2.Core.Models.Events.FakeMerchant fake && !fake.StartedFight
#else
            ? RunManager.Instance.MerchantSynchronizer.GetLocalInventory()
            : RunManager.Instance.EventSynchronizer is { Events.Count: > 0 } sync
                && sync.GetLocalEvent() is MegaCrit.Sts2.Core.Models.Events.FakeMerchant fake && !fake.StartedFight
#endif
                ? fake.Inventory : null;
}

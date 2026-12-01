using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using static Sts2Harness.GameText;
using static Sts2Harness.ModelExporter;
using static Sts2Harness.HoverTipExporter;

namespace Sts2Harness;

internal static class RoomSnapshot
{
    internal static void Attach(Dictionary<string, object?> state)
    {
        if (RunSession.State.CurrentRoom is EventRoom)
        {
            var ev = RunManager.Instance.EventSynchronizer.GetLocalEvent();
            var buttons = MegaCrit.Sts2.Core.Nodes.Rooms.NEventRoom.Instance?.Layout?.OptionButtons.ToList();
            if (ev != null) state["event"] = new Dictionary<string, object?> {
                ["id"] = ev.Id.ToString(), ["name"] = TryFormatted(ev.Title),
                ["description"] = TryFormatted(ev.Description), ["finished"] = ev.IsFinished,
                ["dialogue"] = AncientDialogueSnapshot.Read(),
                ["options"] = ev.CurrentOptions.Select((o, i) => new Dictionary<string, object?> {
                    ["index"] = i, ["id"] = o.TextKey, ["title"] = TryFormatted(o.Title),
                    ["description"] = TryFormatted(o.Description), ["locked"] = o.IsLocked,
                    ["enabled"] = !o.IsLocked && buttons != null && i < buttons.Count && buttons[i].IsEnabled,
                    ["is_proceed"] = o.IsProceed, ["was_chosen"] = o.WasChosen,
                    ["hover_tips"] = ExportHoverTips(o.HoverTips),
                }).ToList(),
            };
        }
        if (RunSession.State.CurrentRoom is RestSiteRoom rest)
            state["rest_site"] = new Dictionary<string, object?> {
                ["options"] = rest.Options.Select((o, i) => new Dictionary<string, object?> {
                    ["index"] = i, ["id"] = o.OptionId, ["name"] = TryFormatted(o.Title),
                    ["description"] = TryFormatted(o.Description), ["enabled"] = o.IsEnabled,
                }).ToList(),
            };
        var treasure = TreasureSnapshot.Read();
        if (treasure != null) state["treasure"] = treasure;
        var inv = ShopContext.ShopInventory();
        if (inv != null)
            state["shop"] = new Dictionary<string, object?> {
                ["cards"] = inv.CharacterCardEntries.Concat(inv.ColorlessCardEntries).Select((e, i) =>
                {
                    var item = e.IsStocked ? ExportCard(e.CreationResult.Card, i)
                        : new Dictionary<string, object?> { ["index"] = i };
                    if (e.IsStocked) item["card_cost"] = item["cost"];
                    item["cost"] = e.Cost;
                    item["stocked"] = e.IsStocked;
                    return item;
                }).ToList(),
                ["relics"] = inv.RelicEntries.Select((e, i) =>
                {
                    var item = e.IsStocked ? ExportRelic(e.Model) : new Dictionary<string, object?>();
                    item["index"] = i;
                    item["cost"] = e.Cost; item["stocked"] = e.IsStocked; return item;
                }).ToList(),
                ["potions"] = inv.PotionEntries.Select((e, i) =>
                {
                    var item = e.IsStocked ? ExportPotion(e.Model, i, owned: false)
                        : new Dictionary<string, object?> { ["index"] = i };
                    item["cost"] = e.Cost; item["stocked"] = e.IsStocked; return item;
                }).ToList(),
                ["card_removal"] = inv.CardRemovalEntry == null ? null : new Dictionary<string, object?> {
                    ["cost"] = inv.CardRemovalEntry.Cost, ["stocked"] = inv.CardRemovalEntry.IsStocked },
            };
    }
}

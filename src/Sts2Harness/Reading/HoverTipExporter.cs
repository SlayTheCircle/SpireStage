using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.HoverTips;
using static Sts2Harness.GameText;

namespace Sts2Harness;

internal static class HoverTipExporter
{
    internal static List<Dictionary<string, object?>> ExportHoverTips(IEnumerable<IHoverTip> tips) =>
        IHoverTip.RemoveDupes(tips ?? Array.Empty<IHoverTip>()).Select(tip =>
        {
            var row = new Dictionary<string, object?> { ["id"] = tip.Id };
            if (tip is HoverTip text)
            {
                row["title"] = StripBbCode(text.Title);
                row["description"] = StripBbCode(text.Description);
            }
            else if (tip is CardHoverTip card)
                row["card"] = ModelExporter.ExportCard(card.Card, includeTips: false, includeUid: false);
            else
                row["unsupported_tip"] = tip.GetType().Name;
            return row;
        }).ToList();
}

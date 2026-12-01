using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Models;
using static Sts2Harness.ModelExporter;

namespace Sts2Harness;

internal static class ModelInspection
{
    internal static Dictionary<string, object?> InspectModel(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || !id.Contains('.')) return RequestArgs.Err("id must be CATEGORY.ENTRY");
        var parts = id.Split('.', 2);
        var modelId = new ModelId(parts[0].ToUpperInvariant(), parts[1].ToUpperInvariant());
        object data;
        switch (modelId.Category)
        {
            case "CARD":
                var card = ModelDb.GetByIdOrNull<CardModel>(modelId);
                if (card == null) return RequestArgs.Err("unknown card");
                var row = ExportCard(card, includeUid: false);
                if (card.IsUpgradable) row["upgraded"] = CardInspection.UpgradePreview(card);
                data = row;
                break;
            case "RELIC": data = ExportRelic(ModelDb.GetById<RelicModel>(modelId)); break;
            case "POTION": data = ExportPotion(ModelDb.GetById<PotionModel>(modelId), owned: false); break;
            case "POWER": data = ExportPowers(new[] { ModelDb.GetById<PowerModel>(modelId) }).First(); break;
            default: return RequestArgs.Err("supported model categories: CARD, RELIC, POTION, POWER");
        }
        return new() { ["type"] = "model_inspection", ["model"] = data };
    }
}

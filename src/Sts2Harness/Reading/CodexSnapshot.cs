using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

using static Sts2Harness.CharacterResolver;
using static Sts2Harness.GameText;
using static Sts2Harness.GameAccess;
using static Sts2Harness.RequestArgs;

namespace Sts2Harness;

internal static class CodexSnapshot
{
    internal static Dictionary<string, object?> GetCodex(string character)
    {
        CharacterModel charModel;
        try
        {
            charModel = character != null ? ResolveCharacter(character) : Player0?.Character;
        }
        catch (ArgumentException ex) { return Err(ex.Message); }
        if (charModel == null)
            return Err("need 'character' (or an active run to default to its character)");

        var cards = charModel.CardPool?.AllCards ?? Enumerable.Empty<CardModel>();
        var relics = charModel.RelicPool?.AllRelics ?? Enumerable.Empty<RelicModel>();
        var potions = charModel.PotionPool?.AllPotions ?? Enumerable.Empty<PotionModel>();

        return new Dictionary<string, object?>
        {
            ["type"] = "codex",
            ["character"] = charModel.Id.Entry,
            ["name"] = TryFormatted(charModel.Title),
            ["starting_deck"] = (charModel.StartingDeck ?? Enumerable.Empty<CardModel>())
                .Select(c => new Dictionary<string, object?>
                {
                    ["id"] = c.Id.ToString(),
                    ["name"] = LocText("cards", c.Id.Entry, "title"),
                }).ToList(),
            ["starting_relics"] = (charModel.StartingRelics ?? new List<RelicModel>())
                .Select(r => new Dictionary<string, object?>
                {
                    ["id"] = r.Id.ToString(),
                    ["name"] = LocText("relics", r.Id.Entry, "title"),
                }).ToList(),
            ["cards"] = cards.Select(c => {
                var row = ModelExporter.ExportCard(c, includeUid: false);
                if (c.IsUpgradable) row["upgraded"] = CardInspection.UpgradePreview(c);
                return row;
            }).ToList(),
            ["relics"] = relics.Select(ModelExporter.ExportRelic).ToList(),
            ["potions"] = potions.Select(p => ModelExporter.ExportPotion(p, owned: false)).ToList(),
        };
    }
}

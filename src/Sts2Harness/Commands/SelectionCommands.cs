using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Models;

using static Sts2Harness.GameSnapshot;
using static Sts2Harness.CombatSnapshot;
using static Sts2Harness.InstanceIds;
using static Sts2Harness.GameAccess;
using static Sts2Harness.RequestArgs;

namespace Sts2Harness;

internal static class SelectionCommands
{
    internal static async Task<Dictionary<string, object?>> SelectCards(JsonElement args)
    {
        var pending = HarnessSelector.Pending;
        if (pending == null) return Err("no pending card selection");
        if (!args.TryGetProperty("cards", out var input) && !args.TryGetProperty("indices", out input))
            return Err("select_cards requires cards (array or comma-separated string)");
        var tokens = input.ValueKind == JsonValueKind.Array
            ? input.EnumerateArray().Select(x => x.ToString()).ToArray()
            : input.ValueKind == JsonValueKind.String ? input.GetString().Split(',') : null;
        if (tokens == null) return Err("cards must be an array or comma-separated string");
        var chosen = new List<CardModel>();
        foreach (var raw in tokens)
        {
            var token = raw.Trim();
            if (token.Length == 0) continue;
            if (int.TryParse(token, out var uid))
            {
                var hit = pending.Options.FirstOrDefault(c => HasCardUid(c, uid));
                if (hit == null) return Err($"no option card with uid {uid}");
                chosen.Add(hit);
            }
            else
            {
                var matches = pending.Options.Where(c => c.Id.ToString() == token || c.Id.Entry == token).ToList();
                if (matches.Count == 0) return Err($"no option card matching '{token}'");
                if (matches.Count > 1) return Err($"'{token}' matches {matches.Count} options — use uid");
                chosen.Add(matches[0]);
            }
        }
        try
        {
            await HarnessSelector.ResolveCards(chosen);
        }
        catch (ArgumentException ex)
        {
            return Err(ex.Message);
        }
        // 决议后游戏流程继续（From* 的 await 复原），稍等动作队列排空再回快照。
        await WaitForActionExecutor();
        var player = Player0;
        return player?.PlayerCombatState != null ? GetCombat() : GetState();
    }

    internal static async Task<Dictionary<string, object?>> CancelSelection()
    {
        await HarnessSelector.CancelCards();
        await WaitForActionExecutor();
        return GetState();
    }

    internal static async Task<Dictionary<string, object?>> SelectBundle(int index)
    {
        HarnessSelector.ResolveBundle(index);
        await WaitForActionExecutor();
        return GetState();
    }
}

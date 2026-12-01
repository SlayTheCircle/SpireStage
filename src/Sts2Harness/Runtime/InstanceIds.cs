using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;

using static Sts2Harness.RequestArgs;

namespace Sts2Harness;

internal static class InstanceIds
{
    private static readonly Dictionary<CardModel, int> _cardUids = new();
    private static readonly Dictionary<Creature, int> _creatureUids = new();
    private static readonly Dictionary<PotionModel, int> _potionUids = new();
    private static int _nextCardUid = 1;
    private static int _nextCreatureUid = 1;
    private static int _nextPotionUid = 1;
    private static MegaCrit.Sts2.Core.Combat.CombatState _lastCombatState;


    internal static int UidOf(CardModel card)
    {
        if (card == null) return 0;
        if (!_cardUids.TryGetValue(card, out var uid))
        {
            uid = _nextCardUid++;
            _cardUids[card] = uid;
        }
        return uid;
    }

    internal static int UidOf(PotionModel potion)
    {
        if (potion == null) return 0;
        if (!_potionUids.TryGetValue(potion, out var uid))
        {
            uid = _nextPotionUid++;
            _potionUids[potion] = uid;
        }
        return uid;
    }

    internal static int UidOf(Creature creature)
    {
        if (creature == null) return 0;
        if (!_creatureUids.TryGetValue(creature, out var uid))
        {
            uid = _nextCreatureUid++;
            _creatureUids[creature] = uid;
        }
        return uid;
    }

    internal static void ResetUidsIfNewCombat()
    {
        var cs = CombatManager.Instance.DebugOnlyGetState();
        if (cs != null && !ReferenceEquals(cs, _lastCombatState))
        {
            _lastCombatState = cs;
            _creatureUids.Clear();
        }
    }

    internal static CardModel ResolveCardArg(JsonElement args, IReadOnlyList<CardModel> pool)
    {
        int? uid = ArgInt(args, "card");
        string id = ArgString(args, "card");
        if (uid.HasValue)
        {
            var hit = pool.FirstOrDefault(c => _cardUids.TryGetValue(c, out var u) && u == uid.Value);
            if (hit == null) throw new ArgumentException($"no card with uid {uid} in current list");
            return hit;
        }
        if (!string.IsNullOrEmpty(id))
        {
            var matches = pool.Where(c => c.Id.ToString() == id || c.Id.Entry == id).ToList();
            if (matches.Count == 0) throw new ArgumentException($"no card matching '{id}'");
            if (matches.Count > 1)
                throw new ArgumentException($"'{id}' matches multiple instances — use 'card' uid");
            return matches[0];
        }
        int? idx = ArgInt(args, "card_index");
        if (idx.HasValue)
        {
            if (idx.Value < 0 || idx.Value >= pool.Count)
                throw new ArgumentException($"card_index {idx} out of range (0..{pool.Count - 1})");
            return pool[idx.Value];
        }
        throw new ArgumentException("need 'card' (uid or id) or legacy 'card_index'");
    }

    internal static Creature ResolveTargetArg(JsonElement args, List<Creature> living)
    {
        int? uid = ArgInt(args, "target");
        string id = ArgString(args, "target");
        if (uid.HasValue)
        {
            var hit = living.FirstOrDefault(e => _creatureUids.TryGetValue(e, out var u) && u == uid.Value);
            if (hit == null) throw new ArgumentException($"no enemy with uid {uid}");
            return hit;
        }
        if (!string.IsNullOrEmpty(id))
        {
            var matches = living.Where(e => e.Monster?.Id?.ToString() == id || e.Monster?.Id?.Entry == id).ToList();
            if (matches.Count == 0) throw new ArgumentException($"no living enemy matching '{id}'");
            if (matches.Count > 1)
                throw new ArgumentException($"'{id}' matches {matches.Count} living enemies — use 'target' uid");
            return matches[0];
        }
        int? idx = ArgInt(args, "target_index");
        if (idx.HasValue)
        {
            var enemies = CombatManager.Instance.DebugOnlyGetState()?.Enemies.ToList() ?? new();
            if (idx.Value < 0 || idx.Value >= enemies.Count || !living.Contains(enemies[idx.Value]))
                throw new ArgumentException($"target_index {idx} is not a living enemy in the current snapshot");
            return enemies[idx.Value];
        }
        return null; // 由调用方按目标类型决定是否必须
    }

    internal static PotionModel ResolvePotionArg(JsonElement args, List<PotionModel> pool)
    {
        int? uid = ArgInt(args, "potion");
        string id = ArgString(args, "potion");
        if (uid.HasValue)
        {
            var hit = pool.FirstOrDefault(p => p != null && _potionUids.TryGetValue(p, out var u) && u == uid.Value);
            if (hit == null) throw new ArgumentException($"no potion with uid {uid}");
            return hit;
        }
        if (!string.IsNullOrEmpty(id))
        {
            var matches = pool.Where(p => p != null && (p.Id.ToString() == id || p.Id.Entry == id)).ToList();
            if (matches.Count == 0) throw new ArgumentException($"no potion matching '{id}'");
            if (matches.Count > 1) throw new ArgumentException($"'{id}' matches {matches.Count} potions — use 'potion' uid");
            return matches[0];
        }
        int? idx = ArgInt(args, "potion_index");
        if (idx.HasValue)
        {
            if (idx.Value < 0 || idx.Value >= pool.Count || pool[idx.Value] == null)
                throw new ArgumentException($"potion_index {idx} invalid ({pool.Count} slots)");
            return pool[idx.Value];
        }
        throw new ArgumentException("need 'potion' (uid or id) or legacy 'potion_index'");
    }

    internal static bool HasCardUid(CardModel card, int uid) => _cardUids.TryGetValue(card, out var value) && value == uid;
    internal static void Reset()
    {
        _cardUids.Clear(); _creatureUids.Clear(); _potionUids.Clear();
        _nextCardUid = _nextCreatureUid = _nextPotionUid = 1;
        _lastCombatState = null;
    }
}

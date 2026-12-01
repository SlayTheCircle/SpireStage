using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;

using static Sts2Harness.GameSnapshot;
using static Sts2Harness.CombatSnapshot;
using static Sts2Harness.InstanceIds;
using static Sts2Harness.GameAccess;
using static Sts2Harness.RequestArgs;

namespace Sts2Harness;

internal static class CombatCommands
{
    internal static async Task<Dictionary<string, object?>> PlayCard(JsonElement args)
    {
        var player = Player0;
        if (player == null) return Err("no run active");
        if (!InPlayPhase(player)) return Err("not in play phase");
        var pcs = player.PlayerCombatState;
        var hand = pcs.Hand?.Cards ?? new List<CardModel>();
        CardModel card;
        try { card = ResolveCardArg(args, hand); }
        catch (ArgumentException ex) { return Err(ex.Message); }

        // 目标解析：Self/None/All 由游戏内部处理；AnyEnemy 需要显式目标
        // （多活敌时必须给 target uid/id——同名活敌用 uid 消歧）。
        Creature target = null;
        if (card.TargetType == TargetType.AnyEnemy)
        {
            var alive = AliveEnemies();
            try { target = ResolveTargetArg(args, alive); }
            catch (ArgumentException ex) { return Err(ex.Message); }
            if (target == null && alive.Count == 1)
            {
                target = alive[0];
            }
            if (target == null)
            {
                return Err($"card {card.Id.Entry} targets a single enemy (AnyEnemy); 'target' (uid) required. " +
                           $"Living: {string.Join(", ", alive.Select(e => $"uid={UidOf(e)} {e.Monster?.Id?.Entry}"))}");
            }
        }

        if (!card.CanPlay(out var reason, out _))
        {
            // 瞬态钩子拒绝（动画/结算窗口期的 BlockedByHook）等一拍重试一次。
            await Task.Delay(400);
            if (!card.CanPlay(out reason, out _))
            {
                return Err($"cannot play card {card.Id.Entry}: {reason}（若为 BlockedByHook，稍后以最新 uid 重试）");
            }
        }

        GD.Print($"[Sts2Harness] play_card uid={UidOf(card)} {card.Id} -> {target?.Monster?.Id.ToString() ?? "none"}");
        var handCountBefore = hand.Count;
        var playAction = new PlayCardAction(card, target);
        RunManager.Instance.ActionQueueSet.EnqueueWithoutSynchronizing(playAction);
        await WaitForActionExecutor();

        if (HasDecision) return GetState();
        var handAfter = pcs.Hand?.Cards;
        if (handAfter != null && handCountBefore > 0 && handAfter.Count == handCountBefore &&
            handAfter.Contains(card))
        {
            return Err($"card could not be played (still in hand after action): {card.Id.Entry}");
        }
        return GetCombat();
    }

    internal static async Task<Dictionary<string, object?>> EndTurn()
    {
        var player = Player0;
        if (player == null) return Err("no run active");
        if (!CombatManager.Instance.IsInProgress) return GetCombat();
        if (!InPlayPhase(player)) return Err($"not in play phase (phase={player.PlayerCombatState?.Phase})");
        await WaitForActionExecutor();

        // 订阅回合事件后触发结束；NonInteractiveMode 下敌方回合无帧等待，事件应很快到达。
        var nextTurn = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var combatEnded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnTurnStarted(object _) => nextTurn.TrySetResult();
        void OnCombatEnded(object _) => combatEnded.TrySetResult();
        CombatManager.Instance.TurnStarted += OnTurnStarted;
        CombatManager.Instance.CombatEnded += OnCombatEnded;
        try
        {
            GD.Print($"[Sts2Harness] end_turn (round={CombatManager.Instance.DebugOnlyGetState()?.RoundNumber ?? 0})");
            PlayerCmd.EndTurn(player, canBackOut: false);
            await AwaitDecisionOrCompletion(Task.WhenAny(nextTurn.Task, combatEnded.Task));
            await WaitForActionExecutor();
        }
        finally
        {
            CombatManager.Instance.TurnStarted -= OnTurnStarted;
            CombatManager.Instance.CombatEnded -= OnCombatEnded;
        }
        return HasDecision ? GetState() : GetCombat();
    }

    internal static async Task<Dictionary<string, object?>> UsePotion(JsonElement args)
    {
        var player = Player0;
        if (player == null) return Err("no run active");
        var potions = player.PotionSlots?.ToList() ?? new List<PotionModel>();
        PotionModel potion;
        try { potion = ResolvePotionArg(args, potions); }
        catch (ArgumentException ex) { return Err(ex.Message); }

        if (!ModelExporter.CanUsePotion(potion)) return Err("potion cannot be used in the current state");
        Creature target = null;
        if (potion.TargetType == TargetType.Self)
        {
            target = player.Creature;
        }
        else if (potion.TargetType == TargetType.AnyEnemy)
        {
            var alive = AliveEnemies();
            try { target = ResolveTargetArg(args, alive); }
            catch (ArgumentException ex) { return Err(ex.Message); }
            if (target == null && alive.Count == 1) target = alive[0];
            if (target == null)
                return Err($"potion {potion.Id.Entry} needs 'target' (uid). " +
                           $"Living: {string.Join(", ", alive.Select(e => $"uid={UidOf(e)} {e.Monster?.Id?.Entry}"))}");
        }

        GD.Print($"[Sts2Harness] use_potion uid={UidOf(potion)} {potion.Id}");
        var action = new UsePotionAction(potion, target, CombatManager.Instance.IsInProgress);
        RunManager.Instance.ActionQueueSet.EnqueueWithoutSynchronizing(action);
        await WaitForActionExecutor();
        return HasDecision || player.PlayerCombatState == null ? GetState() : GetCombat();
    }

    internal static async Task<Dictionary<string, object?>> DiscardPotion(JsonElement args)
    {
        var player = Player0;
        if (player == null) return Err("no run active");
        var potions = player.PotionSlots?.ToList() ?? new List<PotionModel>();
        PotionModel potion;
        try { potion = ResolvePotionArg(args, potions); }
        catch (ArgumentException ex) { return Err(ex.Message); }
        GD.Print($"[Sts2Harness] discard_potion uid={UidOf(potion)} {potion.Id}");
        await PotionCmd.Discard(potion);
        return HasDecision || player.PlayerCombatState == null ? GetState() : GetCombat();
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Models;

using static Sts2Harness.ModelExporter;
using static Sts2Harness.GameText;
using static Sts2Harness.InstanceIds;
using static Sts2Harness.GameAccess;
using static Sts2Harness.RequestArgs;

namespace Sts2Harness;

internal static class CombatSnapshot
{
    private static readonly Dictionary<MegaCrit.Sts2.Core.MonsterMoves.Intents.IntentType, string> IntentTypeZh = new()
    {
        { MegaCrit.Sts2.Core.MonsterMoves.Intents.IntentType.Attack, "攻击" },
        { MegaCrit.Sts2.Core.MonsterMoves.Intents.IntentType.Buff, "增益" },
        { MegaCrit.Sts2.Core.MonsterMoves.Intents.IntentType.Debuff, "减益" },
        { MegaCrit.Sts2.Core.MonsterMoves.Intents.IntentType.DebuffStrong, "强减益" },
        { MegaCrit.Sts2.Core.MonsterMoves.Intents.IntentType.Defend, "防御" },
        { MegaCrit.Sts2.Core.MonsterMoves.Intents.IntentType.Escape, "逃跑" },
        { MegaCrit.Sts2.Core.MonsterMoves.Intents.IntentType.Heal, "治疗" },
        { MegaCrit.Sts2.Core.MonsterMoves.Intents.IntentType.Hidden, "隐藏" },
        { MegaCrit.Sts2.Core.MonsterMoves.Intents.IntentType.Summon, "召唤" },
        { MegaCrit.Sts2.Core.MonsterMoves.Intents.IntentType.Sleep, "沉睡" },
        { MegaCrit.Sts2.Core.MonsterMoves.Intents.IntentType.Stun, "眩晕" },
        { MegaCrit.Sts2.Core.MonsterMoves.Intents.IntentType.StatusCard, "状态牌" },
        { MegaCrit.Sts2.Core.MonsterMoves.Intents.IntentType.CardDebuff, "卡牌减益" },
        { MegaCrit.Sts2.Core.MonsterMoves.Intents.IntentType.DeathBlow, "致命一击" },
        { MegaCrit.Sts2.Core.MonsterMoves.Intents.IntentType.Unknown, "未知" },
    };


    internal static Dictionary<string, object?> GetCombat()
    {
        if (RunSession.State == null) return Err("no run active");
        var player = Player0;
        var pcs = player?.PlayerCombatState;
        if (pcs == null) return Err("not in combat");
        ResetUidsIfNewCombat();
        var combat = CombatManager.Instance.DebugOnlyGetState();
        var playerCreatures = combat?.PlayerCreatures?.ToList();
        var alive = AliveEnemies();

        var hand = (pcs.Hand?.Cards ?? new List<CardModel>()).Select((c, i) =>
        {
            _ = UidOf(c);
            // 预览态读取当前结算数值（反映力量/虚弱/易伤等），前后 ClearPreview 包夹
            // （sts2-cli 教训③：残留预览态会破坏后续 PlayCardAction）。

            // 按目标逐个解析的攻击预览（MultiCreatureTargeting，含易伤等目标修正，
            // 原版 repeat 变量一并给出）——外骨骼类限伤能力需结合敌人 powers 描述判断。
            List<Dictionary<string, object?>> damageByTarget = null;
            if (c.Type == CardType.Attack && alive.Count > 0 &&
                (c.TargetType == TargetType.AnyEnemy || c.TargetType == TargetType.AllEnemies))
            {
                damageByTarget = new List<Dictionary<string, object?>>();
                for (int ti = 0; ti < alive.Count; ti++)
                {
                    var tgt = alive[ti];
                    try
                    {
                        c.DynamicVars.ClearPreview();
                        c.UpdateDynamicVarPreview(CardPreviewMode.MultiCreatureTargeting, tgt, c.DynamicVars);
                        var tstats = new Dictionary<string, object?>();
                        foreach (var dv in c.DynamicVars.Values)
                            tstats[dv.Name.ToLowerInvariant()] = (int)dv.PreviewValue;
                        int? perHit = tstats.TryGetValue("calculateddamage", out var cdv) && cdv is int cdi
                            ? cdi
                            : (tstats.TryGetValue("damage", out var dv2) && dv2 is int di ? di : (int?)null);
                        int repeat = tstats.TryGetValue("repeat", out var rv) && rv is int ri && ri > 0 ? ri : 1;
                        var row = new Dictionary<string, object?>
                        {
                            ["target_index"] = combat.Enemies.ToList().IndexOf(tgt),
                            ["target_uid"] = UidOf(tgt),
                            ["target_name"] = MonsterName(tgt.Monster),
                        };
                        if (perHit != null) row["damage"] = perHit;
                        if (repeat > 1)
                        {
                            row["repeat"] = repeat;
                            if (perHit != null) row["total_damage"] = perHit * repeat;
                        }
                        damageByTarget.Add(row);
                    }
                    catch (Exception ex)
                    {
                        damageByTarget.Add(new() { ["target_uid"] = UidOf(tgt), ["preview_error"] = ex.Message });
                    }
                    finally { c.DynamicVars.ClearPreview(); }
                }
            }

            var card = ExportCard(c, i, PileType.Hand);
            card["damage_by_target"] = damageByTarget?.Count > 0 ? damageByTarget : null;
            return card;
        }).ToList();

        var enemies = (combat?.Enemies ?? new List<Creature>()).Select((e, i) =>
        {
            var intents = new List<Dictionary<string, object?>>();
            try
            {
                if (e.Monster?.NextMove?.Intents != null)
                {
                    foreach (var intent in e.Monster.NextMove.Intents)
                    {
                        var info = new Dictionary<string, object?> { ["type"] = intent.IntentType.ToString() };
                        if (IntentTypeZh.TryGetValue(intent.IntentType, out var zh))
                        {
                            info["type_zh"] = zh;
                        }
                        try
                        {
                            info["label"] = StripBbCode(intent.GetIntentLabel(
                                new List<Creature> { e }, e)?.GetFormattedText());
                        }
                        catch (Exception ex) { info["label_error"] = ex.Message; }
                        if (intent is MegaCrit.Sts2.Core.MonsterMoves.Intents.AttackIntent atk && playerCreatures != null)
                        {
                            try
                            {
                                var hits = atk.Repeats;
                                if (hits > 1)
                                {
                                    info["damage"] = atk.GetSingleDamage(playerCreatures, e);
                                    info["hits"] = hits;
                                    info["total_damage"] = atk.GetTotalDamage(playerCreatures, e);
                                }
                                else
                                {
                                    info["damage"] = atk.GetTotalDamage(playerCreatures, e);
                                }
                            }
                            catch (Exception ex) { info["preview_error"] = ex.Message; }
                        }
                        intents.Add(info);
                    }
                }
            }
            catch (Exception ex) { intents.Add(new() { ["export_error"] = ex.Message }); }

            return new Dictionary<string, object?>
            {
                ["index"] = i,
                ["uid"] = UidOf(e),
                ["id"] = e.Monster?.Id?.ToString() ?? e.GetType().Name,
                ["name"] = MonsterName(e.Monster),
                ["hp"] = e.CurrentHp,
                ["alive"] = e.IsAlive, ["targetable"] = e.IsAlive,
                ["max_hp"] = e.MaxHp,
                ["block"] = e.Block,
                ["intends_attack"] = e.Monster?.IntendsToAttack ?? false,
                ["intents"] = intents.Count > 0 ? intents : null,
                ["powers"] = ExportPowers(e.Powers),
            };
        }).ToList();

        var result = new Dictionary<string, object?>
        {
            ["type"] = "combat",
            ["run"] = RunRulesSnapshot.ReadRun(),
            ["dominion"] = RunRulesSnapshot.ReadDominion(),
            ["phase"] = pcs.Phase.ToString(),
            ["turn"] = pcs.TurnNumber,
            ["round"] = combat?.RoundNumber ?? 0,
            ["energy"] = pcs.Energy,
            ["max_energy"] = pcs.MaxEnergy,
            ["hp"] = player.Creature?.CurrentHp ?? 0,
            ["max_hp"] = player.Creature?.MaxHp ?? 0,
            ["block"] = player.Creature?.Block ?? 0,
            ["hand"] = hand,
            ["enemies"] = enemies,
            ["player_powers"] = ExportPowers(player.Creature?.Powers),
            ["potions"] = ExportPotionSlots().Where(x => !x.ContainsKey("empty")).ToList(),
            ["draw_pile_count"] = pcs.DrawPile?.Cards?.Count ?? 0,
            ["discard_pile_count"] = pcs.DiscardPile?.Cards?.Count ?? 0,
            ["exhaust_pile_count"] = pcs.ExhaustPile?.Cards?.Count ?? 0,
        };

        // 角色专属机制（Defect 充能球 / Regent 星辰 / Necrobinder 欧斯蒂）
        try
        {
            var orbQueue = pcs.OrbQueue;
            if (orbQueue != null)
            {
                result["orbs"] = orbQueue.Orbs.Select((orb, i) => new Dictionary<string, object?>
                {
                    ["index"] = i,
                    ["id"] = orb.Id.ToString(),
                    ["type"] = orb.GetType().Name.Replace("Orb", ""),
                    ["name"] = TryFormatted(orb.Title),
                    ["hover_tips"] = HoverTipExporter.ExportHoverTips(orb.HoverTips),
                    ["passive"] = (int)orb.PassiveVal,
                    ["evoke"] = (int)orb.EvokeVal,
                }).ToList();
                result["orb_slots"] = orbQueue.Capacity;
            }
            if (player.Character?.Id.Entry == "REGENT")
            {
                result["stars"] = pcs.Stars;
            }
            var osty = player.Osty;
            if (osty != null)
            {
                result["osty"] = new Dictionary<string, object?>
                {
                    ["hp"] = osty.CurrentHp,
                    ["max_hp"] = osty.MaxHp,
                    ["block"] = osty.Block,
                    ["alive"] = osty.IsAlive,
                    ["powers"] = ExportPowers(osty.Powers),
                };
            }
        }
        catch (Exception ex) { result["mechanic_export_error"] = ex.Message; }

        return result;
    }
}

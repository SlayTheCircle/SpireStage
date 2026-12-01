using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Runs;

namespace Sts2Harness;

internal static class RunRulesSnapshot
{
    internal static Dictionary<string, object?> ReadRun()
    {
        var state = RunSession.State;
        if (state == null) return null;
        return new()
        {
#if STS2_STABLE
            ["mode"] = "standard",
#else
            ["mode"] = state.GameMode.ToString().ToLowerInvariant(),
#endif
            ["ascension"] = state.AscensionLevel,
#if !STS2_STABLE
            ["is_custom"] = state.IsCustomGame,
#else
            ["is_custom"] = state.GameMode == GameMode.Custom,
#endif
            ["seed"] = state.Rng.StringSeed,
#if STS2_STABLE
            ["rotating_character"] = false,
#else
            ["rotating_character"] = state.Players.Single().ExtraFields.IsPlayingRotatingCharacter,
#endif
        };
    }

    internal static Dictionary<string, object?> ReadDominion()
    {
#if STS2_STABLE
        return null;
#else
        var state = RunSession.State;
        if (state?.GameMode != GameMode.Dread) return null;
        // Match the native top-bar tooltip. The configured rule remains public
        // even when the live Dominion has been removed for a boss encounter.
        var boss = state.Act.SecondBossEncounter ?? state.Act.BossEncounter;
        var dominion = boss.GetDominion();
        if (dominion == null) return null;
        var title = new LocString("ascension", "DREAD.title");
        title.Add("BossName", boss.Title);
        var combat = CombatManager.Instance.DebugOnlyGetState();
        return new()
        {
            ["id"] = dominion.Id.ToString(),
            ["name"] = GameText.TryFormatted(title),
            ["description"] = GameText.TryFormatted(dominion.Description),
            ["source_boss"] = new Dictionary<string, object?> {
                ["id"] = boss.Id.ToString(), ["name"] = GameText.TryFormatted(boss.Title) },
            ["hover_tips"] = HoverTipExporter.ExportHoverTips(dominion.ExtraHoverTips),
            ["active_in_combat"] = CombatManager.Instance.IsInProgress
                && ReferenceEquals(combat?.RunState, state) && combat?.Dominion?.Id == dominion.Id,
        };
#endif
    }
}

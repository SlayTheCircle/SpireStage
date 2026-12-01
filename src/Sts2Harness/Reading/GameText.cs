using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

using static Sts2Harness.RequestArgs;

namespace Sts2Harness;

internal static class GameText
{
    private static readonly System.Text.RegularExpressions.Regex ImgTagRegex =
        new(@"\[img(?:=[^\]]*)?\][^\[]*\[/img\]", System.Text.RegularExpressions.RegexOptions.Compiled);
    private static readonly System.Text.RegularExpressions.Regex BbTagRegex =
        new(@"\[/?[a-zA-Z_0-9]+(=[^\]]*)?\]", System.Text.RegularExpressions.RegexOptions.Compiled);


    internal static string PotionDescription(PotionModel p)
    {
        try { return StripBbCode(p.DynamicDescription.GetFormattedText()); }
        catch (Exception ex) { GD.PrintErr($"[Sts2Harness] potion text {p.Id}: {ex.Message}"); return LocText("potions", p.Id.Entry, "description"); }
    }

    internal static string TryFormatted(MegaCrit.Sts2.Core.Localization.LocString loc)
    {
        if (loc == null) return null;
        try { return StripBbCode(loc.GetFormattedText()); }
        catch (Exception ex) { GD.PrintErr($"[Sts2Harness] optional text export failed: {ex.Message}"); return null; }
    }

    internal static Dictionary<string, object?> SetLang(string lang)
    {
        try
        {
            MegaCrit.Sts2.Core.Localization.LocManager.Instance.SetLanguage(lang);
            GD.Print($"[Sts2Harness] language set to {lang}");
            return new Dictionary<string, object?> { ["type"] = "ok", ["lang"] = lang };
        }
        catch (Exception ex)
        {
            return Err($"set_lang failed: {ex.Message}");
        }
    }

    internal static string LocText(string table, string entry, string field)
    {
        try
        {
            var raw = field == null
                ? new MegaCrit.Sts2.Core.Localization.LocString(table, entry).GetFormattedText()
                : new MegaCrit.Sts2.Core.Localization.LocString(table, $"{entry}.{field}").GetFormattedText();
            return StripBbCode(raw);
        }
        catch
        {
            GD.PrintErr("[Sts2Harness] text lookup failed");
            return null;
        }
    }

    internal static string StripBbCode(string text) =>
        string.IsNullOrEmpty(text) ? text : BbTagRegex.Replace(ImgTagRegex.Replace(text, ImageText), "");

    internal static string MonsterName(MegaCrit.Sts2.Core.Models.MonsterModel monster)
    {
        try { return StripBbCode(monster?.Title?.GetFormattedText()); }
        catch (Exception ex) { GD.PrintErr($"[Sts2Harness] optional text export failed: {ex.Message}"); return null; }
    }

    internal static string CardDescription(CardModel c, PileType pile = PileType.Hand)
    {
        try
        {
            c.DynamicVars.ClearPreview();
            c.UpdateDynamicVarPreview(CardPreviewMode.Normal, c.CurrentTarget, c.DynamicVars);
            return StripBbCode(c.GetDescriptionForPile(pile, c.CurrentTarget));
        }
        finally { c.DynamicVars.ClearPreview(); }
    }

    private static string ImageText(System.Text.RegularExpressions.Match match)
    {
        string image = match.Value.ToLowerInvariant();
        if (image.Contains("star_icon")) return "★";
        if (image.Contains("energy")) return "⚡";
        return "[图标]";
    }
}

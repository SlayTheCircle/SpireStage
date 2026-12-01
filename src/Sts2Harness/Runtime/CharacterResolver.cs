using System;
using System.Linq;
using MegaCrit.Sts2.Core.Models;

namespace Sts2Harness;

internal static class CharacterResolver
{
    internal static CharacterModel ResolveCharacter(string name)
    {
        var all = ModelDb.AllCharacters.ToList();
        var exact = all.FirstOrDefault(c =>
            string.Equals(c.Id.Entry, name, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(c.Id.ToString(), name, StringComparison.OrdinalIgnoreCase));
        if (exact != null) return exact;
        var suffix = all.Where(c => c.Id.Entry.EndsWith("_" + name, StringComparison.OrdinalIgnoreCase)).ToList();
        if (suffix.Count == 1) return suffix[0];
        if (suffix.Count > 1)
            throw new ArgumentException(
                $"'{name}' matches {suffix.Count} characters — use full id: {string.Join(", ", suffix.Select(c => c.Id.Entry))}");
        throw new ArgumentException($"unknown character: {name} (available: {string.Join(", ", all.Select(c => c.Id.Entry))})");
    }
}

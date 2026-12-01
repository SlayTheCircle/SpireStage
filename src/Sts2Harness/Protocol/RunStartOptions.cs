using System;
using System.Text.Json;

namespace Sts2Harness;

internal sealed record RunStartOptions(string Character, string Seed, string Mode, int Ascension, string Language)
{
    internal static RunStartOptions Parse(JsonElement args)
    {
        string modeName = "standard";
        if (args.ValueKind == JsonValueKind.Object && args.TryGetProperty("mode", out var modeValue))
        {
            if (modeValue.ValueKind != JsonValueKind.String)
                throw new ArgumentException("mode must be standard or dread");
            modeName = modeValue.GetString().ToLowerInvariant();
        }
        if (modeName is not ("standard" or "dread"))
            throw new ArgumentException("mode must be standard or dread");
        int ascension = modeName == "dread" ? 10 : 0;
        if (args.ValueKind == JsonValueKind.Object && args.TryGetProperty("ascension", out var ascensionValue))
        {
            if (ascensionValue.ValueKind != JsonValueKind.Number || !ascensionValue.TryGetInt32(out ascension))
                throw new ArgumentException("ascension must be an integer");
        }
        if (ascension < 0 || ascension > 10) throw new ArgumentException("ascension must be 0..10");
        if (modeName == "dread" && ascension != 10)
            throw new ArgumentException("dread requires ascension 10 (or omit ascension)");
        return new(RequestArgs.ArgString(args, "character") ?? "Ironclad",
            RequestArgs.ArgString(args, "seed"), modeName, ascension, RequestArgs.ArgString(args, "lang"));
    }
}

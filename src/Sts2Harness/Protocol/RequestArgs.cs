using System.Collections.Generic;
using System.Text.Json;

namespace Sts2Harness;

internal static class RequestArgs
{
    internal static string ArgString(JsonElement args, string key) =>
        args.ValueKind == JsonValueKind.Object &&
        args.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() : null;

    internal static int? ArgInt(JsonElement args, string key) =>
        args.ValueKind == JsonValueKind.Object &&
        args.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number
            ? v.GetInt32() : null;

    internal static bool? ArgBool(JsonElement args, string key) =>
        args.ValueKind == JsonValueKind.Object &&
        args.TryGetProperty(key, out var v) && (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False)
            ? v.GetBoolean() : null;

    internal static Dictionary<string, object?> Err(string message) =>
        new() { ["type"] = "error", ["message"] = message };
}

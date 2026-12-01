using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace Sts2Harness;

internal static class AncientDialogueSnapshot
{
    private static readonly FieldInfo CurrentLine = typeof(NAncientEventLayout).GetField("_currentDialogueLine", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo Lines = typeof(NAncientEventLayout).GetField("_dialogue", BindingFlags.Instance | BindingFlags.NonPublic);

    internal static Dictionary<string, object?> Read()
    {
        if (NEventRoom.Instance?.Layout is not NAncientEventLayout layout) return null;
        int current = (int)CurrentLine.GetValue(layout);
        var lines = (System.Collections.ICollection)Lines.GetValue(layout);
        var container = layout.GetNode<Godot.VBoxContainer>("%DialogueContainer");
        return new() {
            ["current_line"] = current, ["has_more"] = current < lines.Count - 1,
            ["lines"] = container.GetChildren().OfType<NAncientDialogueLine>().Take(current + 1)
                .Select(line => GameText.StripBbCode(line.GetNode<MegaRichTextLabel>("%Text").Text)).ToList(),
        };
    }

    internal static bool HasMore => Read()?.TryGetValue("has_more", out var more) == true && more is true;
}

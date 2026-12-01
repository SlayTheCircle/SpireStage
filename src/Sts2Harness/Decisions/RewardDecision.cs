using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Rewards;

namespace Sts2Harness;

/// <summary>Async option input for the original CardReward.OnSelect loop, including rerolls.</summary>
internal static class RewardDecision
{
    internal sealed class View
    {
        internal CardReward Reward;
        internal IReadOnlyList<CardCreationResult> Options;
        internal IReadOnlyList<CardRewardAlternative> Alternatives;
        internal TaskCompletionSource<int?> Completion;
    }

    private readonly record struct Choice(CardModel Card, string Alternative);
    private static readonly Dictionary<NCardRewardSelectionScreen, View> Views = new();
    private static readonly Dictionary<CardReward, Choice> Choices = new();
    internal static CardReward StartingReward;
    internal static View Pending { get; private set; }
    internal static Task ActiveTask { get; set; }
    private static TaskCompletionSource _opened = NewSignal();
    internal static Task Opened => _opened.Task;
    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal static NCardRewardSelectionScreen Create(IReadOnlyList<CardCreationResult> options,
        IReadOnlyList<CardRewardAlternative> alternatives)
    {
        // Detached original Control: no scene, rendering, or UI callbacks. Only the option wait is used.
        var screen = new NCardRewardSelectionScreen();
        Views.Add(screen, new() { Reward = StartingReward, Options = options, Alternatives = alternatives });
        return screen;
    }

    internal static void TrackVisible(NCardRewardSelectionScreen screen,
        IReadOnlyList<CardCreationResult> options, IReadOnlyList<CardRewardAlternative> alternatives)
    {
        Views[screen] = new() { Reward = StartingReward, Options = options, Alternatives = alternatives };
    }

    internal static bool IsTracked(NCardRewardSelectionScreen screen) => Views.ContainsKey(screen);
    internal static bool IsDetached(NCardRewardSelectionScreen screen) => ModEntry.Testing && IsTracked(screen);
    internal static void Refresh(NCardRewardSelectionScreen screen, IReadOnlyList<CardCreationResult> options) => Views[screen].Options = options;
    internal static bool HasChoice(CardReward reward) => Choices.ContainsKey(reward);

    internal static async Task<int?> Wait(NCardRewardSelectionScreen screen)
    {
        var view = Views[screen];
        if (Choices.Remove(view.Reward, out var choice))
        {
            if (!ModEntry.Testing) await Task.Delay(850);
            return ToIndex(view, choice);
        }
        view.Completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Pending = view; _opened.TrySetResult();
        return await view.Completion.Task;
    }

    internal static void Choose(CardReward reward, CardModel card, string alternative)
    {
        var choice = new Choice(card, alternative);
        if (Pending?.Reward == reward)
        {
            var view = Pending;
            var index = ToIndex(view, choice);
            Pending = null; _opened = NewSignal();
            view.Completion.TrySetResult(index);
        }
        else Choices[reward] = choice;
    }

    private static int? ToIndex(View view, Choice choice)
    {
        if (choice.Card != null)
        {
            int index = view.Options.ToList().FindIndex(o => o.Card == choice.Card);
            if (index < 0) throw new ArgumentException("chosen reward card is no longer available");
            return index;
        }
        int alt = view.Alternatives.ToList().FindIndex(a => a.OptionId.Equals(choice.Alternative, StringComparison.OrdinalIgnoreCase));
        if (alt < 0) throw new ArgumentException("reward alternative is unavailable");
        if (view.Alternatives[alt].OptionId.Equals("REROLL", StringComparison.OrdinalIgnoreCase) && !view.Reward.CanReroll)
            throw new ArgumentException("reward has already been rerolled");
        return view.Options.Count + alt;
    }

    internal static void Remove(NCardRewardSelectionScreen screen)
    {
        if (Pending == Views[screen]) Pending = null;
        Views.Remove(screen);
        if (ModEntry.Testing) screen.Dispose();
    }

    internal static void Reset()
    {
        Pending?.Completion.TrySetCanceled(); Pending = null;
        if (ModEntry.Testing) foreach (var screen in Views.Keys.ToList()) screen.Dispose();
        Views.Clear(); Choices.Clear(); StartingReward = null; ActiveTask = null; _opened = NewSignal();
    }
}

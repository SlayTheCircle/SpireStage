using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.TestSupport;

namespace Sts2Harness;

/// <summary>Owns player choices while the original game awaits an external decision.</summary>
public class HarnessSelector : ICardSelector
{
    internal sealed class SelectionContext
    {
        internal string Kind = "select";
        internal string Prompt;
        internal string Source;
        internal bool Cancelable;
        internal int? MinOverride;
        internal EnchantmentModel Enchantment;
        internal int EnchantmentAmount;
        internal Func<CardModel, CardTransformation> Transformation;
    }

    public sealed class PendingSelection
    {
        public IReadOnlyList<CardModel> Options;
        public int MinSelect;
        public int MaxSelect;
        internal SelectionContext Context;
        internal TaskCompletionSource<IEnumerable<CardModel>> Completion;
    }

    internal sealed class PendingBundle
    {
        internal IReadOnlyList<IReadOnlyList<CardModel>> Bundles;
        internal TaskCompletionSource<IEnumerable<CardModel>> Completion;
    }

    private static PendingSelection _pending;
    internal static SelectionContext Context;
    internal static PendingBundle Bundle { get; private set; }
    private static TaskCompletionSource _opened = NewSignal();
    public static PendingSelection Pending => _pending;
    internal static bool HasPending => _pending != null || Bundle != null;
    internal static Task Opened => _opened.Task;
    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options, int minSelect, int maxSelect)
    {
        var list = options.ToList();
        if (list.Count == 0) return Task.FromResult<IEnumerable<CardModel>>(Array.Empty<CardModel>());
        var context = Context ?? new SelectionContext();
        _pending = new PendingSelection {
            Options = list, MinSelect = context.MinOverride ?? minSelect, MaxSelect = maxSelect,
            Context = context, Completion = new(TaskCreationOptions.RunContinuationsAsynchronously),
        };
        GD.Print($"[Sts2Harness] {context.Kind} pending: {list.Count} cards, min={_pending.MinSelect}, max={maxSelect}");
        _opened.TrySetResult();
        return _pending.Completion.Task;
    }

    public CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> options,
        IReadOnlyList<CardRewardAlternative> alternatives) =>
        throw new InvalidOperationException("card rewards require the asynchronous headless reward adapter");

    public static Task ResolveCards(List<CardModel> chosen) => CompleteCards(chosen, cancel: false);

    internal static Task CancelCards() => CompleteCards(new(), cancel: true);

    private static Task CompleteCards(List<CardModel> chosen, bool cancel)
    {
        var pending = _pending ?? throw new InvalidOperationException("no pending card selection");
        if (cancel && !pending.Context.Cancelable) throw new ArgumentException("this selection cannot be cancelled");
        if (!cancel && (chosen.Count < pending.MinSelect || chosen.Count > pending.MaxSelect))
            throw new ArgumentException($"select {pending.MinSelect}..{pending.MaxSelect} cards; got {chosen.Count}");
        if (chosen.Distinct().Count() != chosen.Count || chosen.Any(c => !pending.Options.Contains(c)))
            throw new ArgumentException("selection contains duplicate or unavailable cards");
        _pending = null;
        _opened = NewSignal();
        pending.Completion.TrySetResult(chosen);
        return Task.CompletedTask;
    }

    internal static Task<IEnumerable<CardModel>> ChooseBundle(IReadOnlyList<IReadOnlyList<CardModel>> bundles)
    {
        Bundle = new() { Bundles = bundles, Completion = new(TaskCreationOptions.RunContinuationsAsynchronously) };
        _opened.TrySetResult();
        return Bundle.Completion.Task;
    }

    internal static void ResolveBundle(int index)
    {
        var pending = Bundle ?? throw new InvalidOperationException("no pending bundle choice");
        if (index < 0 || index >= pending.Bundles.Count) throw new ArgumentException("bundle index out of range");
        Bundle = null; _opened = NewSignal();
        pending.Completion.TrySetResult(pending.Bundles[index]);
    }

    internal static void Reset()
    {
        _pending?.Completion.TrySetCanceled(); Bundle?.Completion.TrySetCanceled();
        _pending = null; Bundle = null; Context = null; _opened = NewSignal();
    }
}

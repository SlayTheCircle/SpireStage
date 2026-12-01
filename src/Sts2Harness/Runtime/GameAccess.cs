using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Runs;

namespace Sts2Harness;

internal static class GameAccess
{
    internal static bool IsLoading => 
#if !STS2_STABLE
        RunManager.Instance.IsChangingRooms ||
#endif
        RunManager.Instance.NetService?.IsGameLoading == true;
    internal static Player Player0 => RunSession.State?.Players.FirstOrDefault();
    internal static bool InPlayPhase(Player player) => player?.PlayerCombatState?.Phase == PlayerTurnPhase.Play;
    internal static List<Creature> AliveEnemies() => CombatManager.Instance.DebugOnlyGetState()?.Enemies
        ?.Where(e => e != null && e.IsAlive).ToList() ?? new List<Creature>();
    internal static bool HasDecision => HarnessSelector.HasPending || RewardDecision.Pending != null
        || CrystalDecision.Active != null || NOverlayStack.Instance?.Peek() != null;

    internal static async Task AwaitDecisionOrCompletion(Task task)
    {
        var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnOverlayChanged() => changed.TrySetResult();
        var stack = NOverlayStack.Instance;
        if (stack != null) stack.Changed += OnOverlayChanged;
        try
        {
            while (!task.IsCompleted && !HasDecision)
            {
                await Task.WhenAny(task, HarnessSelector.Opened, RewardDecision.Opened, CrystalDecision.Opened, changed.Task);
                changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
            }
            if (task.IsCompleted) await task;
        }
        finally { if (stack != null) stack.Changed -= OnOverlayChanged; }
    }

    internal static async Task WaitForActionExecutor()
    {
        var executor = RunManager.Instance?.ActionExecutor;
        if (executor != null) await AwaitDecisionOrCompletion(executor.FinishedExecutingActions());
    }
}

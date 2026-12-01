using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Events.Custom.CrystalSphereEvent;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Runs;

namespace Sts2Harness;

internal static class CrystalDecision
{
    internal static CrystalSphereMinigame Active { get; private set; }
    private static bool _rewardsComplete;
    private static TaskCompletionSource _opened = NewSignal();
    internal static Task Opened => _opened.Task;
    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal static void Open(CrystalSphereMinigame grid)
    {
        Active = grid; _rewardsComplete = false;
        grid.Finished += OnFinished;
        _opened.TrySetResult();
    }

    private static void OnFinished() => _rewardsComplete = true;

    internal static Dictionary<string, object?> Read()
    {
        if (Active == null) return null;
        var cells = new List<Dictionary<string, object?>>();
        for (int y = 0; y < Active.GridSize.Y; y++)
            for (int x = 0; x < Active.GridSize.X; x++)
            {
                var cell = Active.cells[x, y];
                cells.Add(new() { ["x"] = x, ["y"] = y, ["hidden"] = cell.IsHidden,
                    ["item_type"] = cell.IsHidden ? null : cell.Item?.GetType().Name });
            }
        return new() { ["width"] = Active.GridSize.X, ["height"] = Active.GridSize.Y,
            ["remaining"] = Active.DivinationCount, ["tool"] = Active.CrystalSphereTool.ToString(),
            ["tools"] = new[] { "Small", "Big" }, ["cells"] = cells, ["can_proceed"] = _rewardsComplete };
    }

    internal static void SetTool(string tool)
    {
        if (Active == null || Active.IsFinished) throw new ArgumentException("no active crystal sphere divination");
        if (!Enum.TryParse<CrystalSphereMinigame.CrystalSphereToolType>(tool, true, out var value)
            || value is not (CrystalSphereMinigame.CrystalSphereToolType.Small or CrystalSphereMinigame.CrystalSphereToolType.Big))
            throw new ArgumentException("tool must be Small or Big");
        Active.SetTool(value);
    }

    internal static async Task Click(int x, int y)
    {
        if (Active == null || Active.IsFinished) throw new ArgumentException("no remaining divinations");
        if (x < 0 || y < 0 || x >= Active.GridSize.X || y >= Active.GridSize.Y)
            throw new ArgumentException("crystal sphere coordinates out of bounds");
        if (!Active.cells[x, y].IsHidden) throw new ArgumentException("cell has already been revealed");
        await GameAccess.AwaitDecisionOrCompletion(Active.CellClicked(Active.cells[x, y]));
    }

    internal static async Task Proceed()
    {
        if (Active == null || !_rewardsComplete) throw new ArgumentException("finish divinations and reward decisions first");
        Active.Finished -= OnFinished; Active = null; _opened = NewSignal();
        NMapScreen.Instance.SetTravelEnabled(true);
#if STS2_STABLE
        await RunManager.Instance.ProceedFromTerminalRewardsScreen();
#else
        await RunManager.Instance.ProceedFromTerminalRewardsScreenAsync();
#endif
    }

    internal static void Reset()
    {
        if (Active != null) { Active.Finished -= OnFinished; if (!Active.IsFinished) Active.ForceMinigameEnd(); }
        Active = null; _rewardsComplete = false; _opened = NewSignal();
    }
}

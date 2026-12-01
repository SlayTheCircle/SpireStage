using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;

using static Sts2Harness.CharacterResolver;
using static Sts2Harness.RequestArgs;

namespace Sts2Harness;

internal static class RunSession
{
    private static RunState _runState;
    private static IDisposable _selectorScope;
    private static string _lastSeed;
    internal static RunState State => _runState;
    internal static string LastSeed => _lastSeed;

    internal static async Task StartRun(RunStartOptions options)
    {
        var (character, seed, modeName, ascension, lang) = options;
#if STS2_STABLE
        if (modeName != "standard") throw new ArgumentException("Dread requires the beta host");
        var mode = GameMode.Standard;
#else
        var mode = modeName == "dread" ? GameMode.Dread : GameMode.Standard;
#endif
        if (_runState != null)
        {
            throw new InvalidOperationException("run already active; abandon the current run first");
        }

        // 等 GameStartup 完成（ModelDb/存档/主菜单就绪）。Init 时点此 Task 可能仍在进行。
        if (NGame.Instance != null)
        {
            await NGame.Instance.GameStartupComplete;
        }
        if (!HarnessPatches.Applied)
            throw new InvalidOperationException("Harness patches failed to initialize; inspect ping and the host log before starting a run");
        CharacterModel charModel = ResolveCharacter(character);

        // 上一局（abandon/终局后）拆除是异步的：RunManager.State 是私有属性
        // （Cleanup 的 finally 里置空），用反射等它连同 NRun 场景一起清空。
        var stateProp = typeof(RunManager).GetProperty("State",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        for (int i = 0; i < 150; i++)
        {
            if (stateProp?.GetValue(RunManager.Instance) == null)
            {
                break;
            }
            await Task.Delay(100);
        }

        if (lang != null)
        {
            MegaCrit.Sts2.Core.Localization.LocManager.Instance.SetLanguage(lang);
        }

#if STS2_STABLE
        seed ??= SeedHelper.GetRandomSeed();
#else
        seed ??= mode == GameMode.Dread ? SeedHelper.GetRandomSeed()
            : "sts2cli_" + DateTimeOffset.UtcNow.ToUnixTimeSeconds();
#endif
        _lastSeed = seed;
        InstanceIds.Reset();
        HarnessSelector.Reset();
        RewardDecision.Reset();
        CrystalDecision.Reset();
        GD.Print($"[Sts2Harness] start_run {charModel.Id.Entry} mode={mode} seed={seed} ascension={ascension}");

        // 战斗与结算脱离帧等待（Cmd.Wait→no-op、action 队列不再逐帧泵）。
        if (ModEntry.Testing) NonInteractiveMode.AutoSlayerCheck = () => true;
        // 回合启动序列（逐张抽牌等）仍按帧步进等待；headless 下限帧会让每帧 16ms+，
        // 回合切换拖到秒级。解除限帧让其以 CPU 速度空转（NGame.cs:394 会按设置重新
        // 赋值，故在此覆盖之后每次开局都设）。
        if (ModEntry.Testing) Engine.MaxFps = 0;

        // 复刻 NGame.StartNewSingleplayerRun + NSceneBootstrapper 序列，但玩家用
        // UnlockState.all：沙箱是零进度新档，生产路径的 GenerateUnlockStateFromProgress
        // 会锁内容（涅奥纪元未揭示 → 跳过开局先古事件）。
        var player = Player.CreateForNewRun(charModel, UnlockState.all, 1uL);
        _runState = RunState.CreateForNewRun(
            new[] { player },
            ActModel.GetDefaultList().Select(a => a.ToMutable()).ToList(),
            Array.Empty<ModifierModel>(),
            mode,
#if STS2_STABLE

#else
            isCustom: false,
#endif
            ascension,
            seed);
        RunManager.Instance.SetUpNewSingleplayer(_runState, shouldSave: true, dailyTime: null);
        // 0.113 的选择器归当前局/玩家所有；初始遗物或入房钩子也可能立即要求选牌。
        _selectorScope?.Dispose();
#if STS2_STABLE
        _selectorScope = CardSelectCmd.UseSelector(new HarnessSelector());
#else
        _selectorScope = RunManager.Instance.CardSelectorStack.UseSelector(player, new HarnessSelector());
#endif
        await PreloadManager.LoadRunAssets(_runState.Players.Select(p => p.Character));
        await PreloadManager.LoadActAssets(_runState.Acts[0]);
        await RunManager.Instance.FinalizeStartingRelics();
        RunManager.Instance.Launch();
        NGame.Instance.RootSceneContainer.SetCurrentScene(NRun.Create(_runState));
        await RunManager.Instance.EnterAct(0, doTransition: false);
        return;
    }

    internal static Dictionary<string, object?> SaveCheckpoint(string path)
    {
        if (_runState == null) return Err("no run active");
        if (string.IsNullOrWhiteSpace(path)) return Err("save_checkpoint requires 'path'");
        if (GameAccess.IsLoading) return Err("game is loading — wait for the room boundary before saving");
        if (CombatManager.Instance.IsInProgress) return Err("in combat — checkpoint is room-boundary only (end or avoid combat first)");
        try
        {
            // 原版胜利后保存当前已完成房间；遗漏它会在读档时重新生成本层遭遇。
            var room = _runState.CurrentRoom;
            var save = RunManager.Instance.ToSave(room?.IsPreFinished == true ? room : null);
            using var ms = new System.IO.MemoryStream();
            System.Text.Json.JsonSerializer.Serialize(ms, save,
                MegaCrit.Sts2.Core.Saves.JsonSerializationUtility.GetTypeInfo<MegaCrit.Sts2.Core.Saves.SerializableRun>());
            System.IO.File.WriteAllBytes(path, ms.ToArray());
            GD.Print($"[Sts2Harness] checkpoint → {path} ({ms.Length}B, act={_runState.CurrentActIndex + 1} floor={_runState.ActFloor})");
            return new Dictionary<string, object?>
            {
                ["type"] = "ok", ["path"] = path, ["bytes"] = ms.Length,
                ["act"] = _runState.CurrentActIndex + 1, ["floor"] = _runState.ActFloor,
            };
        }
        catch (Exception ex)
        {
            return Err($"save failed: {ex.Message}");
        }
    }

    internal static async Task LoadCheckpoint(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !System.IO.File.Exists(path))
            throw new ArgumentException($"checkpoint not found: {path}");
        try
        {
            // TCP 监听先于启动完成；恢复也要遵守 StartRun 的初始化等待，避免并发预载。
            if (NGame.Instance != null) await NGame.Instance.GameStartupComplete;
            var bytes = System.IO.File.ReadAllBytes(path);
            var save = System.Text.Json.JsonSerializer.Deserialize(bytes,
                MegaCrit.Sts2.Core.Saves.JsonSerializationUtility.GetTypeInfo<MegaCrit.Sts2.Core.Saves.SerializableRun>());
            if (save == null) throw new InvalidOperationException("checkpoint deserialize returned null");

            // 清当前局但不写败局历史——这是读档回溯，不是放弃。
            if (RunManager.Instance.DebugOnlyGetState() != null)
            {
                try { RunManager.Instance.CleanUp(graceful: true); }
                catch (Exception cleanupError) { GD.PrintErr($"[Sts2Harness] load cleanup: {cleanupError.Message}"); }
            }
            _runState = null;
            _selectorScope?.Dispose();
            _selectorScope = null;

            // NMainMenu 继续游戏同款序列。
            var runState = RunState.FromSerializable(save);
            await RunManager.Instance.SetUpSavedSingleplayer(runState, save);
            NGame.Instance.ReactionContainer.InitializeNetworking(new MegaCrit.Sts2.Core.Multiplayer.NetSingleplayerGameService());
            _runState = runState;
            _lastSeed = runState.Rng.StringSeed;
            InstanceIds.Reset();
            HarnessSelector.Reset();
            RewardDecision.Reset();
            CrystalDecision.Reset();
            if (ModEntry.Testing) NonInteractiveMode.AutoSlayerCheck = () => true;
            if (ModEntry.Testing) Engine.MaxFps = 0;
#if STS2_STABLE
        _selectorScope = CardSelectCmd.UseSelector(new HarnessSelector());
#else
            _selectorScope = RunManager.Instance.CardSelectorStack.UseSelector(runState.Players.Single(), new HarnessSelector());
#endif
            // 商店遗物等入房钩子可以立即选牌，必须在 LoadRun 前安装选择器。
            await NGame.Instance.LoadRun(runState, save.PreFinishedRoom);
            GD.Print($"[Sts2Harness] checkpoint ← {path} (act={runState.CurrentActIndex + 1} floor={runState.ActFloor})");
            return;
        }
        catch (Exception ex)
        {
            try { RunManager.Instance.CleanUp(graceful: true); }
            catch (Exception cleanupError) { GD.PrintErr($"[Sts2Harness] failed-load cleanup: {cleanupError.Message}"); }
            _runState = null;
            throw new InvalidOperationException($"load failed: {ex.Message}", ex);
        }
    }

    internal static Dictionary<string, object?> Abandon()
    {
        if (_runState == null) return Err("no run active");
        GD.Print("[Sts2Harness] abandon");
        // 官方 Abandon() 的 GuaranteeKillAllPlayers 在地图上（无战斗状态）会 NRE 猝死，
        // State 永不清。改为等价的终局记账 + 清理：OnEnded(败局) + CleanUp。
        // A completed run has already recorded its result and Dread streak.
#if STS2_STABLE
        try { RunManager.Instance.OnEnded(isVictory: false); }
#else
        try { if (!RunManager.Instance.HasRunEnded) RunManager.Instance.OnEnded(isVictory: false); }
#endif
        catch (Exception ex) { GD.PrintErr($"[Sts2Harness] abandon OnEnded: {ex.Message}"); }
        try { RunManager.Instance.CleanUp(graceful: true); }
        catch (Exception ex) { GD.PrintErr($"[Sts2Harness] abandon CleanUp: {ex.Message}"); }
        _runState = null;
        _selectorScope?.Dispose();
        _selectorScope = null;
        return new Dictionary<string, object?> { ["type"] = "ok", ["abandoned"] = true };
    }
}

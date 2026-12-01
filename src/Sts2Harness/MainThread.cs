using System;
using System.Threading;
using System.Threading.Tasks;

namespace Sts2Harness;

/// <summary>
/// 主线程编组：复用引擎自带的 GodotSynchronizationContext（每帧在主线程执行挂起的续接）。
/// 不自建 Node——动态加载的 mod 程序集里的 Godot 脚本默认不被引擎注册，
/// _Process 等虚方法回调不会生效（RitsuLib 的 EnsureGodotScriptsRegistered 即为此存在）；
/// 而同步上下文在 Init 时（主线程）捕获即可直接使用。
/// 客户端串行提交；服务超时不会取消任务，下一步须先查状态，避免重试已执行的动作。
/// </summary>
public static class MainThread
{
    private static SynchronizationContext _context;

    /// <summary>必须在主线程调用（ModInitializer 入口即满足）。</summary>
    public static void Capture()
    {
        _context = SynchronizationContext.Current;
        Godot.GD.Print($"[Sts2Harness] main-thread context captured: {_context?.GetType().Name ?? "null"}");
    }

    public static Task<T> RunAsync<T>(Func<Task<T>> work)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var ctx = _context;
        if (ctx == null)
        {
            tcs.SetException(new InvalidOperationException("main-thread context not captured"));
            return tcs.Task;
        }
        ctx.Post(async _ =>
        {
            try { tcs.TrySetResult(await work()); }
            catch (Exception ex) { tcs.TrySetException(ex); }
        }, null);
        return tcs.Task;
    }

    public static Task RunAsync(Func<Task> work)
    {
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ctx = _context;
        if (ctx == null)
        {
            tcs.SetException(new InvalidOperationException("main-thread context not captured"));
            return tcs.Task;
        }
        ctx.Post(async _ =>
        {
            try { await work(); tcs.TrySetResult(); }
            catch (Exception ex) { tcs.TrySetException(ex); }
        }, null);
        return tcs.Task;
    }
}

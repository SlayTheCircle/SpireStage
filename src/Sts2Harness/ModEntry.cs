using System;
using System.Threading;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Modding;

namespace Sts2Harness;

/// <summary>
/// Harness mod 入口。游戏 ModManager 在主菜单之前调用 Init
/// （OneTimeInitialization.ExecuteVeryEarly → ModManager.Initialize）。
/// 捕获主线程同步上下文并启动 TCP 控制通道。
/// </summary>
[ModInitializer("Init")]
public static class ModEntry
{
    public const string Version = "0.1.0";
    public static string Mode { get; private set; }
    public static bool Testing => Mode == "test";
    public static HarnessServer Server { get; private set; }

    public static void Init()
    {
        var args = OS.GetCmdlineUserArgs();
        var modes = args.Where(arg => arg.StartsWith("--spirestage-mode=")).ToArray();
        if (modes.Length != 1) return;
        Mode = modes[0].Substring("--spirestage-mode=".Length);
        if (Mode != "watch" && Mode != "test") return;
        int port = 9871;
        foreach (string arg in args)
        {
            if (arg.StartsWith("--harness-port=") &&
                (!int.TryParse(arg.Substring("--harness-port=".Length), out port) || port < 1 || port > 65535))
                throw new ArgumentException("invalid harness port");
        }
        MainThread.Capture();
        HarnessPatches.Apply();

        Server = new HarnessServer(port);
        var thread = new Thread(Server.Run) { IsBackground = true, Name = "Sts2Harness-TCP" };
        thread.Start();

        // C# 未处理异常不会改变引擎退出码（godotengine/godot#73515），
        // 唯一可靠的故障信号是我们自己的上报通道。
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            GD.PrintErr($"[Sts2Harness][FATAL] {e.ExceptionObject}");
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            GD.PrintErr($"[Sts2Harness][WARN-Unobserved] {e.Exception}");
            e.SetObserved();
        };

        GD.Print($"[Sts2Harness] listening on 127.0.0.1:{port}");
    }
}

using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace Sts2Harness;

/// <summary>
/// TCP 控制通道：127.0.0.1，行分帧 JSON，请求-响应。
/// stdout 留给游戏日志（flush_stdout_on_print），协议走独立端口避免混流。
/// </summary>
public class HarnessServer
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false,
    };

    private readonly int _port;
    private readonly SemaphoreSlim _commands = new(1, 1);
    // start_run 含资源预载，给长超时；其余命令 30s。
    private const int DefaultTimeoutMs = 30_000;
    private const int StartRunTimeoutMs = 120_000;

    public HarnessServer(int port)
    {
        _port = port;
    }

    public void Run()
    {
        var listener = new TcpListener(IPAddress.Loopback, _port);
        listener.Start(4);
        GDPrint($"[Sts2Harness] server thread running");
        while (true)
        {
            TcpClient client;
            try { client = listener.AcceptTcpClient(); }
            catch (Exception ex)
            {
                GDPrint($"[Sts2Harness] accept failed: {ex.Message}");
                break;
            }
            // 单客户端顺序接待；超时任务仍可能继续，协议说明先查状态。
            _ = ServeConnection(client);
        }
    }

    private async Task ServeConnection(TcpClient client)
    {
        try { await HandleClient(client); }
        catch (IOException ex) { GDPrint($"[Sts2Harness] disconnected: {ex.Message}"); }
        catch (Exception ex) { GDPrint($"[Sts2Harness] connection failed: {ex}"); }
    }

    private async Task HandleClient(TcpClient client)
    {
        using (client)
        {
            GDPrint("[Sts2Harness] client connected");
            var stream = client.GetStream();
            using var reader = new StreamReader(stream);
            var writer = new StreamWriter(stream) { AutoFlush = true };
            string line;
            while ((line = await reader.ReadLineAsync()) != null)
            {
                line = line.Trim();
                if (line.Length == 0) continue;

                System.Collections.Generic.Dictionary<string, object?> response;
                await _commands.WaitAsync();
                try { response = await Dispatch(line); }
                finally { _commands.Release(); }
                var payload = JsonSerializer.Serialize(response, JsonOpts);
                await writer.WriteLineAsync(payload);
                if (response.TryGetValue("type", out var t) && (string)t == "quit_result")
                {
                    return;
                }
            }
            GDPrint("[Sts2Harness] client disconnected");
        }
    }

    private async Task<System.Collections.Generic.Dictionary<string, object?>> Dispatch(string line)
    {
        string cmd;
        JsonElement args;
        try
        {
            using var doc = JsonDocument.Parse(line);
            cmd = doc.RootElement.TryGetProperty("cmd", out var c) ? c.GetString() ?? "" : "";
            args = doc.RootElement.TryGetProperty("args", out var a)
                ? a.Clone()
                : JsonDocument.Parse("{}").RootElement;
        }
        catch (Exception ex)
        {
            return Err($"invalid request: {ex.Message}");
        }

        // quit 不进主线程也能执行（只安排退出），其余统一编组 + 超时看护。
        if (cmd == "quit")
        {
            int code = 0;
            if (args.ValueKind == JsonValueKind.Object &&
                args.TryGetProperty("code", out var codeEl) && codeEl.ValueKind == JsonValueKind.Number)
            {
                code = codeEl.GetInt32();
            }
            GameDriver.ScheduleQuit(code);
            return new() { ["type"] = "quit_result", ["success"] = true };
        }

        int timeout = cmd == "start_run" ? StartRunTimeoutMs : DefaultTimeoutMs;
        var work = MainThread.RunAsync(() => GameDriver.Handle(cmd, args));
        var winner = await Task.WhenAny(work, Task.Delay(timeout));
        if (winner != work)
        {
            return Err($"timeout after {timeout}ms on '{cmd}' (main-thread task may still be in flight)");
        }
        try
        {
            return await work;
        }
        catch (Exception ex)
        {
            return new System.Collections.Generic.Dictionary<string, object?>
            {
                ["type"] = "error",
                ["message"] = $"{ex.GetType().Name}: {ex.Message}",
                ["stack_trace"] = ex.ToString(),
            };
        }
    }

    private static System.Collections.Generic.Dictionary<string, object?> Err(string message) =>
        new() { ["type"] = "error", ["message"] = message };

    private static void GDPrint(string msg)
    {
        // 经 Godot 日志走 stdout（flush_stdout_on_print），保证外部实时可见。
        Godot.GD.Print(msg);
    }
}

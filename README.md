# SpireStage

Playtest Slay the Spire 2 mods and watch agents play the real game. 游戏负责规则结算，SpireStage 把玩家可见的状态和合法操作交给测试脚本或 Agent。

**[Download v0.1.0 · 下载首版](https://github.com/SlayTheCircle/SpireStage/releases/tag/v0.1.0)** for Steam stable 0.111.1 or beta 0.114.0. Windows and native Linux were tested in both modes. See the [validation record](docs/validation.md) for run results and the WSL2 limitation.

## Test a mod · 测试模组

Install Python 3.10+ and your own Steam copy of the game. Extract the host ZIP matching your game branch. In a Python virtual environment install the downloaded wheel with `python -m pip install spirestage-0.1.0-py3-none-any.whl`. Pass the extracted `Sts2Harness` directory as `--host`. For a source checkout use `python -m pip install .`. Build the matching host with the .NET 9 SDK if working from source:

```sh
python scripts/build-host.py "/path/to/game" --output host
spirestage doctor --game "/path/to/game"
spirestage launch --mode test --game "/path/to/game" --host host
```

Use one terminal for the game. In a second terminal run `spirestage verify`. Add each unpacked mod and its dependencies with repeated `--mod PATH`. Each launch prepares a fresh installation and separate save directory. Allow enough space for an extra game copy per session. The launcher prints the save path. The launcher removes its temporary game copy and sandbox save data on exit. Export any test report to a separate path.

从源码安装需 Python、.NET 9 SDK 和自己安装的游戏。按上面三条命令构建匹配的宿主，检查版本，并启动隔离测试。另开终端运行 `spirestage verify`。用 `--mod` 分别指定角色模组和依赖的完整目录。

## Watch an agent · 观看 AI 爬塔

![真实对局中的铁甲战士 / Ironclad in a live agent session](docs/media/watch.webp)

Use the same launch command with `--mode watch` to open a visible game window. In your agent's MCP configuration register a local **stdio** server with command `spirestage` (the absolute path inside the virtual environment also works) and arguments `["mcp"]`.
```json
{
  "mcpServers": {
    "spirestage": {
      "command": "spirestage",
      "args": ["mcp"]
    }
  }
}
```

On Linux systems using software rendering, add `--renderer opengl` to the watch launch and use a smaller game window. On a cold start, preloading may outlast the first request. Read the current state while the host finishes. Both processes default to loopback port 9871. Use matching `--port` options for concurrent sessions.

Ask your agent to list commands, start Ironclad on Standard A0, read the map and play each turn through the native terminal result. Use instance UIDs from each current observation. If an action times out, inspect the game state before choosing the next move. A simple reference policy is available in the checkout:

```sh
python driver/full_run.py --character ironclad --seed first-look --lang eng --log first-look.jsonl
```

将启动参数改为 `--mode watch` 即可观看。给 Agent 配置本地 `spirestage mcp`，让它开局、读取局面、选择路线、出牌，直至真实胜负。希望先看效果时，可以直接运行上面的参考策略。协议与观测字段见[中文协议](docs/PROTOCOL.md)。

## Development

See the [architecture](docs/architecture.md), [contribution guide](CONTRIBUTING.md) and [security policy](SECURITY.md).

The harness derives from SlayTheCircle's private sts2cli project at f4e2d22. The Python client and C# mod communicate via loopback JSON lines. For Python use `from spirestage import Client`. The game starts the listener only when launched with an explicit SpireStage mode. Test sessions can construct fixtures with the game's debug commands.

Report ordinary defects with the game version, branch, session mode and seed. Public CI runs the game-independent checks; runtime acceptance uses separately owned installations. [MIT license](LICENSE) applies to this project's own code. Users supply Slay the Spire 2, mods and all third-party runtime files separately.

## Reproduce a card regression · 复现卡牌问题

Start a fresh test session with RitsuLib and Ayaka. Run `python driver/example_frostwind.py` to compare the Frostwind Return preview with actual enemy HP loss with zero and one Frostveil Gate in discard. To verify failure reporting, start another fresh session and pass `--expected-zero 1`. The example prints expected damage, preview and measured damage before raising on a mismatch.

观赛时可从另一终端使用 `spirestage watch-control --pause` 或 `--resume` 暂停、恢复 Agent 的后续动作。用 `--delay-ms 1000` 将决策间隔设为一秒。游戏已经开始结算的动作会继续播放。

Slay the Spire 2 and the in-game footage shown here feature work by Mega Crit. SpireStage is an independent community project.

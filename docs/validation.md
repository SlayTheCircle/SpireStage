# v0.1.0 validation · 首版验收

| Platform | Stable 0.111.1 | Beta 0.114.0 |
|---|---|---|
| Native Windows | Watch and headless | Watch and headless |
| Ubuntu 24.04, x86-64 Linux kernel 6.8.0-151-generic in KVM | Watch and headless | Watch and headless |

Each combination reached the map, played legal cards and claimed a reward. Linux watch tests used Xvfb and Mesa software rendering. Each branch also produced a native terminal result in a real MCP-controlled spectator run. On seed `SpireStageShow`, Ironclad Standard A0, the stable run ended on floor 17 against Vantom and the beta run ended on floor 11 against Bygone Effigy. These runs demonstrate the interface and ordinary defeat handling. The sample is too small to estimate agent strength or a win rate.

Windows 与独立 Ubuntu 内核均完成两版的有窗口与无头验收。两局 MCP 试玩由 Agent 决策，记录采用游戏给出的原生终局。冷启动的软件渲染可能需要在首次请求超时后继续读取状态。

Windows stable 0.111.1 and beta 0.114.0 each passed the packaged launcher in both modes. A clean session reached the first combat through the map, played legal cards and took a reward. Closing the host released the temporary installation and profile.

Both branches also passed character-specific mechanics fixtures and ordinary single-player runs. An ordinary defeat counts only after the game reports the terminal result. The table records the terminal floor from each reference-policy run.

| Character | Stable | Beta |
|---|---|---|
| Navia | defeat, act 1, floor 17 | defeat, act 1, floor 14 |
| Charlotte | defeat, act 1, floor 9 | defeat, act 1, floor 7 |
| Dehya | defeat, act 2, floor 16 | defeat, act 1, floor 7 |
| Ayaka | defeat, act 1, floor 5 | defeat, act 1, floor 9 |
| Linnea | defeat, act 1, floor 12 | defeat, act 1, floor 6 |
| Varka | defeat, act 1, floor 14 | defeat, act 1, floor 11 |
| Cyno | defeat, act 1, floor 11 | defeat, act 1, floor 13 |

## Frostwind Return · 绫华机制回归

The fixture adds two Strength to Ayaka and two Vulnerable to the target. Both game versions produced these results:

| Frostveil Gates in discard | Expected | Target preview | HP loss |
|---|---:|---:|---:|
| 0 | 0 | 0 | 0 |
| 1 | 6 | 6 | 6 |

The negative control deliberately expects 1 in the first row and exits with a mismatch. Use a fresh test session for each case. Both branches additionally passed fixed scenarios for the Act 2 healing boundary, Winged Boots map choices and the A10 double-Boss path to the Architect.

两版在 Windows 上完成七角色机制与普通对局回归。上表的楼层来自参考策略的实机终局。专项夹具可以用调试指令布置场景，普通对局的胜负来自游戏。

## Development observations

The Windows and Linux host builds used in acceptance had identical method bodies on each game branch (471 on stable and 474 on beta). Their build metadata differed. The distributed host archives are the builds tested on native Linux.

In an exploratory WSL2 software-rendering run on beta 0.114.0 the Ironclad cleared the first boss and the process aborted during Act 2 with a native allocator error. The controller reported the disconnect and stopped. The cause was not established. WSL2 is recorded separately from native Windows and Linux testing.

# Candidate validation · 候选验收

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

In an exploratory WSL2 software-rendering run on beta 0.114.0 the Ironclad cleared the first boss and the process aborted during Act 2 with a native allocator error. The controller reported the disconnect and stopped. The cause was not established. WSL2 is recorded separately from native Windows and Linux testing.

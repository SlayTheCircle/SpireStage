# Contributing

For a protocol change, describe the player-visible behavior, affected game branches and how to reproduce it with a seed. For a new fixture, give an expected value independent of the harness output. Keep ordinary gameplay and debug-assisted setup distinguishable in evidence.

Run the game-independent Python tests and protocol checks before submitting a change. Build against a locally owned game installation and test each affected branch in an isolated session. Include the observed result and scope of the run in the pull request.

欢迎提供新机制夹具、协议适配、试玩记录和翻译。请写明游戏分支、种子、实际与预期结果。代码采用 MIT 许可。游戏程序集、存档、第三方素材与账号信息均留在本机。

Maintainer settings and private workspace conventions are in the [maintenance guide](docs/maintenance.md).

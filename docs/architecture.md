# How a session works · 会话架构

The launcher reads the Steam installation's release metadata and builds a temporary game directory containing the selected host and mods. The engine creates its profile under a unique session name. Closing the child returns control to the launcher, which removes both the staged files and its profile. Write reports to a directory outside the session to keep them.

The C# mod loads inside the game process. An explicit launch flag enables its loopback listener and chooses the watch or test behavior. The listener serializes JSON-line commands and marshals game access onto the Godot main thread. Reads export visible state; a play action uses the game's own action queue. A decision such as selecting a card may suspend settlement until the controller supplies the choice. Instance IDs are valid only for the current run.

MCP is a stdio adapter over the same Python client that the test drivers use. The agent owns the decisions. Test mode provides additional fixture and recovery commands and accelerates settlement. The two host builds account for differences in game APIs and advertise the available modes in the ping response.

宿主运行在游戏进程中。启动器为每次游玩单独放置模组和存档。Python 与 MCP 共用行分隔 JSON 协议，游戏状态读取和操作切回主线程，牌与敌人的实例号以本局为范围。遇到必选项时，结算等待控制端作出选择。慢速机器上开局可能超过请求时限，应先查询状态再继续。协议字段和异步选择见[协议参考](PROTOCOL.md)。

## Spectator coverage

Watch mode renders the native map, combat and ordinary card reward screen. The crystal-sphere event and some bundle or card-selection prompts currently expose their choices through the controller. Their on-screen presentation can differ from manual play. A mod-specific overlay without an adapter reports its screen type to the controller. The initial scope is single-player; multiplayer, daily runs and custom modes need separate validation.

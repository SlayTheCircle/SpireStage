# sts2cli Harness 协议参考（v0.3）

候选目标：STS2 0.111.1（Standard）及 0.114.0（Standard / Dread），单人、全部内容解锁。原版负责规则与结算；Harness 提供
玩家可见信息和明确选择。覆盖与证据见本页命令表及[候选验收记录](validation.md)。多人、每日/自定义、Dread 轮换连胜、档案发现与任意 Mod 自定义 UI 另行扩展。

TCP `127.0.0.1:<port>`，默认 9871，通过启动器的 `--port N` 指定。一行请求、一行响应：

```json
{"cmd":"get_state","args":{}}
```

单客户端串行请求。普通命令超时 30 秒，`start_run` 120 秒；超时不会取消游戏任务，先读取状态，
确认动作是否执行，再决定下一步。错误为 `{"type":"error","message":"..."}`，程序异常可能附带
`stack_trace`。错误不能一概当作安全可重试。挂起决策不受 120 秒自动代选限制，可以等待 Agent。
异步结算可能先返回暂态；以 `get_state.status`、决策块、按钮 `enabled` 和战斗 `phase` 判断。
`loading=true` 表示原版正在切房或加载，尚无待处理决策时 `status="waiting"`；此时禁止旅行和
保存 checkpoint，不能仅凭幕编号或地图出现就认定入幕钩子已经完成。已出现的必选仍应明确处理。

## 身份与文本

`id` 是模型身份，`uid` 是本局实例号。重复 id 会要求用 uid 消歧。永久牌组与战斗克隆各有身份；
同一实例在本局移动时保持 uid，开新局或读档重新分配，客户端应重新读取。敌人保留死亡但仍在场的
复活实体：`alive=false` 不代表战斗结束，不能作为目标。游戏是否结束以 `combat_in_progress` 和终局状态判断。

| 对象 | 参数 |
|---|---|
| 卡牌 | `card`: uid 或唯一 `CARD.ENTRY`；`cards`: uid/id 数组（兼容逗号字符串） |
| 敌人 | `target`: uid 或唯一 `MONSTER.ENTRY` |
| 药水 | `potion`: uid 或唯一 id；兼容 `potion_index` 为实际药水槽位 |
| 商店商品 | `card`/`relic`/`potion`: 唯一 id，或 `index` |
| 角色 | `character`: 原版名、完整 entry，或唯一后缀短名如 `navia` |
| 地图 | `col`,`row` |
| 奖励、事件、营火、宝箱、卡包 | 当前快照给出的 `index`/`option_index` |

索引可能在领取后变化，每次使用最新快照。卡牌名称、描述来自实际实例，包含升级与附着效果。
富文本标签剥离，能量图标为 `⚡`、星辰为 `★`，未知图片为 `[图标]`，不猜成能量。
`hover_tips[]` 包含原版词条、关联模型提示；静态图鉴与实际实例不同，不能用图鉴替代当前费用和计数。

## 读取

| 指令 | 参数与返回 |
|---|---|
| `ping` | Harness/游戏版本、`patches_applied` |
| `get_state` | 幕/层/房间、玩家 HP/金币/牌组大小、遗物计数/状态、实际药水槽及空位、`status`、`combat_in_progress`、`can_travel`/阻断原因 |
| `get_deck` | 永久牌组 `cards[]`，实际升级/附魔实例 |
| `get_pile` | `{pile:"draw"\|"discard"\|"exhaust"}`；抽牌堆按原版 UI 排序，不泄露抽牌顺序 |
| `inspect_card` | `{card,preview?:"upgrade"\|"enchant"\|"transform"}`；附魔/变形需要对应的当前选牌。副本预览不注册到对局、不消耗 RNG；随机变形只给候选/随机标记 |
| `inspect_model` | `{id:"CATEGORY.ENTRY"}`，支持 CARD/RELIC/POTION/POWER；卡牌含升级预览 |
| `get_codex` | `{character?}`，角色卡/遗物/药水池及初始内容，卡含升级与提示；无参数默认当前角色。codex 意为图鉴，与 Codex Agent 无关 |
| `get_map` | `nodes[]{col,row,type,children[]}`、当前位置、原版合法 `travelable[]`、Boss 与第二 Boss 的公开身份 |
| `get_combat` | 回合/相位、能量、手牌、敌人、可见能力、药水、牌堆计数；充能球/槽位、星辰和欧斯蒂状态 |

`get_state`、`get_map`、`get_combat` 都包含 `run`：`mode`（`standard` / `dread`）、
`ascension`、`is_custom`、实际 `seed`、`rotating_character`（当前新局固定 false）。
这些字段来自当前原版 RunState，读档后同样反映实际模式。

三种快照还包含 `dominion`，Standard 为 null。Dread 为本幕最终 Boss 的公开支配信息：
`id`、`name`、`description`、`source_boss {id,name}`、`hover_tips[]`、`active_in_combat`。
第三幕支配来自第二 Boss；说明在地图上即可读取，`active_in_combat` 仅在当前原版战斗实际携带
该支配时为 true。正式 Boss 战移除支配但仍保留 Boss 自身恐惧强化，说明块不会因此消失。
动态伤害与延迟效果应结合实际 powers 的 `display_amount`、描述和手牌合法性读取，不能用
支配的层数代替最终伤害。

`get_state` 的可选块：

- `event`: id/name/description/finished、options 的文本/locked/enabled/提示；先古 `dialogue.lines`
  是已经显示的对白，`has_more` 表示需要继续展开。
- `rest_site.options`: 原版生成的 id/name/description/enabled。
- `shop`: 实际卡/遗物/药水效果、价格、库存；卡牌的 `cost` 是金币价格，`card_cost` 是能量费用。
  已售条目保留 index/cost/stocked，不再携带已清空的模型。
- `rewards_screen`: complete、全量奖励按钮，含 enabled/skipped/can_take、金币数量/实际遗物或药水/
  卡牌候选及 alternatives；药水满槽时不可领取。
- `card_select`: min/max/kind/prompt/source/cancelable/options。
- `bundle_select.bundles`: 各捆 index 和实际 cards。
- `card_reward`: 奖励重掷等流程正在等待的当前卡牌与替代项。
- `crystal_sphere`: 工具、剩余次数、网格、已揭示 item_type、can_proceed。隐藏格子不暴露奖励位置。
- `treasure`: opened、可见遗物及 enabled；开箱之前无隐藏遗物信息。
- `game_over`: victory、seed、死亡原因、幕/层。

地图打开时 `room_type="Map"`，`underlying_room_type` 保留底层房间。关闭的奖励屏不作为待决策导出。
未知覆盖屏明确为 `status="unsupported_screen"`、附带 overlay_type，不能用正常离房强行绕过。

卡牌包含费用/X 费/星辰费用、类型、目标、升级等级、词条、附魔/负面附着、提示。
实际手牌含 can_play/unplayable_reason/prevented_by。`stats` 是原版动态变量预览中的主要值，
`stats_base` 是全部组件；不能把 BonusDamage 等组件自行累加。`damage_by_target` 使用原版目标预览。
这些都是 UI 预览，不能保证完整最终伤害；限伤、随机效果、X 费和后续钩子仍需结合原版文本与局面。
读取失败可能给出 preview_error/export_error，不能把缺失值当成零。

## 正常操作

| 指令 | 参数与语义 |
|---|---|
| `start_run` | `{character="ironclad",mode="standard",seed?,ascension?,lang?}`；Standard 默认 A0、允许 0..10；Dread 默认 A10，仅接受显式 10；先 abandon 当前局 |
| `set_lang` | `{lang:"zhs"}`，语言代码遵循游戏 |
| `travel` | `{col,row}`，当前可旅行且在原版合法集合；支持翼靴，不能绕过战斗或待决策 |
| `advance_dialogue` | 点击原版先古对白继续按钮 |
| `choose_event` | `{option_index}`，按钮必须就绪且不锁定；效果出现待决策时早返回 |
| `rest_option` | `{index}`，以快照的选项为准 |
| `leave` | 正常完成房间/可离开商店后打开原版地图；不强制结束房间 |
| `proceed` | 当前原版继续按钮；奖励未处理完时报错，宝箱可明确不领取；Boss 走原版过幕/双 Boss/建筑师路径 |
| `skip_rewards` | 明确拒领剩余奖励并点击原版继续，**会离开奖励屏** |
| `treasure_open` | 只开箱，不代领 |
| `treasure_claim_relic` | `{index}`，领取当前可见宝箱遗物 |
| `buy_card` / `buy_relic` / `buy_potion` | 对应 id 或 index，原版购买及拾取效果，支持假商人库存 |
| `remove_card` | 原版商店删牌，触发待选牌 |
| `play_card` | `{card,target?}`，AnyEnemy 多个活敌必须给目标 |
| `end_turn` | 原版结束回合，可能返回待选牌/奖励/暂态 |
| `use_potion` / `discard_potion` | `{potion,target?}`，原版使用/移除条件 |
| `select_cards` | `{cards:[uid,...]}`，显式 `[]` 表示选零张，仍须满足 min/max，拒绝重复/不存在的实例 |
| `cancel_selection` | 只允许 cancelable 的原版选牌；取消和选零张不同 |
| `select_bundle` | `{index}`，明确选一捆，不自动取第一捆 |
| `abandon` | 放弃记账和会话清理；同进程可继续开局 |
| `quit` | `{code=0}`，受控退出专用宿主 |

普通卡奖励首次操作：`pick_reward_card {card,reward_index?}` 或 `{skip:true}`，然后
`take_reward {index}`。多个卡奖励必须指定 reward_index；`take_reward` 卡奖励必须已声明选择。
其他奖励直接 `take_reward {index}`。跳过按钮可能仍保留，skipped=true 后不能重复领取。

`pick_reward_card {alternative:"REROLL"|"SACRIFICE",reward_index?}` 使用快照中的原版替代项。
REROLL 领取后再次挂起 `card_reward`，Agent 使用新的候选再次调用 pick_reward_card；这次无需
再次 take_reward。献祭等沿用原版效果和计数。不会在重掷之后悄悄取得第一张牌。

Dread 使用原版 `GameMode.Dread`、非自定义局和空 modifiers；原版负责初始及后续幕的进阶诅咒、
支配、Boss 强化和双 Boss。知识恶魔支配在第一回合抽牌前要求二选一，通过已有 `card_select` /
`select_cards` 完成，不可跳过或取消。`mode` 不接受 Blitz、Daily 或自定义 modifier。
显式 seed 是 Harness 的可复现沙箱能力；原版 Dread 菜单不允许自选种子，沙箱结果不能冒充
个人档案的官方连胜记录。全内容沙箱不要求先刷满 DreadEpoch 解锁进度。

水晶球：`crystal_set_tool {tool:"Small"|"Big"}` → `crystal_click {x,y}`，处理其中的奖励决策，
直到 can_proceed=true 再 `crystal_proceed`。不能重复揭示同格或提前离开。

## 存读档与排障

`save_checkpoint {path}` 保存原版房间边界快照；战斗中拒绝保存。不是战斗中逐步回放系统。
`load_checkpoint {path}` 按原版读取快照，回到其房间边界语义，重置 Harness 实例寻址；读档属于
明确回溯，不能作为一局正常游戏的验收证据。不要在未完成的选牌或小游戏中制作可恢复性承诺。

排障指令独立于普通玩法，并记录 `[RECOVERY]`：

- `debug_state`：动作队列/同步器观察。
- `debug_console {command}`：原版开发控制台，可用于构造验收夹具。
- `debug_travel {col,row}`：跳过正常路线限制。
- `debug_force_leave`：强制恢复离房。
- `debug_give_rewards`：手工发放奖励；旧名 `give_rewards` 仅兼容保留。

正常游玩驱动不能用排障指令掩盖卡死或获得通关。空敌人列表、实验体倒地、两场遭遇之间的间隙，
均不能单独证明胜利。暂态稍后重查；无进展应保留证据并报告。

## 专用宿主与验证入口

`local_dev/runtime.env` 可设置研究工程 `STS2_PROJECT_DIR`，或导出宿主的 `STS2_RUNTIME_DIR`／`STS2_EXECUTABLE`；
`scripts/run-headless.sh` 用独立 userdata、关闭 Steam。
Mod/框架包放宿主程序旁的 `mods/`；角色发现不代表任意自定义 UI 自动适配。
`scripts/build-mod.sh --build-only` 只构建，默认部署会拒绝覆盖运行中的宿主 DLL。
行为基线、规则、功能、特殊交互和读取不变性驱动见 `driver/acceptance_*.py`；普通操作冒烟见
`driver/full_run.py`。它们的覆盖与证据边界见[实施验证](dev/implementation-status.md)。
七角色完整批跑使用 `python3 driver/acceptance_batch.py`，宿主管理、机制夹具、正常对局与
报告分类见[批跑说明](CHARACTER-ACCEPTANCE.md)。

观看模式允许使用 `watch_control {paused?,delay_ms?}` 暂停后续决策或设置 0–10000 毫秒的动作间隔。测试命令仅在显式测试会话中开放。

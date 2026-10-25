# 事件系统（T10）实现说明
> ## ⚠️ 本文描述的是**旧模型**（2026-10 上旬的"事件图"+ 奖励三选一），已被取代
>
> 2026-10-25 起事件系统改成 **JSON 剧情 = 平铺模块表**：
> `EventGraphView` / `EventEngine` / `EventRuntime` / `EventCatalog` / `EventPath`
> 与"奖励三选一"全部下线。
>
> - 现在的规格 → `Assets/Scripts/UI/Plan/2026-10-22-事件模块化设计.md`
> - 现状与待办 → `2026-10-22-事件模块化改造计划.md`、`2026-10-24-事件系统代码修正清单.md`
> - 内容格式 / 测试流程 / Core 变更 → `Assets/Docs/变更说明-2026-10-25-事件模块化.md`
>
> 下面的内容只作为**历史设计记录**保留（讲清"为什么当初那样做"），**不要照它写代码**。
> 给 T2 列车 / T4 探险 / T5 手牌 / T6 UI 的对接说明。**本文件描述的是 Events/ 目录重构后的「事件图」版逻辑**：
> 事件系统是**纯逻辑**（不含任何 UI），可以**同时存在多条事件**，界面由 T6 自己画。

## 0. 一句话

事件系统管四件事：**按区域+地形出事件牌池 → 开一条事件链 → 玩家拖牌回应 → 沿箭头走到下一张 → 奖励三选一 → 结算**。
它不画界面、不碰列车、不碰地图，只通过 `Services` 与别人说话。

**一条事件 = 在一张「事件图」上走一趟。** 老版本在发布瞬间就把整条链拼死成一个牌序列
（`BuildChain` + `AppendUnique`），同一条链里不可能出现两张相同的牌，也没法按玩家的回应分叉。
现在改成图：一个**节点**是「一张事件牌 + 它旁边的回应槽位 + 从它指出去的箭头」，
发布时只知道起点，**后面走到哪张牌由玩家的回应 + 世界条件决定**。

## 1. 文件

| 文件 | 作用 |
| --- | --- |
| `Assets/Scripts/Events/EventSystem.cs` | 单例 + 注册表 + 调度（实现 `IEventSystem` 与 `IEventRegistry`） |
| `Assets/Scripts/Events/IEventRegistry.cs` | **给 UI 的纯逻辑接口**：`EventStatus` / `IEventSnapshot` / `IEventRegistry` |
| `Assets/Scripts/Events/EventSnapshotView.cs` | 把内部状态翻成 UI 只读字段的翻译层（`internal`） |
| `Assets/Scripts/Events/EventDeckConfig.cs` | 事件牌库配置（ScriptableObject） |
| `Assets/Resources/EventData/EventDeck.asset` | **全局默认牌库**：5 张事件牌 / 2 张停车动作牌 / 1 张回应行动牌 / 3 张奖励牌 |
| `Assets/Resources/EventData/EventCatalog.asset` | **全局默认事件图**（示例图：5 节点 / 5 入口） |
| `Assets/Scripts/Events/EventSystemGameBoot.cs` | **唯一的初始化入口**：把事件系统挂到 `GameManager` 的 boot / shutdown 回调上 |
| `Assets/Scripts/Events/Editor/EventSystemDebugMenu.cs` | 菜单栏调试入口（Editor only）：`Snowrail → 事件系统调试` |

### 1b. `Assets/Scripts/Events/Model/`（纯逻辑，能在 dotnet 里断言）

| 文件 | 作用 |
| --- | --- |
| `Model/EventNode.cs` | 一个剧情节点：`Card`（脸面）+ `Slots`（槽位）+ `Edges`（出边）+ `Rewards` + `IsEntry` |
| `Model/EventEdge.cs` | 一根箭头：`ToNodeId` / `RequiredSlotIndex` / `Conditions` / `Weight` / `IsFallback` |
| `Model/EventSlot.cs` | 一个回应槽位 + `EventSlotPlacement`（**记的是图纸 id，不是实物 id**） |
| `Model/EventCatalog.cs` | 事件图总表（ScriptableObject）：`Find(id)` / `Entries` / `Validate()` / `CanReach()` |
| `Model/EventEngine.cs` | 推进引擎：`Start` / `Respond` / `Advance` / `BuildView` / `ValidatePlacements` |
| `Model/EventRuntime.cs` | 一条事件的运行时状态（时间 / 阶段 / 路径 / 回应锁定 / 奖励） |
| `Model/EventPath.cs` / `Model/EventGraphView.cs` | 走过的路 / 给 UI 的槽位+箭头快照 |
| `Model/EventCondition.cs` / `Model/EventEvaluator.cs` | 条件定义 + **纯函数**求值器（`EventContext` 全部从参数进来） |
| `Model/EventInstanceSave.cs` | 存档结构（存 id 不存引用；本轮还没接存档，先把结构钉死） |

> 分界：`EventSystem` 只管单例、Services、真实时间、随机数、世界状态打包、跨系统调用（`Services.Hand` / `Services.UI`）。
> 规则全在 `Model/` 里，**那部分不依赖 Unity 生命周期**，改完可以跑 `工具/T10/跑自检.ps1` 先验一遍。

## 2. 怎么启动（全局托管，不依赖场景挂载）

**什么都不用做。** 进 Play 时：

1. `GameManager.AutoBoot`（`[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)]`）建出全局 GameManager；
2. `EventSystemGameBoot.HookIntoGameManager` 在**同一时机**注册两个回调 ——
   boot：`EventSystem.InitializeFromResources()`；shutdown：`EventSystem.Reset()`；
3. `InitializeFromResources` 从 `Assets/Resources/EventData/` 加载 `EventDeck`（+ `EventCatalog`），
   调 `EventSystem.Initialize(deck, catalog)` 并注册 `Services.Events` / `Services.Get<IEventRegistry>()`。

> ★ 回调注册与 `AutoBoot` 谁先谁后都正确：`GameManager.AddBootCallback` / `AddShutdownCallback`
> 是**静态**入口，GameManager 还没建就先排队，已经建好就立刻入队/执行。

> ★ 换默认牌库 = 换这两个资产，不用改代码。路径常量在 `EventSystem.cs` 的
> `DefaultDeckResourcePath` / `DefaultCatalogResourcePath`。

> ★ `EventCatalog` 加载不到也能跑：系统会自动合成一份「每个事件牌各一个入口节点、后面没有箭头」的
> **兜底图**，效果等于老的"一张牌一个事件"，走的是同一套引擎代码。
> ⚠️ 但**别往 Resources 里放一份空的 `EventCatalog`**：`catalog != null` 会让它跳过兜底图，
> 结果是「节点 0 / 入口 0」，之后每一次 `Publish` 都失败，而启动日志看起来一切正常。

加载不到牌库时，所有业务方法只会打一条警告：
`[Events] 事件系统未初始化：全局默认牌库（Assets/Resources/EventData/EventDeck.asset）没加载成功。`

> 单例是全局的、跨场景存活；退出 Play 由 `GameManager.OnDestroy` 的 shutdown 回调 `Reset()` 兜底
> （关了域重载也不会残留）。

## 3. 两个接口，各给谁用

初始化后同时注册两个槽位：

| 拿法 | 接口 | 给谁用 |
| --- | --- | --- |
| `Services.Events` | `IEventSystem`（Core 里定义） | T2 列车停车、T4 探险开链、旧代码兼容 |
| `Services.Get<IEventRegistry>()` | `IEventRegistry`（Events/ 里） | **T6 UI**：读列表、拿图快照、切焦点、回应、领奖、结算 |

`IEventRegistry` 的用法（UI 只需要这几行）：

```csharp
var registry = Services.Get<IEventRegistry>();
registry.Changed += Refresh;                    // 列表变了就重画；不要在 Update 里轮询
foreach (var e in registry.ActiveEvents) { /* e.Status / e.CurrentCard / e.OfferedRewards / e.RemainingSeconds */ }

var view = registry.GetView(e.InstanceId);      // ★ 画槽位和箭头就读它（T10 只出数据，画是 T6 的事）
registry.Focus(e.InstanceId);                   // 玩家点了某一条
registry.Respond(e.InstanceId, playedCards);    // playedCards 是 List<CardInstance>，出牌由事件系统内部做
registry.ClaimReward(e.InstanceId, reward.Id);  // 三选一
registry.Finish(e.InstanceId);                  // 结算
```

* `ActiveEvents` 每次访问都会重建，**当场用完，不要跨帧缓存**；
* `Focus` 会把原本正在回应中的那条"停靠"回 `Published`，并收回它的临时行动牌；
* **回应传的是 `CardInstance` 实物，不是 id**：`CardInstance` 没有自己的 id（`CardInstance.Id` 返回的就是
  `Data.Id`），退化成字符串之后"同图纸有多张"时要么一张都找不到、要么打错玩家没拖的那张。
  临时行动牌和普通手牌在同一个只读视图 `Services.Hand.Hand` 里，靠 `Zone == CardZone.Temporary` 区分。

### 3b. 回应怎么落到槽位上

`Respond` 里事件系统会做四步，顺序很重要：

1. **分配槽位**：玩家拖进来的每一张实物牌，放进「第一个还没被占、而且接受它的」槽位
   （一个槽位恰好一张）。**任何一张放不下就整体拒绝**，状态不变、牌也不动，玩家可以重摆。
2. **引擎校验 + 锁定**：`EventEngine.Respond` 校验槽位（越界 / 同槽两张 / 类型不符 / 必填槽位空），
   通过后**锁定这个节点的回应**。
3. **出牌**：引擎接受了才调 `Services.Hand.TryPlayInstance`。
   （顺序反过来的话，校验没过时玩家的牌已经被横置掉了。）
4. **往前走一步**：`EventEngine.Advance` 按槽位 + 世界条件挑一根箭头。挑不到 → 这条链结束，进奖励阶段。

★ **空回应是合法的**：一张牌都不放也能提交，前提是节点上没有必填槽位。
节点**一个槽位都没有** = 这张牌不需要回应，直接提交空回应继续。

### 3c. 玩家「每个节点只能回应一次」

回应锁定之后箭头才会亮（`EventGraphView.ResponseLocked` / `EventEdgeView.Available`）。
不许在同一个节点上反复放牌刷条件。这是用户裁定 Q5-A，**没有"反悔 / 回溯"功能**（用户明确说不需要）。

## 4. 状态机

```
Publish ──► Published ──Focus──► Responding ──回应后没有任何箭头可走──► RewardsOffered ──ClaimReward──► Resolved
              │  ▲                 │                                       │                            │
              │  └──换焦点(停靠)────┘                                      └──Finish（不领奖直接收尾）────┘
              └──Abandon（丢弃）───────────────────────────────────────────────────────────────────────► Resolved
```

* `Responding` **同一时刻最多一条**——因为手牌的临时行动区（`AddTemporary`/`RecycleTemporary`）全局只有一份；
* `Published` 与 `RewardsOffered` 可以同时有多条（多事件并存就是靠这个）；
* `Resolved` 会在 `EventSystem.ResolvedLingerSeconds`（1 秒）后自动移出列表，也可以 `ClearResolved()` 立刻清；
* ★ `Responding → RewardsOffered` 不再是"第几张走完了"，而是**引擎判定当前节点没有任何箭头可走**。

## 5. 与其他系统的边界

| 谁 | 调什么 | 说明 |
| --- | --- | --- |
| T2 列车停车 | `Services.Events.RequestStopActions(hex)` | 拿到的**是动作牌**（下车/休息），不是事件牌 |
| T4 探险走到节点 | `Services.Events.StartChain(nodeId)` 或 `registry.Publish(card, nodeId)` | 按 `GetEventPool(region, terrain)` 出牌 |
| T10 → T5 手牌 | `AddTemporary` / `RecycleTemporary` / `IsInHand(instance)` / `TryPlayInstance(instance)` / `Add` | 事件系统自己调，别人不用管。**传 `CardInstance` 不传 id** |
| T10 → T6 UI | `IEventRegistry.GetView(instanceId)`（槽位 + 箭头） / `Services.UI?.ShowEventCard(card)` / `Services.UI?.ShowSettlement(chainId)` | ★ `IUISystem` 还没有实现类，后两个调用会静默跳过；`GetView` 是纯数据，T6 随时可以接 |
| 甲态（行驶途中突发事件） | `RollTravelEvent()` | **已实现 roll 与展示通道**：从当前事件池抽取事件牌并交给 `EventSystem.TravelEventPresenter`；触发时机与按列车/人物状态动态调整牌池仍待定 |

事件系统读全局状态（当前区域 / 格子 / 天气 / 时刻 / 角色 / 列车耐久）打包成 `EventContext` 供箭头条件求值；
地图取不到时地形按 `Snowfield` 算，取不到的数值一律给「任何 `x < 阈值` 都判不成立」的值，
**不会因为数据缺失就静默走错分支**。

## 6. 想调数值，改这几处

`Assets/Scripts/Events/EventSystem.cs` 顶部四个常量（都写了注释）：

```csharp
public const float DefaultTimeToLiveSeconds = 30f;   // 发布后多久没人接取就清理（0 = 不过期；开始处理即停表）
public const float ResolvedLingerSeconds   = 1f;     // 结算后在列表里停留多久
public const int   DefaultMaxConcurrentEvents = 5;   // 同时存在几条（运行时可改 registry.MaxConcurrentEvents，0 = 不限）
public const int   MaxRewardChoices = 3;             // 奖励三选一
```

牌库内容（哪张牌进哪个池）改 `Assets/Scripts/Events/EventDeck.asset`；
事件图（谁接谁、要什么牌、什么条件）改 `EventCatalog` 资产。**两处都不用动代码。**

## 7. 怎么在 Unity 里看效果（没有界面）

Play 模式下点顶部菜单 **Snowrail → 事件系统调试 →**（Editor only，**不用往任何场景里放东西**），
全部只往 Console 打日志：

| 菜单项 | 作用 |
| --- | --- |
| 发布 1 条随机事件（丙·开链并聚焦） | 从牌库随机取一张 Event 牌开链，日志给出实例 id |
| 排队发布 3 条（测试多条事件并存） | `Publish` **不抢焦点**：三条都挂在 `Published`，用「焦点切到下一条」逐条处理 |
| 焦点切到下一条 | 换焦点，旧的会停靠回 Published |
| 回应当前事件（把临时行动牌打出去） | 从手牌临时区取 1 张实物牌提交回应；当前节点没有槽位时自动按「空回应」推进 |
| **打印当前节点的槽位与箭头** | ★ 打 `GetView` 的内容：槽位要什么牌、有几根箭头、哪根亮着、不亮的原因。**T6 的箭头 UI 做出来之前用它核对图配得对不对** |
| 领取奖励 1 / 2 / 3 | 先选一条 RewardsOffered 的事件，再领第 N 张 |
| 结算当前事件 / 丢弃当前事件 / 清空已结算 | 收尾 |
| 打印事件列表状态 | `EventSystem.Describe()`：每条事件的阶段 / 走到第几步 / 剩余秒数 |

## 8. 已知未做（不是 bug）

1. **甲态（行驶途中突发事件）的触发机制与动态牌池**：`RollTravelEvent()` 已实现抽牌及展示通道，但由谁在何时调用、牌池如何随列车/人物状态变化仍待定；
2. **真箭头 + 拖拽槽位的 UI**：T10 只提供 `GetView(instanceId)`（数据）与
   `Respond(instanceId, playedCards)`（`IReadOnlyList<CardInstance>`，**传对象引用而不是 id**），画箭头是 T6 的事；
3. **结算画面**：`Services.UI.ShowSettlement` 依赖 T6 实现 `IUISystem`；
4. **停车/探险的真实调用方**：T2 / T4 还没实现，现在只能靠上面的调试菜单手动触发；
5. ~~只挂在 `SampleScene`~~ → 已全局化：任何场景点 Play 都有 `Services.Events`，不依赖场景挂载；
6. ~~`EventCatalog` 资产还没建~~ → 已建示例图 `Assets/Resources/EventData/EventCatalog.asset`；
   "给某个场景换一套特供牌库"的能力**已删除**（中间短暂有过一版场景作用域覆盖，为简化概念去掉了）；
7. **`IEventSnapshot.StepIndex` / `StepCount` 换了口径**：现在是"走到第几步 / 已走几步"，
   不再是"第几张 / 一共几张"（图里根本不存在总数）。要看"后面有几条路"请读 `GetView` 的箭头。

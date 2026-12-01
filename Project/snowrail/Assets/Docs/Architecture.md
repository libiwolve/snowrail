# Snowrail · 项目架构与分工（开工版 v1）

> 2026-09-16　适用：Unity **2022.3.62f3c1** + **URP 14.0.12**
> 工程位置：`E:\Desktop\my-project\snowrail\Project\snowrail`
> **本文档的定位**：把「谁负责哪块、彼此怎么说话、全局变量叫什么」先钉死。
> **本轮不做的事：不写任何玩法方程。** 所有功能都留成接口 + TODO，谁领了谁往里填。

> 2026-11-30 更新：上句为开工版历史范围。当前探险行走已接入 `ISurvivalSystem`，到达时统一推进时间并扣饱食、水分、体温；详见下方 6.1。

---

## 0 先说三条红线（组员开工前必读）

1. **全局状态只能有一份。** 所有跨子系统的数据都在 `Core/GameState.cs`。**禁止**在自己模块里另存一份"我自己那份生命值/时间/手牌"——6 个人各存一份，一周后必打架。
2. **跨子系统调用只走接口。** 你只 `Services.Map` / `Services.Train` 这样拿接口，**不要**引用别人的具体类（`HexMapRenderer` / `TrainMover` 之类）。谁改了内部实现都不该影响你。
3. **状态不挂场景。** 所有全局数据都在 `GameManager`（`DontDestroyOnLoad`）里，切场景不丢。场景里只放"表现"。

---

## 1 目录结构（谁的地盘写谁的名字）

```
Assets/
├─ Scripts/
│  ├─ Core/                ← 🔒 公共骨架（我维护，别人改动先提一声）
│  │   ├─ GameEnums.cs         枚举：天气/地形/职业/场景/列车状态…
│  │   ├─ GameState.cs         ★ 全局变量总表（唯一数据源）
│  │   ├─ GameEvents.cs        事件总线（解耦用）
│  │   ├─ Services.cs          系统注册表（拿接口的地方）
│  │   ├─ GameManager.cs       ★ 主 Manager（单例 / 时间推进 / 生命周期）
│  │   └─ Interfaces/
│  │       └─ IGameSystems.cs  全部子系统接口（一份看完）
│  ├─ Map/                 ← 子系统① 主场景：六边形地图 + 视差 + 地形判定
│  ├─ Train/               ← 子系统② 列车：破雾 / 行进 / 停靠 / 事件牌悬挂
│  ├─ Interior/            ← 子系统③ 横版剖面：状态一致性 + 车内点击交互
│  ├─ Exploration/         ← 子系统④ 外出探险：走格 + 调事件链（奖励由剧情里的 settlement 给）
│  ├─ Cards/               ← 子系统⑤ 手牌：物品栏 + 手感（三场景共用）
│  ├─ Events/              ← 子系统⑦ 事件：剧情 JSON（三类模块）+ 事件链实例 ★ 2026-09-17 独立；2026-10-25 改模块化
│  ├─ UI/                  ← 子系统⑥ UI/UX（**留空给 UI 同学**）
│  └─ Camera/              ← 运镜 / 转场（开场、下车、转场）
├─ Data/                   ← ScriptableObject 配置（地形表/天气表/区域表/事件表/卡表）
├─ Art/  Prefabs/  Scenes/  Audio/  Settings/
└─ Docs/                   ← 这份文档 + 各子系统自己的说明
```

**规则**：只在**自己的目录**里建文件；要动 `Core/` 先说要改什么。

---

## 2 六人分工表

| # | 子系统 | 目录 | 实现接口 | 本轮交付（可验收） |
|---|---|---|---|---|
| ① | **主场景地图** | `Map/` | `IMapSystem` | 六边形网格能铺出来 + 每个格子能查到地形；**停车判定点**能算出"停在哪一格/哪个区域"；相邻同类地形（连片树林）能整体好看地贴出来 |
| ② | **列车** | `Train/` | `ITrainSystem` | 长方体能前进/后退/停靠（**带惯性**）；破雾效果；停车时抛事件牌；事件牌从画面上方**像吊牌一样垂下** |
| ③ | **横版剖面** | `Interior/` | `IInteriorSystem` | 2D 剖面场景能进出；**与主场景状态一致**（主场景黑夜→车内也黑夜；路过地形→窗外换景色）；点击窗帘/床铺/仓库有反应 |
| ④ | **外出探险** | `Exploration/` | `IExplorationSystem` | 杀戮尖塔式节点图；角色牌当棋子移动、**每次移动消耗相同时间**；走到节点后**调事件系统**（不自己处理事件） |
| ⑤ | **手牌系统** | `Cards/` | `IHandCardSystem` | 手牌在**三个场景都能显示**；拖拽/使用/丢弃；被事件系统当"物品栏"调用；手感单独打磨 |
| ⑦ | **事件系统** ★新 | `Events/` | `IEventSystem` | 剧情库（按区域/地形挑）+ **模块推进** + 拖牌回应 + **就地结算**（奖励只来自 `settlement`，不再三选一） |
| ⑥ | **UI / UX** | `UI/` | `IUISystem` | 按 Figma 出 UI；**UI 同学自己心里有数**，我们只保证接口对得上（Core 里已有一份骨架 `UIManager`） |
| ⭐ | **运镜/转场** | `Camera/` | `ICameraDirector` | 开场：列车长室 → 沙盘；下车：牌桌转身 → 车门 → 暴风雪糊脸 → 探险地图（**待分配**） |

> **UI 那块的处理方式**：`IUISystem` 只声明"别人需要 UI 做什么"（显示事件弹窗、请求切场景、显示手牌…），**具体实现全空着**，UI 同学按 Figma 自己填。我们**不猜他的实现**。
>
> 2026-10-11 起 Core 里有一份**骨架** `Core/UIManager.cs`（`Services.UI`）：只有 `LoadUIPrefab` / `RequestSceneSwitch` 是真做事的，其余是带警告的占位 —— UI 同学可以往里填，也可以整个换掉。

---

## 3 ★ 全局变量总表（`Core/GameState.cs`）

> 字段来源都标了策划书出处。**改字段 = 改契约，改之前先在群里说。**

### 3.1 角色 `CharacterState`（每个玩家/NPC 一份）

| 字段 | 类型 | 说明 | 出处 |
|---|---|---|---|
| `Profession` | enum | 机械师 / 医护 / 探路者 / 护卫 | 六、6.1 |
| `Health` 生命值 | float | **清零 = 死亡** | 2.3 |
| `Satiety` 饱食度 | float | 随时间下降；**清零后开始扣生命值** | 2.3 |
| `Hydration` 饥渴度 | float | 同上 | 2.3 |
| `BodyTemperature` 体温 | float | **清零 = 死亡**；由耐寒度 + 环境温度决定降速 | 2.3 |
| `ColdResistance` 耐寒度 | float | 够就不掉体温，不够按时间掉 | 2.3 |
| `Spirit` 精神力 | float | 占位（策划书待补充） | 六、6.2 |
| `IsOnTrain` | bool | 外出探险时 = false | 4.4 |
| `SurvivalModifiers` | `List<SurvivalModifier>` | 按来源保存行动消耗修正与剩余行动次数，跨场景保留；通过 `Services.Survival` 修改 | 2026-11-30 |

### 3.1b 角色名册 `Characters`（`GameState.Characters`）★ 2026-09-22 改

本局所有人按 **id** 存，内部是 `Dictionary<string, CharacterState>`（以前是 `List`）。

| 成员 | 说明 |
|---|---|
| `All` | `id → 角色`。★ 优先用下面的方法；直接写要自己保证 `key == character.Id` |
| `Add(character)` | 建角流程用。返回 `false` = 没加进去（空 / `Id` 空 / id 重复） |
| `Get(id)` / `TryGet(id, out c)` | 按 id 查。找不到返回 `null`，**不兜底成"第一个角色"** |
| `Remove(id)` | 按 id 移除（人死了不一定要移除，看玩法） |
| `Alive()` | 还活着的角色（**顺序不保证**） |
| `IsPartyWiped()` | 全灭判定（策划书 2.3）。空名册 = `false` |
| `GameState.ControlledCharacterId` | ★ 玩家当前操控的角色 id（空 = 还没选人） |
| `GameState.ControlledCharacter` | 它的查询属性，找不到返回 `null`。UI 层默认显示这个人 |

> ⚠️ **两条代价**：① Unity **不序列化** `Dictionary`，以后做存档要在这个类里手写中转；
> ② 遍历**顺序不保证**，别依赖"第 0 个是谁" —— 将来要"上阵顺序 / 回合顺序"，请**另存一条数据**。
> ⚠️ **TODO（策划未定）**：操控的角色死亡后，是自动切下一个存活者还是保持显示？定了再实现，
> **不要在 `GameState` 里塞自动兜底**。
> ⚠️ 谁负责在建角完成后设 `ControlledCharacterId`：**建角流程**（尚未实现，现在是空）。

### 3.2 环境 `WorldState`

| 字段 | 类型 | 说明 | 出处 |
|---|---|---|---|
| `DayCount` / `HourOfDay` | int / float | 列车行驶时**一直流动**（比例待定） | 2.2 |
| `Weather` | enum | 晴/小雪/暴雪/暴风雪/冰雹/冰雾/极光/月光 | 旧版设计文档 |
| `OutsideTemperature` | float | **外部温度**（影响体温） | 2.3 |
| `CurrentRegion` | enum | 列车当前所在**六边形区域** | 4.1 |
| `CurrentHex` | HexCoord | 列车当前所在格 | 4.1 |

### 3.3 列车 `TrainState`

| 字段 | 类型 | 说明 | 出处 |
|---|---|---|---|
| `Durability` 损坏程度 | float | 越低越糟（旧原型用 0~100） | 5.4 |
| `Fuel` 燃料 | float | — | 5.2 |
| `Motion` | enum | 停靠 / 行驶 / 加速中 / 减速中 | 1b |
| `Direction` | enum | 前进 / 后退（**解锁反向火车头后可选**） | 4.2 / 11 |
| `ReverseLocomotiveUnlocked` | bool | 反向车头是否已解锁 | 11 |

### 3.4 资源 `ResourceState`

`Food` 食物 / `Water` 水 / `Fuel` 燃料 / `Material` 材料 / `Currency` 货币（待定）
→ 具体项目策划书 5.2 待补充，**先占位**。

### 3.5 卡牌分区 `CardZones`

| 字段 | 说明 | 出处 |
|---|---|---|
| `Hand` 手牌 | 三个场景共用 | 7.1 |
| `DrawPile` 抽牌堆 / `DiscardPile` 弃牌堆 | 牌库生命周期 | 7.1 |
| `Backpack` 背包 | 装备时从手牌移入背包 | 4.4 / 7.1 |
| `EquippedTags` 装备标签条 | 装备后以**标签条**形式挂在角色卡上 | 7.1 |

### 3.6 进度 `ProgressState`

`UnlockedHexes` 已探明格（**迷雾视野默认周围一格**，4.2）/ `VisitedNodes` / `Clues` 线索。

---

## 4 架构四原则

1. **单一数据源**：`GameManager.State` 是唯一真相。子系统的表现层从它读。
2. **读自由、写受控**：谁都能读 `GameManager.State`；**写**要经过自己的系统方法（因为写要配套发事件）。
3. **事件驱动**：状态变了发 `GameEvents`，UI 与表现层**订阅**，**不要每帧轮询**。
4. **接口隔离**：跨系统只认 `Services.Xxx`。

---

## 5 三条关键数据流（跨系统契约，最要紧）

### 流程 A【乙】停车 → 判定区域 → 掉「动作牌」（下车 / 休息）

```
玩家点「停车」
  → IUISystem 通知 ITrainSystem.Stop()
  → ITrainSystem 停下（走减速惯性）、发 GameEvents.TrainStopped(hex)
  → IMapSystem.GetTerrain(hex) / GetRegion(hex)   ← 记下"我停在哪"，供后面探险用
  → IEventSystem.RequestStopActions(hex)          ← 返回【动作牌】：下车 / 休息 …
  → 列车把这几张牌挂成吊牌垂下（选「下车」→ 进入外出探险）
```
> 出处：图2「另一个设计是我们在停车的时候，会从上面掉下来若干个卡牌，例如一个是下车，一个是休息类似的，为了方便我们衔接到杀戮尖塔式的走点图」。
> **注意**：这是**动作牌**（接下来干什么），**不是事件牌**。

### 流程 A2【甲】行驶途中的突发事件 ★ **触发机制待定**

```
列车正常行驶中
  → 触发：⚠️ 【待定】2026-09-17 群内讨论后再定（已实现第 3 层：抽牌 + 展示通道 `TravelEventPresenter`；
       第 1 层触发时机与第 2 层动态牌池仍未接，见 `Docs/EventSystem.md`）
       候选方案（主美/主设计师想法）：
         按【列车参数 + 人物参数】调整可用事件牌库 → 再从牌库里随机 roll
         例：某人上车前一次冒险受了伤 → 牌库加入「伤口恶化」→ 随机到就弹
  → 弹窗悬挂一张事件牌
  → 玩家按事件属性选择处理
  → 事件结束 → 回到车厢（列车继续行驶）
```
> 出处：策划书 2.1「列车行驶中可能出现事件（弹窗悬挂），玩家根据事件属性选择处理，事件结束后回到车厢」。
> ⚠️ **这条之前被我（AI）写错了**——曾把"停车掉下的动作牌"误当成"行驶突发事件"。两者是**两件事**，见上面的对照。

### 流程 A3【丙】下车探险 → 走到节点 → 节点事件（**这里才是"区域强相关"**）

```
IExplorationSystem.MoveToNode(nodeId)
  → 扣时间 / 资源（每次行动消耗相同时间）
  → IEventSystem.StartChain(nodeId)
  → 事件系统按【该节点所在区域 + 地形】从剧情库里挑一份剧情（`StoryLibrary.StoriesFor`）→ 开链
```
> 出处：图2「当玩家停车的时候会检测它现在停的节点在什么区域内，这样**在选择探险的时候**出现的事件类型就会和这个地区强相关」。
> **注意**：区域强相关讲的是**探险节点事件**（丙），不是停车动作牌（乙），也不是行驶突发事件（甲）。

### 流程 B：场景切换（UI ↔ 转场 ↔ 各场景）

```
IUISystem.RequestSceneSwitch(target)
  → ICameraDirector.PlayTransition(from, to, Color.black, onDone)   ← 运镜系统
  → GameManager.SetScene(target) + 发 OnSceneChanged
  → 各子系统按 OnSceneChanged 决定自己显示/隐藏、是否暂停更新
```
> 出处：11「点击右下角横版剖面图如何和主场景完成场景切换」+ 用户提的运镜链。

### 流程 C：手牌（三场景共用）

```
IHandCardSystem 只暴露「增/删/查/用」四个动作 + OnHandChanged 事件
  - 事件链里：IExplorationSystem 调 AddTemporary(行动牌) / RecycleTemporary()
  - 战斗牌桌：按装备发牌（7.1）
  - 装备：MoveToBackpack(cardId)，并在角色卡上加标签条（7.1）
  - 表现（拖拽/手感）由 Cards 子系统自己管，别人不碰
```

---

## 6 接口清单（`Core/Interfaces/IGameSystems.cs`）

所有子系统都实现 `IGameSystem`：

```csharp
public interface IGameSystem {
    void OnRegister(GameManager mgr);       // 注册时调用一次
    void OnSceneChanged(GameSceneId from, GameSceneId to);
}
```

| 接口 | 关键方法（★ = 新增；实现状态**以代码为准**：`IHandCardSystem` / `IEventSystem` 已落地，其余待认领） |
|---|---|
| `IMapSystem` | `TerrainType GetTerrain(HexCoord)` / `RegionType GetRegion(HexCoord)` / `bool IsExplored(HexCoord)` / `void RevealAround(HexCoord, int radius)` / `bool TryGetWorldPosition(...)` |
| `ITrainSystem` | `void Stop()` / `void MoveForward()` / `void MoveBackward()` / `bool TrySetDirection(...)` / `bool IsStopped` |
| `IInteriorSystem` | `void EnterCarriage(string)` / `void LeaveCarriage()` / `event Action<string> HotspotClicked` |
| `IExplorationSystem` | `bool EnterExpedition(HexCoord)` / `void MoveToNode(string)` / `void ExitExpedition()` / `bool IsExploring` |
| `ISurvivalSystem` | `IsReady` / `Preview(SurvivalAction, int minutes)` / `AdvanceAction(SurvivalAction, int minutes)` / `SetModifier(string characterId, SurvivalModifier)` / `RemoveModifier(string characterId, string sourceId)`；`AdvanceAction` 已含时间推进，不再额外调用 `AdvanceMinutes` |
| `IHandCardSystem` | `CardInstance Add(CardData, CardZone, string ownerId)` / `bool TryPlay(string)` / `void Discard(string)` / `bool MoveToBackpack(string, string)` / `void AddTemporary(IReadOnlyList<CardData>)` / `void RecycleTemporary()` / `IReadOnlyList<CardInstance> Hand` / `CardInstance FindInHand(string)` / **`bool TryPlayInstance(CardInstance)` / `bool DiscardInstance(CardInstance)` / `bool IsInHand(CardInstance)`** ★新 / `event Action OnHandChanged`。⚠️ 带 `string` 的重载按**图纸 id** 找牌（同图纸多张时命运不定），UI 拖拽与事件回应一律走 `CardInstance` 重载 |
| **`IEventSystem`** ★新 | `IReadOnlyList<CardData> GetEventPool(RegionType, TerrainType)`（丙·节点事件池）/ `IReadOnlyList<CardData> RequestStopActions(HexCoord)`（**乙·停车动作牌：下车/休息**）/ `CardData RollTravelEvent()`（**甲·行驶突发事件 → 触发机制待定**）/ `string StartChain(string sourceNodeId, string storyId = null)` ★2026-10-25 改（原来传 CardData 当事件）/ `CardData CurrentEvent` / `void Respond(IReadOnlyList<CardInstance> playedCards)` / `void ClaimReward(string, string toCharacterId)`（= Settle 的单张转发）/ `void FinishChain()` / `bool InChain` / `event Action<string> ChainStarted / ChainFinished`。★ 巨变：**已删 `OfferedRewards`**（奖励只来自剧情里的 `settlement`），详细见 `Assets/Resources/EventData/README.md` |
| `ICameraDirector` | `void PlayIntro()` / `void PlayTransition(GameSceneId, GameSceneId, Action onDone)` / `bool IsTransitioning` |
| `IUISystem` | `void ShowEventCard(CardData)` / `void RequestSceneSwitch(GameSceneId)` / `void ShowSettlement(...)` / `event Action StopOrDepartClicked` / `void RefreshWorldHud()` / **其余留空给 UI 同学** |

---

## 6.1 行动消耗（2026-11-30）

`GameManager` 启动时注册 `SurvivalSystem`，加载 `Assets/Resources/SurvivalRules.asset`。配置缺失或无效会明确报错并阻止新行走，不静默改用备用数值。配置资产可编辑或关闭消耗；计算、角色状态与反馈分开。

- 已接入口：棋盘逐格到达，以及旧节点到达。取消/重复到达不重复扣；读牌、暂停等待、普通 `AdvanceMinutes` 和自动行车不产生这套角色消耗。其他行动由负责模块显式接入。
- 初版每游戏分钟：饱食 −0.25、水分 −0.35。室外降温为 `max(0, 10 - 室外温度 - 耐寒度 × 0.5) × 0.002 × 分钟`；默认 −30℃、耐寒50时为 −0.03℃/分钟。体温保护线35℃，已低于35℃不自动回升；本批不增加饥饿/脱水/低温扣血或死亡规则。
- `Walk` 为普通行动，`Effort` 默认饱食/水分消耗 ×1.5；`Sheltered` 不受室外降温及天气倍率影响，`Outdoor` 读取全局天气与室外温度。调用方明确声明暴露条件，不从镜头或 `IsOnTrain` 猜测。
- 八种天气已有实际差异，见下表；极光改为减少饥渴消耗，不引入幸运新属性。天气牌使用短句描述，只列变化项；旁边动态说明直接读取 SurvivalRules 和当前携带物品，不再列普通行走的每格总消耗。
- `SurvivalModifiers`：同 `sourceId` 刷新替换，不同来源的百分比相加，例如 −0.25 与 +0.25 抵消；最后倍率限制在0至配置上限（默认3）。`remainingActions=-1` 持续到移除，正数每次成功的有耗时行动减1，0移除。按行动次数，不按分钟；仅作用于本框架结算。状态跨场景保留，尚不代表存档系统完成。
- `Preview` 只读；`GameEvents.SurvivalSettled` 给音效/表现提供角色、原因、实际分钟及实际扣除量。监听者只表现，不再扣数值；`CharacterChanged` 同步通知现有 HUD。现有探险反馈已能显示小数体温变化。

```csharp
var characterId = GameManager.Instance.State.ControlledCharacterId;
// 搜索等行动确认完成时调用一次；不要同时再调用 AdvanceMinutes。
Services.Survival.AdvanceAction(new SurvivalAction(characterId, "室外搜索",
    SurvivalActivity.Effort, SurvivalExposure.Outdoor), 2);

// 地点奖励示例（调用示范，当前剧情未自动授予）：未来三次行动水分消耗减少25%。
Services.Survival.SetModifier(characterId, new SurvivalModifier {
    sourceId = "location:supply-rest", displayName = "补给充足",
    hydrationPercent = -.25f, remainingActions = 3
});
```

事件接入时避免把同一项行走基础消耗又写进剧情扣值；剧情独立代价/奖励仍走原效果系统。

### 携带、食物与天气内容（2026-11-30 后续）

修车棚开场四张物品为原有罐头、扳手、水与地图残页。水仍受原补水教学影响：实际喝掉后会消耗，离开时并不凭空补发。

老周剧情在炉边对话后增加 `EVT-a2-heater` → `STL-a2-heater`，通过原一次性奖励领取 `ITM-pocket-heater`，ClaimId 为 `act1_a2_heater`；再次拜访已领取则跳过。领取仍受原手牌容量规则约束，可以不领；不改老周原配音和已有对话音频。

`CardData.CarriedSurvivalModifier` 为随身消耗修正：保温炉 `coolingPercent=-0.5`，即降温减少50%。只读角色 Hand/Backpack 及其中便携容器内容，不遍历仓库；拿取、放回、丢弃后预览立即变化，不授予残留的永久 buff。同 sourceId 的多个物品只算一次，随身配置 remainingActions 必须为−1。新物品沿用公共 Data/Cards、Cards/Textures/Faces、Cards/Materials、Prefabs/Cards 与 CardCatalog。

`CardData.SatietyOnUse` 与原 `HydrationOnUse` 共用普通出牌区消耗逻辑。开好的罐头恢复25饱食，净水恢复35水分；满值不消耗；一次只吃/喝一份，恢复按原属性上限夹取。点击查看不食用。剧情回应将实物交给牌桌，送给老周的食物不触发玩家恢复。原扳手开罐配方保留。

| 天气 | 饱食消耗倍率 | 水分消耗倍率 | 降温倍率 | 生命损失/室外行动分钟 |
|---|---:|---:|---:|---:|
| 晴朗 | 0.8 | 1 | 0.75 | 0 |
| 小雪 | 1 | 1 | 1 | 0 |
| 风雪 | 1.25 | 1.15 | 1.5 | 0 |
| 暴风雪 | 1.5 | 1.25 | 2 | 0 |
| 冰雹 | 1.15 | 1 | 1.25 | 0.2 |
| 冰雾 | 1 | 1.15 | 1.5 | 0 |
| 极光 | 0.75 | 0.75 | 1 | 0 |
| 月夜 | 0.9 | 0.9 | 1.25 | 0 |

保温炉与天气相乘：默认环境小雪每分钟降0.03℃，携带后0.015℃；暴风雪为0.06℃，携带后0.03℃。冰雹生命最低保留1，不治疗原本更低的生命；室内行动免除天气倍率、降温和天气伤害。仍不增加自动行车消耗、读牌损失、饥饿扣血、天气自动切换或保温炉燃料管理。

天气卡静态文字与 ContextCards.description 已按当前配置同步；未来调整倍率时也要同步卡面，动态说明始终读实际配置。用户后续要求文案不列无变化项：倍率1和生命损失0不显示，也不显示没有携带的装备；只保留天气短句和实际效果。验证入口 `Snowrail.EditorChecks.SurvivalChecks.Run` 在临时空场景验证基础与互动流程，包括文案一致性、领取/回访、赠送不自食、携带包/仓库切换、八天气与伤害保护线。不是两站鼠标全流程验收。

---

## 6.5 存什么形式？（策划 2026-09-17 问的三件事）

### ① 要不要数据库？**不要。** 用文件就行。

**`GameState` 本身就是存档结构**（所有类都标了 `[Serializable]`）。存档 / 读档就是把它序列化成 JSON 写文件：

```csharp
// 存档
string json = JsonUtility.ToJson(GameManager.Instance.State, true);
File.WriteAllText(path, json);
// 读档
JsonUtility.FromJsonOverwrite(File.ReadAllText(path), GameManager.Instance.State);
```

**本轮不做存档**（放在待办里），但**结构已经为它准备好了**——你往里加的字段只要是 `public` 且可序列化，存档自动带上。

### ② 手牌 / 时间按什么形式存？—— 手牌看下面「图纸 vs 实物」，时间就是普通字段

**时间**：就是 `WorldState` 里的两个普通字段 —— `DayCount`（第几天，int）+ `HourOfDay`（0~24，float）。`GameManager.TickTime()` 每帧往上加，加满 24 小时就进一天。**没有任何魔法**。

**手牌**：`GameState.Cards` 里的 5 个 `List<CardInstance>`（手牌 / 抽牌堆 / 弃牌堆 / 背包 / 临时区）。

### ③ ⭐ 卡牌：**「图纸」和「实物」要分开**（这是最容易踩的坑）

| | `CardData`（图纸） | `CardInstance`（实物） |
|---|---|---|
| 是什么 | **ScriptableObject**，一种卡的模板 | **普通 C# 类**，一张具体的牌 |
| 谁配 | 策划在 Project 面板里配（右键 → Create → Snowrail → 卡牌 图纸） | 代码运行时创建 |
| 放哪 | `Assets/Data/Cards/*.asset` | `GameState.Cards` 的各个 List 里 |
| 里面有什么 | id、名字、描述、类型、图标、允许的区域/地形、是否允许下车、Cost/Value | **指向哪张图纸** + 谁持有 + 是否横置 + 是否反扣 + 临时数值 + 堆叠数 |
| 能不能改 | **运行时绝对不要改！** | 随便改 |

**为什么不能改图纸**：图纸是**共用的**。你在运行时把 `cardData.Value = 5` 一改，场上**所有同款牌全跟着变**，而且**退出 Play 都不会恢复**（有些情况连 .asset 文件都被改脏了）。

> 口诀：**图纸只读，实物随便改。** 要"这张牌被 buff 了"，就改 `cardInstance.RuntimeValue`，不要碰 `cardInstance.Data.Value`。

---

## 7 待与你确认的四个冲突（**先别开工，看我列的**）

1. **六边形 vs 方格**：策划书说地图是**六边形区域（文明六式）**；但 Art Bible v3 冻结的承载网格是**方格（一格 = 32px = 100m）**。
   → 影响：视差分层的"层"是贴在一张平面上的，六边形只是**逻辑格**，两者**可以共存**（六边形决定玩法判定，贴图仍是自由笔刷）。**建议：逻辑层用六边形，表现层不管格子**。要不要按这个定？
2. **3D 只用在主场景 vs 现在整包是 URP 3D 工程**：Art Bible v3 说 3D 只给桌子/火车/摆件，地图是 2D 分层视差。工程是 3D 没问题，但要**明确"地图那层怎么进 3D 世界"**（建议：地图做成一张竖直贴片/平面 mesh，分层用多个平面错位做视差）。
3. **开场列车长室**（策划书图1）在 Art Bible 里**没出现过**——是新的美术需求（暖色调内景 + 锅炉火焰 + 窗外移动风景）。要单独立一条。
4. **手牌 = 物品栏**（用户第 4 点）：手牌在三场景都显示，但**横版剖面场景里它也是物品栏吗**？还是只有主场景/探险？这个决定 `IHandCardSystem` 要不要带"场景相关过滤"。

---

## 8 给组员的开工顺序（建议）

1. **今天**：各自把 `Core/` 读一遍，确认接口够不够用；不够**先在群里说要加什么**，别自己改 Core。
2. **第一步**：每个人先做**自己能独立跑通的最小可见效果**（不要等别人）：
   - ① 六边形网格能铺出来 + 点一下能查到地形
   - ② 长方体能带惯性前进后退
   - ③ 剖面场景能进出 + 一个可点热点
   - ④ 节点图能走一格 + 时间扣一次
   - ⑤ 手牌能显示、能拖
   - ⑥ 按 Figma 拼一个界面
3. **第二步**：再把接口接起来（照第 5 节的 A/B/C 三条流）。

---

## 9 ⚠️ Unity 工程与 git

- `Library/` 现在 **1865 MB**（自动生成物，**绝不能提交**）。
- 本地闸门 `.git/info/exclude` 已把 `工具/`（本机自检脚本）挡住 → `git add -A` 不会误传。
- **将来要把工程发上 GitHub 时**：必须配标准 Unity `.gitignore`（排除 `Library/ Temp/ Obj/ Logs/ UserSettings/ Build/`），并注意 **`.meta` 文件必须一起提交**。需要我弄的时候说一声。

---

## 10 这份文档的维护

- 谁改了 **Core 的接口或字段**，就在本文档对应小节更新一行，并在群里喊一声。
- 每个子系统可以在 `Assets/Docs/` 下放自己的 `README-子系统名.md`，写自己的实现细节——**但接口以本文档为准**。

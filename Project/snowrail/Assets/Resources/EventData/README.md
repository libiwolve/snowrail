# 事件 JSON 语法指导

> 原名 `Assets/Docs/变更说明-2026-10-25-事件模块化.md`。2026-11-13 挪到这里并改名为本目录的 README，
> 因为写事件的人第一时间打开的就是 `EventData/`。

> **本文只是「怎么用」，不是全部。** 碰事件系统之前，请按需看这四份（顺序就是从浅到深）：
>
> | 文档 | 它回答什么 |
> |---|---|
> | **本文** | 内容格式、effect 怎么写、测试流程、碰了 Core 哪些地方、临时牌怎么实现 |
> | `Assets/Scripts/UI/Plan/2026-10-22-事件模块化设计.md` | **规格**：为什么这么设计，模块/出口/结算/状态表/条件表达式的完整规则 |
> | `Assets/Scripts/UI/Plan/2026-10-22-事件模块化改造计划.md` | 阶段划分与现状、当前文件布局、还没闭合的事 |
> | `Assets/Scripts/UI/Plan/2026-10-24-事件系统代码修正清单.md` | **还没做的**（D1/D2/C5/C2 剩余）与施工顺序 |
>
> ★ 想改**内容**：至少扫一眼「设计」§2–§5（数据结构、出口、结算、Vars），别只看本文的示例。
> ★ 想改**代码**：先看「修正清单」，避免重复做已经做完的或做错的。
> ★ 排查**行为不对**：先看「设计」§3.4（effect 执行点）与本文 §2.5 的时间线。

---

## 一、故事事件的结构怎么改了

### 以前
一张 `CardData`（`Kind = Event`）= 一条事件；节点、箭头、条件都是 `.asset` 里的对象，
条件靠枚举（`EventConditionKind`）+ 一堆特化字段，编辑器里拖。

### 现在
**一条事件 = 一份 JSON 剧情 = 一张平铺的模块表**，模块之间靠 `id` 连：

```
EventStory（剧情）
├─ EntryModuleId      从哪个模块开始
├─ Vars（varsInt / varsStr）   剧情级状态，跨模块常驻
└─ Modules[]          三类模块
   ├─ node        出示一张牌，玩家点「继续」
   ├─ demand      出示 E 个槽位，玩家从手牌拖牌回应
   └─ settlement  出示 N 栏候选，玩家选牌（奖励 / 惩罚都只是"给玩家牌"）
```

每个模块都有：`exits`（出口 = 条件 + 权重 + 离开时效果）、
`onEnter` / `onResolve`（进入 / 玩家动作完成时执行的效果）、自己的一层 `Vars`（寄存器）。

三条硬规则：

1. **条件只读、效果只写**。条件里不许赋值；要改状态就写 effect，数组按顺序执行、**后者覆盖前者**。
2. **每个模块都要一次玩家动作**（放牌 / 选牌 / 点继续），引擎不会自己往前跑。
3. **奖励只来自 `settlement`**。没写结算模块 = 这条剧情没有任何奖励（链尾不兜底、不弹三选一）。

---

## 二、内容创作方要遵守的格式

### 2.1 放哪
`Assets/Resources/EventData/<storyId>.json`（UTF-8，无 BOM，当 TextAsset 用）。
示例：`Assets/Resources/EventData/example_boar.json`。

### 2.2 骨架

```json
{
  "storyId": "example_boar",
  "displayName": "示例：雪地里的野猪",
  "entryModuleId": "DMD-boar",
  "varsInt": { "hunted": false, "maxSteps": 20 },
  "varsStr": { "note": "随便写点什么" },
  "modules": [
    {
      "id": "DMD-boar",
      "kind": "demand",
      "label": "野猪",
      "varsInt": { "sawBoar": false },
      "onEnter": [ { "set": "module.sawBoar", "value": true } ],
      "slots": [
        { "index": 0, "label": "回应它", "optional": true, "acceptsKinds": ["Action", "Item"] }
      ],
      "exits": [
        { "to": "NOD-fight", "label": "正面应对", "weight": 2,
          "when": "slot0 == \"action_rest\"",
          "onTake": [ { "set": "story.hunted", "value": true } ] },
        { "to": "END-end", "label": "退开", "weight": 1 }
      ]
    },
    { "id": "NOD-fight", "kind": "node", "label": "击退野猪", "card": "event_wilderness_mountain",
      "exits": [ { "to": "STL-boar" } ] },
    { "id": "STL-boar", "kind": "settlement", "label": "结算",
      "offers": [ { "kind": "reward", "cards": ["reward_medical_kit", "reward_survival_rations"],
                    "minPick": 1, "maxPick": 1 } ],
      "exits": [ { "to": "END-end", "label": "结束" } ] }
  ]
}
```

要点：
- **只支持 `exits` 数组**：没有 `next`，没有 `to:null`；结束分支写 `"to": "END-end"`。
- **`END-end` 是保留伪 id**：不需要在 `modules` 里定义；剧情必须至少有一条显式的 `END-end` 出口。
- **兜底要显式写**：`"fallback": true` 的出口只在没有普通出口可走时才会被选中；没有兜底且普通出口全不成立 = 内容错误，运行期报 Error。
- 所有卡牌都写 **id 字符串**（不是引用）；id 必须能在 `CardCatalog.asset` 里查到。
- 变量必须先声明（`varsInt` / `varsStr`）才能被 effect 写；`story.xxx` 跨模块，`module.xxx` 只在本模块有效。
- **`set` 不会自动创建变量**：`story.a` 没在剧情 `varsInt`/`varsStr` 里、`module.a` 没在本模块声明 → 载入 **Error**；运行期兜底是 `Warn` + 跳过，不会偷偷建 key。
- 数量规则：至多 N = `minPick:0, maxPick:N`；至少 N = `minPick:N, maxPick:Cards.Length`；恰好 N = 两者相等。

### 2.3 顶层字段

| 字段 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `storyId` | string | ✅ | 全局唯一；`StartChain(sourceNodeId, storyId)` 用它 |
| `displayName` | string | | 日志/调试显示用（缺省就用 storyId） |
| `entryModuleId` | string | ✅ | 从哪个模块开始，必须存在，且**必须是 `node` 模块**（否则没有卡面封面，载入报 Error） |
| `rollingWeight` | object | | 出现权重：`base` × `regions` × `times` × `weathers`，全不写 = 等概率（见第六节） |
| `varsInt` / `varsStr` | object | | 剧情级变量声明（bool 写 `true/false`，内部记 1/0） |
| `modules` | array | ✅ | 平铺模块表；`id` 剧内唯一（字符串） |

> ⚠️ `allowedRegions` / `allowedTerrains` **已删除**（2026-11-04），写了会报 Error。
> 想表达"只在矿区出现"就写 `"regions": { "*": 0, "Mine": 1 }`。

### 2.4 模块

**所有模块通用：**

| 字段 | 说明 |
|---|---|
| `id` | string ✅ 剧内唯一（如 `"DMD-boar"`） |
| `kind` | string ✅ `node` / `demand` / `settlement` |
| `label` | 牌桌标题、日志用 |
| `varsInt` / `varsStr` | 本模块**寄存器**声明：进模块重建，离开即废 |
| `onEnter` / `onResolve` | effect[]，见 §2.5 |
| `exits` | 出口数组；**每个模块必须有**，不能为空；唯一的转移语法，没有 `next` |
| `next` | **已删除**：写了载入 Error |
| `canRewind` | **已删除**：旧 JSON 写了会被忽略；回退未实现 |
| `timeCostMinutes` | **已删除**：写了载入 Error；进入耗时用 `onEnter` 的 buffer + `applyTime` |

**每种 kind 各自要写的：**

| kind | 必写字段 | 说明 |
|---|---|---|
| `node` | `card` | 出示的卡牌 id（必须能在 `CardCatalog` 查到） |
| `demand` | `slots` | 槽位表，见 §2.4.3 |
| `settlement` | `offers` | 结算栏，见 §2.4.2 |

#### 2.4.1 出口 `exits`

| 字段 | 说明 |
|---|---|
| `to` | string ✅ 目标模块 id，或保留伪 id `END-end`；不能为空 |
| `label` | 牌桌上的箭头文字；也是记入 `StoryStep.TakenExitLabel` 的名字 |
| `weight` | 相对权重（不是百分比），默认 1；≤ 0 永远不会被随机选中 |
| `when` | 条件表达式；空 = 无条件 |
| `fallback` | 可选，`true` = 只在没有普通出口可走时使用的兜底出口 |
| `onTake` | effect[]，走这条出口时执行 |

选择顺序（引擎固定）：

1. 排除条件不成立的出口；
2. 先只在**普通出口**（`fallback != true`）中按 `weight` 加权随机；
3. 普通出口一个都没有时，才在 `fallback` 出口中按权重随机；
4. 两类都没有，或可用权重全 ≤ 0 ⇒ **内容错误**：打 Error 日志并强制结束。

**载入期校验**：同一模块的 `exits` 不能全部 `weight <= 0`；全 0 直接 Error，不等到运行期。

⚠️ 出口只在**本模块完成过一次玩家动作后**才参与求值（`ResponseLocked == true`）。
⚠️ 结束必须走显式 `"to": "END-end"` 出口；`exits: []` 不再表示“正常结束”。
⚠️ 旧 `next` / `to:null` 已删除；`fallback` 现在重新支持，但必须显式写 `true`。

#### 2.4.2 结算栏 `offers`

| 字段 | 说明 |
|---|---|
| `kind` | `reward` / `penalty` |
| `cards` | string[] ✅ 候选卡牌 id，不能为空 |
| `minPick` | 0 = 可以不选（底部显示「不要，继续」） |
| `maxPick` | 上限（点到第 maxPick+1 张会被 UI 挡住） |

一个 settlement 可以多栏（例：`至多 2 张奖励 + 恰好 1 张惩罚`）。
提交时引擎**逐栏**核对数量，并且每张牌都必须属于某一栏的 `cards`，否则整单拒绝（状态不变，可以重选）。

#### 2.4.3 槽位 `slots`（只有 demand）

| 字段 | 说明 |
|---|---|
| `index` | int ✅ **必须等于它在数组里的位置**（0,1,2…），否则载入报错 |
| `label` | 槽位提示文字 |
| `optional` | bool，默认 `true`；`false` = 必须放一张才能提交 |
| `acceptsKinds` | 接受的卡牌类型：`Item/Action/Combat/Equipment/Event/Character/Location/Effect` |
| `acceptsCardIds` | 只收这些卡牌 id（白名单） |

两者都不写 = 任意手牌。

> ⚠️ **强制槽（`optional:false`）只能收本模块的临时牌**：
> 把 `acceptsCardIds` 写成该模块的 `tempCards`，不要用宽泛的
> `acceptsKinds:["Action"]`。否则玩家可能放一张非临时行动牌，所有具名出口
> 都不成立（虽然有 fallback，但等于白放）。可选槽仍可收物品。

> ✅ **模块级临时牌已支持**（D1，`3f32e1f`）：`demand` 写 `tempCards` 就插这一批，
> **不写就没有任何临时牌**（全局 `ResponseActionCards` 池已删掉，不再有隐式兜底）。
> 没写的 `demand` 在 `载入并校验全部剧情` 里会报 Warning。

#### 2.4.4 时间消耗

**推荐写法：普通 buffer + `applyTime`（已实现）**

```json
"varsInt": { "timeCost": 0 },
"onResolve": [
  { "set": "module.timeCost", "value": 10 },
  { "set": "module.timeCost", "op": "add", "value": 20, "when": "slot0 == card_heavy_pick" },
  { "applyTime": "module.timeCost" }
]
```

| 规则 | 说明 |
|---|---|
| buffer | `module.*` / `story.*` 的 **int** 变量，必须在 `varsInt` 声明 |
| 中途计算 | 普通 `set` / `add`；`module.*` 进模块重建，适合本次回应的临时耗时 |
| `applyTime` | 唯一新增语法；一个 effect 数组最多一条；数组末尾读最终值、提交一次 |
| 入口模块例外 | 入口模块的 `onEnter` **不允许** `applyTime`（移动已在到达前扣过路上时间） |
| 按牌不同 | 用 `when`：`slot0 == card_heavy_pick` 等 |
| 按出口不同 | 写在 `onTake` |
| 显示 | 事件卡/出口按钮**不显示**耗时，只写日志 |

示例（按回应扣不同时间，基础 10 + 重工具 20）：

```json
"onResolve": [
  { "set": "module.timeCost", "value": 10 },
  { "set": "module.timeCost", "op": "add", "value": 20, "when": "slot0 == card_heavy_pick" },
  { "applyTime": "module.timeCost" }
]
```

**`timeCostMinutes` 已删除**：写旧字段 → 载入 Error。进入耗时改成 `onEnter` 里的 buffer + `applyTime`，不再有兼容写法。

### 2.5 effect（**唯一**能改状态的东西）

#### 字段

| 字段 | 说明 |
|---|---|
| `set` | string ✅ 目标：`story.xxx` / `module.xxx`（**已在 vars 里声明**）、`char.xxx`（见 §2.5.1）。未声明的 `story.*` / `module.*` 不会自动创建，载入 Error |
| `op` | 可选：`set`（默认）/ `add`。`add` 可用于 `char.*` 和 `varsInt` 里的 int buffer；字符串 / story/module 的字符串变量不能 `add` |
| `value` | 字面量：`true` / `false` / `12` / `"文本"`；`char.*` **只接受整数**（`"-15"` 可以，`"-1.5"` 不行） |
| `applyTime` | string：把哪个 `module.*` / `story.*` int buffer 的值应用为推进时间；一个数组最多一条 |
| `when` | 可选条件；不成立就跳过这一条 |

> ⚠️ `char.*` 的 `add`、`story/module` 的 int buffer `add`、`applyTime` 已接入；
> `timeCostMinutes` 已删除；新内容只写 buffer + `applyTime`。

#### 2.5.1 改角色数值（`char.*`）

`char.*` 写的是**玩家当前操控的角色**（`GameState.ControlledCharacter`），不是事件变量 ——
事件结束不会还原。只有这 5 个字段，写入自动夹到区间（超界静默夹取，不报错）：

| 字段 | 含义 | 区间 |
|---|---|---|
| `char.health` | 生命 | 0–100 |
| `char.satiety` | 饱食度 | 0–100 |
| `char.hydration` | 水分 | 0–100 |
| `char.bodyTemperature` | 体温（℃） | 0–40 |
| `char.spirit` | 精神 | 0–100 |

- `op` 省略 = `set`（覆盖）；`add` = 在原值上加减。不支持 `mul` / `clamp`。
- `value` 必须是整数（体温也是整数：`add -3` = 降 3 度，`-0.5` 载入报 Error）。
- 作用对象固定是玩家，不能写 `char:<id>.xxx` 指定别人。
- 条件里也能读（见 §2.6），例如 `char.bodyTemperature < 30`。
- 生命或体温归零 = 死亡；事件系统只负责写数值并发通知，不负责"死之后怎么办"。
- 本版**不支持** `char.coldResistance`，也不支持改 `world.*`（时刻 / 天气 / 室外温度）。

```json
"onResolve": [
  { "set": "char.satiety", "op": "add", "value": "-15" },
  { "set": "char.bodyTemperature", "op": "add", "value": "-3",
    "when": "g.region == \"Wilderness\"" }
]
```

#### 三个执行点（时间线）

```
EnterModule(id)      ← 寄存器按声明重建、清空 Placements / Picks
  ↓ onEnter          ← ① module.* 是【刚进来的这个模块】
玩家动作（拖牌 / 选牌 / 点继续）
  ↓ LockResponse     ← 本模块的玩家动作定死
  ↓ onResolve        ← ② module.* 仍是【本模块】
Advance
  ↓ CloseCurrentStep ← 先拄走 placements + 寄存器快照
  ↓ onTake           ← ③ module.* 是【刚离开的那个模块】
  ↓ EnterModule(next)
```

具体触发代码：

| 执行点 | 引擎位置 | 触发时机 |
|---|---|---|
| `onEnter` | `StoryEngine.Start` / `Advance` | 开链进入入口模块；每次推进到新模块后 |
| `onResolve` | `StoryEngine.Respond`（Node/Demand/Settlement 三个分支）/ `Settle` | `LockResponse` 成功后、`onTake` 之前 |
| `onTake` | `StoryEngine.Advance` | 已选定出口、`CloseCurrentStep` 之后、进下一个模块之前 |

⚠️ **结算模块没有出口时**：`Settle → onResolve → Advance → 无出口 ⇒ Resolved`，**不会跑 `onTake`**；也没有"链尾收尾 effect" —— 想在结束时给东西，就写进最后一个 settlement。

#### 执行规则

1. 同一数组**按顺序**执行，**后者覆盖前者** —— 这就是用"分档 key"当计数器的方式。
2. 类型由**目标变量**决定：int 表收 `true/false`（=1/0）与整数；str 表收原文。
3. 目标未声明 / 类型不匹配 ⇒ **载入阶段就报 Error，整份剧情丢弃**（不允许默默写不进去）。
4. `value` 只能是字面量，**不能写表达式**（`"module.a + 1"` 不成立）。`story.*` / `module.*` 要算术就多分几档、用顺序覆盖实现；
   **例外**：`char.*` 用 `op: "add"` 做增减。
5. 带 `when` 的 effect：条件不成立就跳过；条件写错 ⇒ 载入报 Error。

#### 写法示例

```json
"onEnter": [
  { "set": "module.sawBoar", "value": true }
],
"exits": [
  { "to": "NOD-next", "when": "slot0 == \"action_rest\"",
    "onTake": [ { "set": "story.hunted", "value": true } ] }
],
"onResolve": [
  { "when": "pickedCount == 0", "set": "story.mercy", "value": true },
  { "when": "module.hurt == true", "set": "module.outcome", "value": "bad" }
]
```

**用顺序覆盖当"分档计数器"**（不支持 `+1`，就多写几档）：

```json
"onResolve": [
  { "when": "module.light == true", "set": "story.carry", "value": 1 },
  { "when": "module.usedRope == true", "set": "story.carry", "value": 2 }
]
```

#### 现阶段限制（2026-10-25）

- 引擎**没有**自动把 `sysCard` / `slot{n}` / `pickedCount` 写成 module 寄存器；这些值现在**只能在条件里读**，不能当变量再被 effect 读。
- 没有 `onExit` / `onFinish`；链尾不兜底发奖。
- `canRewind` 字段已删除；旧 JSON 写了会被忽略。

### 2.6 条件表达式（`when`，effect 用的也是 `when`）

| 写法 | 含义 |
|---|---|
| `story.hunted == true`、`module.count >= 2` | 剧情级 / 本模块变量 |
| `slot0`、`slotCount` | 槽位里放的卡牌 id（空槽 = 空串）、槽位总数（只在 `demand` 有意义） |
| `pickedCount` | 本模块玩家选择数（demand = 放了几张 / settlement = 选了几张） |
| `g.region` / `g.terrain` / `g.hour` / `g.hand` | 世界快照；`"card_x" in g.hand` 表示"手上有这张牌" |
| `char.health` / `char.satiety` / `char.hydration` / `char.bodyTemperature` / `char.spirit` | 玩家当前状态，**整数**；例 `char.bodyTemperature < 30` |

★ `char.*` 读出来是整数（**向下取整**）：`char.x < N` 与真实值一致，`char.x <= N` 会宽一档
（34.9 也算 `<= 34`）。要表达"跌破"请用 `<`。

运算符：`== != < <= > >=`、`&& || !`、`+ - * / %`、`in` / `not in`、括号。
**禁止**赋值、方法调用、循环。写法错了 ⇒ 载入报 Error 整份丢弃；
引用了还没接入的 `g.xxx`（如 `g.injured`）或写错的 `char.xxx` ⇒ 载入报 **Warning**，该条件恒不成立。

### 2.7 自检（写完必跑）
`Snowrail → 载入并校验全部剧情`：**0 error 才算可用**。
Warning 也要看一眼（尤其是"引用了未接入的 g.xxx"和"所有出口都带条件、运行时可能没有可用出口"）。

---

## 三、测试方要遵守什么

1. `Snowrail → 重建卡牌索引`（改了卡牌后必须先跑，否则剧情里的卡 id 解析不到）。
2. `Snowrail → 载入并校验全部剧情`（0 error）。
3. 不开 Play 也能测流程：`Snowrail → 剧情自检`
   `开启第一份剧情` → `完成当前模块（空放）` → `推进到下一模块` → 到 `settlement` 点 `结算：每栏各领第一张` → `推进`。
4. 结算交互（内容与 UI 共用的约定）：**点牌 = 选中，再点 = 取消，只有底部「确认（n/m）」能提交**；
   `minPick: 0` 的栏可以点「不要，继续」直接过；提交后**不自动跳步**，由同一次确认推进。
5. 进 Play 走探险开链，确认牌桌能画出结算栏、奖励真的进手牌（手牌区能看到那张牌）。

---

## 四、我们动了 Core 的哪些代码（纪律三）

| 文件 | 改动 | 影响 |
|---|---|---|
| `Core/Interfaces/IGameSystems.cs` · `IEventSystem.StartChain` | `StartChain(CardData)` → `StartChain(string sourceNodeId, string storyId = null)` | 调用方（`ExplorationSystem`、`ExplorationDebugPanel`、调试菜单）已全部适配；**别人再调要传 storyId** |
| 同上 · `IEventSystem.OfferedRewards` | **删除**（奖励只来自 `settlement`，已无"三选一"通道） | 任何读它的代码都不再编译；改读 `IEventRegistry.GetView(id).Offers` |
| `Events/IEventRegistry.Publish` | `Publish(CardData)` → `Publish(string storyId, string sourceNodeId = null, float ttl = ...)` | 同上，已适配 |
| `Events/IEventRegistry.GetView` | 返回 `EventGraphView` → `StoryGraphView` | 牌桌三件套已迁完 |
| `Events/IEventRegistry.Settle` | **新增** | 结算的唯一提交入口 |
| `Events/EventStatus` | 删 `RewardsOffered`（编号 2 留空不复用） | 结算期间状态是 `Responding` |
| `Core/Interfaces/IGameSystems.cs` · `IEventSystem.RollEvent` | **新增**（2026-11-04）：唯一的随机摇取入口 | 任何系统想要"随机来一条事件"就调它，不要再自己挑剧情 |
| 同上 · `IEventSystem.GetEventPool` | **删除**（无人调用，且是"卡 = 事件"旧概念） | 要按条件取事件请用 `RollEvent` + 权重配置 |
| 同上 · `IEventSystem.RollTravelEvent` | 签名不变，实现改为 `RollEvent` 的**薄封装** | 只为兼容 `EventCardSlideInView`（沙盒 F9 演示）；不变相触发 |
| `Events/IEventRegistry.Publish` | `storyId` **不再接受空**：空则告警返回 `null` | 要随机用 `RollEvent`；要指定剧情就传 id |
| `Events/IEventRegistry.PreviewRoll` | **新增** | 只算不发，给调试/预览用

> 需要转告全组：**除了事件系统，没人再能用"卡片当事件"那套**（`EventEngine` / `EventRuntime` /
> `EventCatalog` / `EventGraphView` / `EventChainBoardView` 已删除）。

---

## 五、插入临时牌是怎么实现的

### 现象
玩家进入 `demand` 模块时，如果这个模块写了 `tempCards`，手牌区会多出这一批**临时行动牌**；
离开这个模块（或事件结束、被丢弃、焦点被让出）时统统收回，不留残余。

> ★ 唯一来源：**不写 `tempCards` 就不插任何临时牌**（全局 `ResponseActionCards` 池已删）。

### 实现（`EventSystem`）

只有一个“当前批次”标记 + 一个幂等方法：

```csharp
private string _temporarySetKey = "";   // 当前插的是哪一批（拼接后的 id 串；空串 = 没插）

private void SyncTemporaryActions()
{
    // 期望插的牌：只认当前模块自己的 tempCards（没有全局池）
    var demand = 焦点事件.Status == EventStatus.Responding
               ? 焦点事件.CurrentModule as ResponseDemand : null;

    string key = demand != null && demand.TempCards.Count > 0
               ? string.Join(",", demand.TempCards) : "";

    if (key == _temporarySetKey) return;   // 幂等：要插的还是同一批

    hand.RecycleTemporary();               // 换了模块 / 结束 / 让出焦点 —— 先收回
    _temporarySetKey = key;
    if (key.Length == 0) return;           // 这个模块没写 tempCards ⇒ 就是没有

    // 按 id 查图纸，找不到直接报错（不静默）
    var cards = demand.TempCards.Select(id => LookupCard(id)).Where(c => c != null).ToList();
    if (cards.Count > 0) hand.AddTemporary(cards);
}
```

调用点（**状态一变就调一次**，重复调用无副作用）：

| 位置 | 为什么 |
|---|---|
| `Activate`（`Focus` 抢到焦点后） | 焦点事件可能正好停在 `demand` |
| `Respond` 成功后 `Moved` | 可能推进到下一个 `demand` |
| `Settle` 成功后 `Moved` | 结算后可能接一个 `demand` |
| `Park`（让出焦点） | 焦点不再是它 ⇒ 收回 |
| `Resolve`（结算完） | 事件结束 ⇒ 收回 |
| `Abandon`（丢弃） | 事件不存在了 ⇒ 收回 |

### 为什么不散落着写
以前是 4 处 `RecycleTemporary()` + 1 个 `PrepareResponseActions()` 各写一遍，
新增一条结束路径就会漏收（玩家手牌里留下不该存在的临时牌）。
现在只有一个判据："**焦点事件是不是正停在 `demand` 且未结算**"，所有路径自动一致。

---

## 六、2026-11-04 追加：事件的出现权重（谁被摇出来）

### 改了什么
事件不再"在当前区域/地形里均匀抽一份"，而是按 **四维权重** 抽：

```
权重 w = 基础概率 d × 区域 a × 时段 b × 天气 c
```

`a/b/c` 查表，没写的取值用该维默认值（默认 1）；**写 0 = 这个格子绝不出现**（唯一的排除手段）。

### 内容怎么写

```json
"rollingWeight": {
  "base": 1,
  "regions":  { "*": 0, "Mine": 2, "Wilderness": 1.5 },
  "times":    { "Night": 2 },
  "weathers": { "Snowstorm": 2.5, "Clear": 0.6 }
}
```

| 键 | 含义 |
|---|---|
| `base` | 基础概率 d：普通 1、稀有 0.1、必出 5；**0 = 不参与随机摇取，只能被指定触发** |
| `regions` | 区域系数 a（键用 `RegionType` 名） |
| `times` | 时段系数 b，只有 `Day` / `Night`（06:00~18:00 = Day） |
| `weathers` | 天气系数 c（键用 `WeatherType` 名） |
| `"*"` | 该维的默认值 |

- 整段不写 = 全 1（所有剧情等概率）
- 枚举名解析**忽略大小写**，但拼错会报错
- 单值建议 0.1~5；> 10 会告警（相乘会放大）

### 硬规则（校验器会拦）

- **`entryModuleId` 必须是 `node` 模块**：事件列表拿入口模块出示的牌当封面，入口是 demand/settlement 时封面为空
- 写了旧的 `allowedRegions` / `allowedTerrains` → **报 Error**（字段已删除，用权重 0 表达排除）

### 测试怎么验

| 步骤 | 期望 |
|---|---|
| `Snowrail → 载入并校验全部剧情` | 0 error |
| `Snowrail → 事件 → 权重分布自检` | 7 个用例全过（占比误差 < 2%） |
| Play 里 `事件系统调试 → 打印摇取候选表` | 每份剧情一行，含权重与排除原因 |
| Play 里 `事件系统调试 → 发布 1 条随机事件` | 日志 `[Events] 摇取：<区域> / <时段> / <天气> → 候选 n/m，总权重 …，选中「…」（w=… = d×a×b×c）` |

> ⚠️ 当前 `World.CurrentRegion` 恒为 `Unassigned`、天气只能从调试面板手动切，
> 所以 `a`、`c` 两个维度在实机上暂时都是默认值 —— 这是 **Map / 天气系统没接线**，不是权重算错。

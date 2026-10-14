# 手牌系统实现说明

## 数据流

`HandCardSystem` 注册到 `Services.Hand` 后，只读写 `GameManager.State.Cards` 的五个分区。三类表现都从 `IHandCardSystem.Hand` 读取，因此切换场景不会丢牌，也不会产生第二份手牌。

本轮原型没有改动 Core 的全局状态或接口。卡牌效果、消耗和事件回应由后续系统提供；当前 `TryPlay` 只负责验证并横置牌，调用方可在自己的效果解析器中继续处理。

`CardData` 是放在 `Assets/Data/Cards/` 的 ScriptableObject 图纸，运行时不会修改。每次 `Add` 都创建一个 `CardInstance`，状态（分区、持有人、横置、叠加数量）只写在实例上。

## 操作语义

- `Add`：按目标 `CardZone` 创建一张实物牌；Event 牌不能进入手牌或临时行动区。
- `TryPlay`：把手牌实例设为 `IsTapped = true` 并留在手牌。这样 UI 能明确显示“已用”，而 `Discard` 负责单独进入弃牌堆。
- `Discard`：从手牌（也兼容临时区/抽牌堆）移动到 `DiscardPile`。
- `MoveToBackpack`：只接受 `Kind = Equipment`，从手牌移到公共背包，并把同一个实例引用加入角色 `Equipped` 作为标签条。容量按目标角色在公共背包中的牌数计算；`BackpackCapacity <= 0` 表示没有可用容量，装备失败时不会迁移牌或添加标签。
- `AddTemporary` / `RecycleTemporary`：事件系统插入 `Kind = Action` 的临时行动牌，链结束后批量移入弃牌堆。临时牌仍在 `CardZones.Temporary` 中保存，但事件进行时会和普通手牌显示在同一排，`FindInHand` 也会查到它们。

`IHandCardSystem.Hand` 是普通手牌和临时行动牌（`Temporary`）的合并只读视图，事件链中的临时牌会在 UI 中和手牌一起显示；底层仍保留在 `CardZones.Temporary`，便于链结束时批量回收。每次分区变化都会触发 `GameEvents.CardsChanged(zone)`，并触发 `OnHandChanged` 供 UI 重画。

临时区只接受 `CardKind.Action`。`TryPlay` 会按普通手牌后临时牌的顺序查找给定 id，并跳过已横置、反扣或堆叠数为 0 的实例，找到第一张可用牌后才横置。转场期间所有牌操作均被拒绝；失败原因可从 `HandCardSystem.LastFailure` 读取。

## 表现与拖拽

> ★ 2026-09-29 改造：`HandCardHud` 从「自动创建持久 Canvas + 按名字复用场景面板」改成**场景实例 + 显式引用**。

`HandCardHud` 挂在**场景节点**上。面板、卡牌容器、投放区、拖拽层全部在 Editor 里摆好，由它用显式引用使用：
`_panel`（面板 = 自身）/ `_cardRoot`（卡牌容器）/ `_dropZones`（3 个投放区）/ `_dragLayer`（拖拽层）；
运行时它**只生成卡牌视图**（数量随数据变），不再 `CreateRect` / `CreateDropZone` 造 UI。

```
Canvas
├─ HandCardHud      ← 本脚本；面板本体（自身不挂布局组）
│  ├─ Cards         ← 卡牌视图的父节点，HorizontalLayoutGroup 挂它（_cardRoot）
│  └─ DropZones     ← PLAY CARD / DISCARD / EQUIP（各自 HandCardDropZone，_dropZones）
└─ DragLayer        ← 拖拽层：Canvas 下、铺满全屏、保持 Canvas 最后一个 sibling（_dragLayer）
```

- **哪个场景想要手牌 UI，就在那个场景的 Canvas 下放一份这个节点**（首期只有剖面 `Interior.unity`）；
  不再全局自动创建，也不再有“按名字搜索 `HandPanel`”这种隐式约定 —— 名字改错会静默失效。
- `HandCardHud` **不能 DontDestroyOnLoad**（它是表现层）；数据层 `HandCardSystem` 依旧持久，
  所以切场景不丢牌，换场景只是换一个“画笔”。
- 拖拽层必须在**面板之外**（全屏），否则拖动中的牌会被布局组拉回去。
- 剖面场景里手牌面板由 `Btn_HandToggle` 推入/推出屏幕（`HandPanelToggleView`），**开局收起**；
  投放区在面板矩形内，所以会跟着一起滑出屏幕。

卡牌支持点击打出、悬停放大和拖拽到 `PLAY CARD`、`DISCARD`、`EQUIP` 三个区域。

交互采用 Cards 模块内的实例级事件：`HandCardView` 发布悬停、点击和拖拽事件，`HandCardHud` 在创建视图后订阅并在销毁前退订；`HandCardDropZone` 同样发布投放事件。指针事件不进入 Core 全局事件总线，因此其它表现组件可以独立订阅，而卡牌视图不需要持有 HUD 引用。

当前 Core 接口用 `string cardId`，而 `CardInstance.Id` 直接映射图纸 Id，所以同一图纸的多张牌并没有独立实例 id。逻辑接口按普通手牌再临时牌的顺序寻找第一张可用实例；拖拽表现通过实例重载避免把正在拖动的重复牌操作错。

> ★ 2026-10-11（T10）：实例重载已经**补进 Core 接口**，跨系统调用方不用再抓 `HandCardSystem` 具体类：
> `IHandCardSystem` 新增 `bool TryPlayInstance(CardInstance)` / `bool DiscardInstance(CardInstance)` / `bool IsInHand(CardInstance)`
> （前两条实现早就在 `HandCardSystem` 里，属纯暴露；`IsInHand` 是新写的一行）。
> 同时 `IEventSystem.Respond` 的参数从 `IReadOnlyList<string>` 改成 `IReadOnlyList<CardInstance>` ——
> 事件回应走的就是这条"拖哪张打哪张"的路。带 `string` 的旧重载原样保留，它们仍然是**按图纸 id** 找第一张可用的，
> 跨系统新代码请一律用实例重载。接口表已同步到 `Assets/Docs/Architecture.md` 第 6 节。

`ICardPlayResolver` 是 Cards 目录内的可替换模拟接口。原型阶段保持 `HandCardSystem.PlayResolver = null` 即可；以后事件、战斗或资源系统可实现它来校验消耗并应用牌效，返回失败时牌不会被横置。

## 接入步骤

1. 在 Project 面板中用 `Create > Snowrail > 卡牌 图纸` 创建资源，保存到 `Assets/Data/Cards/`，填写唯一 `Id`、名称、类型和描述。
2. 任意系统通过 `Services.Hand.Add(cardData)` 发牌；不需要在每个场景重复创建手牌系统。纯原型验证也可以把 `HandCardDemoSeeder` 挂到空物体，把示例图纸拖进 `Starting Cards`。
3. 想让某个场景显示手牌：在那个场景的 Canvas 下放一份 `HandCardHud` 节点（结构见上），
   面板里装 `Cards` + `DropZones`，`DragLayer` 放在 Canvas 下；四个引用拖好即可。
   剖面场景那份可以直接跑 `Tools/Snowrail → 构建 / 补齐剖面 HUD（Interior）` 自动生成并连线。
4. 若装备牌需要显示标签，先往 `GameState.Characters` 里加角色（`Characters.Add(...)`）并设置 `GameState.ControlledCharacterId`，再拖到 `EQUIP` 或调用 `MoveToBackpack`。

本实现没有改动 `Assets/Scripts/Core/` 的全局变量、接口或事件定义。

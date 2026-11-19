# 外出探险 P0 纯走格原型

打开 `Assets/Scenes/ExplorationP0.unity` 后点击 Play。场景会生成一个简易 3D 沙盘、7 个节点、曲线路线和一张人物卡牌棋子。节点和棋子默认使用 `Assets/Prefabs/Exploration/` 下的两个 P0 Prefab；移除引用时会自动回退到 Unity Primitive。

节点布局为竖版卷轴式（仿《杀戮尖塔》地图页：起点在底部，终点登顶在顶部），与 Blender 美术地图 `Art/ExpeditionMap.blend` 同坐标：Blender (x, y) 对应 Unity (x, 0, y)。路线为二次贝塞尔弧线分段拼接，弯曲方向与美术地图一致。节点视觉为发光圆盘 + 白色描边光环，棋子为立式卡牌。美术版完整场景见 `Assets/Scenes/ExpeditionMap3D.unity`（使用 `Assets/Models/ExpeditionMap/ExpeditionMap.fbx`，由 `Snowrail/Build Expedition Map 3D` 菜单或 batchmode 重建）；美术版路径为扁平墨迹虚线网格（`BP_PathInk`），不做立体管道。

点击节点只能移动到当前节点的相邻节点。每次成功移动记录一次固定时间成本，默认是 10 游戏分钟，可在场景根节点的 `ExplorationSystem` Inspector 中修改 `_moveTimeCostMinutes`。当前成本只记录并打印日志，不直接修改 Core 的世界时钟或资源。

系统将访问过的节点写入 `GameState.Progress.VisitedNodes`。**棋子补间到达节点后**（`ExplorationPawnView` 调 `ExplorationSystem.NotifyPawnArrived`）才调用 `StartChain(nodeId)`；移动过程中不会发布事件。没有棋子回调时 1s 兜底发布；没有事件系统时只打印占位日志。事件链进行中会屏蔽移动 —— 测试时用下面「探险调试面板」的出口解链。

本原型没有修改 `Assets/Scripts/Core/`，也不依赖手牌 HUD 或具体手牌实现。

## ExpeditionMap3D：可直接游玩的美术场景（P1）

`Assets/Scenes/ExpeditionMap3D.unity` 现在可以直接 Play：打开场景点 Play 后，`ExpeditionMapPlayableInstaller`（挂在场景根 `ExpeditionMap3D` 上，随 `Snowrail/Build Expedition Map 3D` 重建时自动注入）会在运行时完成安装——

- **节点坐标以美术模型为唯一数据源**：按名字找到 7 个地标锚点（`BP_N_<id>_Top`），用锚点世界坐标覆盖图节点位置（`ExplorationGraph.TrySetNodePosition`），C# 只保留拓扑（id、名称、邻接）。美术挪地标即挪节点，无需改代码。
- **点击交互**：给锚点添加球形碰撞体（世界半径 `_clickRadius`，默认 1.3）与 `ExplorationNodeView`，并关闭染色（`SetTintEnabled(false)`）以保留美术材质本色；当前节点由棋子位置表达。
- **棋子为 3D 人物卡牌**：`Assets/Models/ExplorerCard/ExplorerCard.fbx`（Blender 建模的立式探险者卡牌：木底座 + 墨框羊皮纸卡面 + 兜帽探险者浮雕 + 法杖 + 铭牌），构建时预放在起点；缺失时回退 Primitive 卡片。棋子落点为节点前缘（`_pawnGroundOffset` 默认 (0, 0.28, -1.0)），避开地标几何。
- **相机**：构建时标记为 `MainCamera`（OnMouse 点击事件只对该相机生效）。

卡牌在 Blender 工程 `Art/ExpeditionMap.blend` 的 `ExplorerCard` 集合中维护，存放于 (20, 20) 地图外区域；修改后挪回原点再按选中对象导出 FBX。移动判定、时间成本、事件链触发与 P0 完全一致（同一 `ExplorationSystem`）。

### 已修的坑：点节点完全没反应（2026-10-16）

**症状**：进 `ExpeditionMap3D` 后点任何节点都没有反应，Console 干干净净 —— 没有报错、没有警告、连一条 `[Exploration]` 日志都没有。

**原因**：`SphereCollider.radius` 是**局部**单位，会被 transform 的缩放再乘一遍。这个 FBX 的地标锚点 `lossyScale = 100`（Blender → FBX 的单位换算），所以 `radius = 1.3` 实际造出的是**世界半径 130** 的巨球。相机在 (0, 17, -11.9)，到各节点的距离只有 17~23 —— **整个相机被吞在球内部**；而 PhysX 的射线**从碰撞体内部出发时不报告命中**，于是 7 个节点的 `OnMouseDown` 全部静默失效。

**修法**：`ExpeditionMapPlayableInstaller` 里把"想要的世界半径"折算回局部单位再写：`sphere.radius = _clickRadius / max(abs(lossyScale))`。实测 7 个节点的世界半径都精确回到 1.30，相机距离 17.45~23.13（全在球外）。

**顺带**：这次同时把点击链上的 3 个静默失败点改成会说话 —— `ExplorationNodeView.OnMouseDown` 在 `Services.Exploration` 为空时打警告；`ExplorationSystem.MoveToNode` 的"节点 id 为空/不在图里"和"点的是当前节点"两个静默 `return` 现在都会打日志。以后再出"点了没反应"，Console 会直接指出断在哪一环。

> 排查方法备忘：`SphereCollider`/`BoxCollider` 这类尺寸是局部单位，作用在带非 1 缩放（尤其是 FBX 导入的 100 倍）的物体上时一定要折算。判断"射线是不是从碰撞体内部出发"也很关键 —— 那种情况 PhysX 会静默不命中。

## 探险调试面板（事件链「出口」+ 探险入口）

`ExplorationDebugPanel`（`Assets/Scripts/Exploration/ExplorationDebugPanel.cs`）是**临时调试工具**，通过 `RuntimeInitializeOnLoadMethod` 自动建一个跨场景单例，**任意场景点 Play 都能用，不需要往场景里拖组件**。

⚠️ **调试条默认是收起的**：因为它全局自举、会出现在**每一个场景**（包括开场 `intro-cabin`），常显会污染开场镜头。需要时按 **`F1`** 展开/收起；进 Play 时 Console 也会打一条提示。只有一种情况会**自动强制浮出**——事件链正在进行（这是防死锁的出口，不能被藏掉）。点击探针也只在调试条可见时才跑，免得每个场景每次左键都刷日志。

它解决两件测试期的事：

- **事件链出口（防死锁）**：事件链一开（`InChain = true`）移动就被 `ExplorationSystem` 屏蔽，而按设计关链只能由 UI 调 `FinishChain()` —— `UIManager.ShowEventCard` / `ShowSettlement` 落地之前，开链就等于走不动。所以**链进行中调试条会强制浮出**，点「★ 结束事件链」或按 `Esc` 即可解链、恢复移动。链里还会显示当前事件牌与待选奖励数，并提供「回应并推进（空牌组）」「领取第一张奖励」两个手动入口，让「事件 → 回应 → 奖励 → 结算」整条链在没有 UI 时也能走完。
- **探险调试入口**：`EnterExpedition` 目前只有探险场景自己的 Bootstrap 在调，列车/剖面还没有「下车」按钮。调试条的「进入外出探险」按钮走 `Services.Director.RequestSwitch(GameSceneId.Exploration, …)` —— 和将来正式下车流程**同一条路**，顺带验证 `GameSceneCatalog` 与 Build Settings 是否配对。

按键：`F1` 收起 / 展开调试条（链进行中不受此开关影响，仍会强制显示）；`Esc` 结束当前事件链。两个键都可以在 Inspector 里改（`_toggleKey` / `_finishChainKey`）。

> ⚠️ 注意一个隐蔽陷阱：`EventSystem` 是 `DontDestroyOnLoad` 的。**先经过配了事件牌的 `SampleScene`、再切进探险场景**时，那个带配置的实例会活过来，走到节点就会真的开链（直接打开探险场景则不会，因为自举出的是空壳、`_eventCards` 为空）。两种情况都建议用上面这个出口。

UI 同学把 `ShowEventCard` / `ShowSettlement` 实现之后，本面板的「出口」部分就不再是必需品，届时可以只保留探险入口，或整个删掉。

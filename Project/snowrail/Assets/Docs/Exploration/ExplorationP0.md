# 外出探险 P0 纯走格原型

打开 `Assets/Scenes/ExplorationP0.unity` 后点击 Play。场景会生成一个简易 3D 沙盘、7 个节点、曲线路线和一张人物卡牌棋子。节点和棋子默认使用 `Assets/Prefabs/Exploration/` 下的两个 P0 Prefab；移除引用时会自动回退到 Unity Primitive。

节点布局为竖版卷轴式（仿《杀戮尖塔》地图页：起点在底部，终点登顶在顶部），与 Blender 美术地图 `Art/ExpeditionMap.blend` 同坐标：Blender (x, y) 对应 Unity (x, 0, y)。路线为二次贝塞尔弧线分段拼接，弯曲方向与美术地图一致。节点视觉为发光圆盘 + 白色描边光环，棋子为立式卡牌。美术版完整场景见 `Assets/Scenes/ExpeditionMap3D.unity`（使用 `Assets/Models/ExpeditionMap/ExpeditionMap.fbx`，由 `Snowrail/Build Expedition Map 3D` 菜单或 batchmode 重建）；美术版路径为扁平墨迹虚线网格（`BP_PathInk`），不做立体管道。

点击节点只能移动到当前节点的相邻节点。每次成功移动记录一次固定时间成本，默认是 10 游戏分钟，可在场景根节点的 `ExplorationSystem` Inspector 中修改 `_moveTimeCostMinutes`。当前成本只记录并打印日志，不直接修改 Core 的世界时钟或资源。

系统将访问过的节点写入 `GameState.Progress.VisitedNodes`。到达节点后如果 `Services.Events` 已注册则调用 `StartChain(nodeId)`；没有事件系统时只打印占位日志。事件链进行中会屏蔽移动。

本原型没有修改 `Assets/Scripts/Core/`，也不依赖手牌 HUD 或具体手牌实现。

## ExpeditionMap3D：可直接游玩的美术场景（P1）

`Assets/Scenes/ExpeditionMap3D.unity` 现在可以直接 Play：打开场景点 Play 后，`ExpeditionMapPlayableInstaller`（挂在场景根 `ExpeditionMap3D` 上，随 `Snowrail/Build Expedition Map 3D` 重建时自动注入）会在运行时完成安装——

- **节点坐标以美术模型为唯一数据源**：按名字找到 7 个地标锚点（`BP_N_<id>_Top`），用锚点世界坐标覆盖图节点位置（`ExplorationGraph.TrySetNodePosition`），C# 只保留拓扑（id、名称、邻接）。美术挪地标即挪节点，无需改代码。
- **点击交互**：给锚点添加球形碰撞体（半径 `_clickRadius`，默认 1.3）与 `ExplorationNodeView`，并关闭染色（`SetTintEnabled(false)`）以保留美术材质本色；当前节点由棋子位置表达。
- **棋子为 3D 人物卡牌**：`Assets/Models/ExplorerCard/ExplorerCard.fbx`（Blender 建模的立式探险者卡牌：木底座 + 墨框羊皮纸卡面 + 兜帽探险者浮雕 + 法杖 + 铭牌），构建时预放在起点；缺失时回退 Primitive 卡片。棋子落点为节点前缘（`_pawnGroundOffset` 默认 (0, 0.28, -1.0)），避开地标几何。
- **相机**：构建时标记为 `MainCamera`（OnMouse 点击事件只对该相机生效）。

卡牌在 Blender 工程 `Art/ExpeditionMap.blend` 的 `ExplorerCard` 集合中维护，存放于 (20, 20) 地图外区域；修改后挪回原点再按选中对象导出 FBX。移动判定、时间成本、事件链触发与 P0 完全一致（同一 `ExplorationSystem`）。

# 外出探险 P0 纯走格原型

打开 `Assets/Scenes/ExplorationP0.unity` 后点击 Play。场景会生成一个简易 3D 沙盘、7 个节点、曲线路线和一张人物卡牌棋子。节点和棋子默认使用 `Assets/Prefabs/Exploration/` 下的两个 P0 Prefab；移除引用时会自动回退到 Unity Primitive。

节点布局为竖版卷轴式（仿《杀戮尖塔》地图页：起点在底部，终点登顶在顶部），与 Blender 美术地图 `Art/ExpeditionMap.blend` 同坐标：Blender (x, y) 对应 Unity (x, 0, y)。路线为二次贝塞尔弧线分段拼接，弯曲方向与美术地图一致。节点视觉为发光圆盘 + 白色描边光环，棋子为立式卡牌。美术版完整场景见 `Assets/Scenes/ExpeditionMap3D.unity`（使用 `Assets/Models/ExpeditionMap/ExpeditionMap.fbx`，由 `Snowrail/Build Expedition Map 3D` 菜单或 batchmode 重建）；美术版路径为扁平墨迹虚线网格（`BP_PathInk`），不做立体管道。

点击节点只能移动到当前节点的相邻节点。每次成功移动记录一次固定时间成本，默认是 10 游戏分钟，可在场景根节点的 `ExplorationSystem` Inspector 中修改 `_moveTimeCostMinutes`。当前成本只记录并打印日志，不直接修改 Core 的世界时钟或资源。

系统将访问过的节点写入 `GameState.Progress.VisitedNodes`。到达节点后如果 `Services.Events` 已注册则调用 `StartChain(nodeId)`；没有事件系统时只打印占位日志。事件链进行中会屏蔽移动。

本原型没有修改 `Assets/Scripts/Core/`，也不依赖手牌 HUD 或具体手牌实现。

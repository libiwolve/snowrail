# PathPointManager · 路径点管理器

> 位置：`Assets/Scripts/Train/PathPointManager.cs`
> 作用：把「事先设定好的一串路径节点」交给列车，让列车**自动逐点行驶**。

## 1 它做什么 / 不做什么

| 做 | 不做 |
|---|---|
| 记住有序的路径节点清单（`waypoints`） | 不自己算移动、不碰 `transform.position` |
| 依次算出「当前位置 → 下一个节点」的六边形路径 | 不改寻路算法（复用 `MapUtils.FindPath`） |
| 侦测列车到达、触发事件、可选停留 | 不管惯性 / 破雾（由 `Train` 负责） |

每段路都走现有的 `Train.FollowPath(path)`，所以列车原来的手感、破雾、暂停按钮全部照旧生效。

## 2 场景里怎么用

1. 把 `PathPointManager` 挂到一个空物体上（`Train/` 管理脚本旁）。
2. **引用**：把场景里的 `Train` 拖进 `train` 字段；留空则运行时自动找。
3. **路径节点**：在 `waypoints` 列表里按顺序拖入 `HexTile`（数量不限）。
4. 勾 `autoStart` → `Start()` 时自动出发；否则代码里调 `StartRoute()`。

| 字段 | 说明 |
|---|---|
| `waypoints` | 有序路径节点。空元素会被跳过；节点必须在 `TileManager` 的网格里 |
| `autoStart` | 场景开始时自动出发 |
| `loop` | 走完最后一个节点后回到第一个，循环行驶 |
| `waitAtWaypoint` | 每到一个节点停留的秒数，`0` = 不停 |
| `drawGizmos` | Scene 视图里画出节点（青=待经过、黄=当前目标）与连线 |

## 3 代码接口

```csharp
manager.StartRoute();          // 从第一个节点出发（已在跑则重开）
manager.StopRoute();           // 停止自动行驶，列车停在原地
manager.PauseRoute();          // 暂停（列车原地停住，进度保留）
manager.ResumeRoute();         // 继续
manager.SetWaypoints(nodes);   // 整份替换节点清单
manager.AddWaypoint(tile);     // 追加一个节点
manager.ClearWaypoints();      // 清空并停止

manager.IsRunning;             // 是否正在自动行驶
manager.CurrentIndex;          // 当前目标下标；-1 = 未运行
manager.WaypointReached += (index, tile) => { };   // 到达某节点
manager.RouteFinished += () => { };                // 整条路线走完
```

## 4 到达判定是怎么做的

`Train` 新增了只读属性 `IsMoving`：
- `FollowPath` 调用的那一刻置 `true`；
- 走完最后一个格子置 `false`（被 `StopTrain` 暂停时仍为 `true`，所以管理器会一直等，恢复后自然继续）。

管理器因此不需要轮询 `currentTile`，也不会和「暂停」打架。

## 5 注意 / 后续

- 与地图点击 `HexTile.OnSelectTile` 共用同一台列车：玩家中途点击会打断自动路线。需要时用 `IsRunning` 判定后屏蔽点击。
- `MapUtils.FindPath` 在**完全不相连**的两格之间会死循环（既有问题，非本组件引入）。`IsUsable` 只挡住了「空节点 / 不在网格里的节点」，**网格本身被切成两半**的配置仍要小心。
- 若以后要在节点上挂事件（停车动作牌、事件链），订阅 `WaypointReached`，不要写进本组件。

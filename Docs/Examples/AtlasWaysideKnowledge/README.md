# 同一断桥：现场事实与玩家路况

这些文件来自当前日常世界 `atlas-v6-7E40A9F17DCE`。用途是给列车/探险消费方展示现有入口怎样配合；没有新增运行协议或改变 v5 组合包。`knowledge-*.json` 是调用现有知识接口所得的示例输出，其中英文状态仅为样例标签，不是新增 C# 枚举。

| 读取位置/状态 | 地理现场 | 玩家看到的路况 |
| --- | --- | --- |
| 未查阅，在断桥位置读取 | `bridge-before-reading.json` 已包含真实断桥 | `knowledge-before.json` 两个出口均为 Unverified，笔记为空 |
| 未查阅，在记录亭附近读取 | `record-before-reading.json` 没有远处断桥 | 仍未知；接近或查询不会自动阅读记录 |
| 停车主动查阅后 | 两处 `*-after-reading.json` 分别与查阅前逐字节相同 | `knowledge-after.json`：edge-2 为 ConfirmedObstruction，edge-3 仍 Unverified，笔记新增一份来源 |

样例的真实入线是 `edge-4`，岔口 `225167,10138,269500`，向东出口 `edge-2`，实际断桥在后方的 `edge-9`。中间没有新的选择，因此已读记录对这个出口有效。不要拿 `knownNetworkEdges.Contains(outgoingEdgeId)` 代替现有查询：它会漏掉这类跨无抉择段的对应。知识查询也不会越过下一个选择点预告所有后续危险。

## 消费现有入口

```csharp
using Snowrail.Map.Regions;

// 环境/探险生成器：读取现场真相。不会改变玩家发现状态。
var bundle = AtlasExplorationBundle.FromJson(savedBundleJson);
var damageAtSite = bundle.networkDamage.damage;
// 完整记录用于生成现场，不把这些真相直接变成玩家路线提示。

// 自定义玩家提示：world 是同一已加载世界，nodeId/outgoingEdgeId
// 来自当前真实决策，不是随意拼接的线路编号。
world.Initialize();
bool blocked = AtlasNetworkReports.KnownObstruction(world, nodeId, outgoingEdgeId);
string playerText = blocked ? "已知前方阻断" : "通行未核实";
var notebook = AtlasNetworkNotes.Read(world.Plan, world.Memory);
```

原沙盘界面直接沿用 `journey.ChoiceStatus(decisionIndex, choiceIndex)`。玩家明确点击查阅时调用 `journey.ReadLocalReport()`；成功后显示 `journey.LastRouteRecord`。不要在 `VisibleRouteRecord` 或 `AtlasRouteIntel.InReach` 返回一个地点后，立即把原始 `AtlasRouteIntel.Text` 当成已读正文显示。不要直接改 Memory 来模拟消费方读过消息。

列车沿途与停车读取的连接仍是：

```csharp
if (journey.TryReadWayside(3, out var along, out var reason)) {
    // along.area / inhabitedHouseholds / humanTraces / railDamage 是附近事实。
}
// stopBundle 是同一世界、准确停车位置与相同格半径下取得的组合包。
var atStop = AtlasWaysideReading.FromArea(world, stopBundle.context.Area);
```

查询成功不表示允许下车；另查 `context.MapEntrySuitable` 和 `context.Area.Rejection`。`Unverified` 不等于通行、无危险或可以抵达终点。查询半径内无损坏也不能证明远方道路畅通。此样例核对的是相同准确位置；跨格监听器停在同一格不会重采样，需要新读数时直接查询或 Reset。

## 实际来源和边界

记录亭轨旁坐标 `(237.57860,8.15820,248.50190)`，断桥坐标 `(314.23290,9.03760,377.72020)`；半径均为3格。导出工具在隔离编辑器会话中设置 `persist=false`，没有读取或保存用户进度。

![本次导出的记录亭实景](记录亭实景.png)

图片为当前保存场景的静态全知制作视角，不是查阅界面截图。本批未实跑列车或测试鼠标点击；此前实际界面见[岔口查阅实跑](../../地区远征-岔口查阅实跑.md)。

`WaysideKnowledgeExamples.Export` 已在 Unity 执行：物理查询前后完整 Memory 不变；移动状态查阅拒绝；停车主动查阅仅确认一个损坏边与一份来源；列车位置适配器与停车包转出的附近读数一致；导出的四个 v5 组合包均经现有反序列化验证。日志 `wayside-knowledge-examples.log` 标记 `WAYSIDE_KNOWLEDGE_EXAMPLES_PASS` 并正常退出0。[原始结果](result.txt)与[保留文件哈希](retained-hashes.json)随样例保存。当前场景、Atlas、四区事实和入口七项哈希保持。

这些样例不代表探险消费方已经接线，也没有实现事件、奖励、NPC 或探险内部。

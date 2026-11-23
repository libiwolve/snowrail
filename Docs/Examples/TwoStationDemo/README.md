# 两站地图同源数据

2026-11-22 更新固定工业探险范围；沙盘世界与路线身份保持：`atlas-v6-7E40A9F17DCE-demo-A12E1725-journey-7C198A05`。
工业区 `site-n2019` → 湖畔居住区 `site-n6800`，两处都在世界左下开局区域。起步31.92467，默认终停434.7619，外侧短线终停436.2613。保留一次汇合选择；默认行程约403地图单位，巡航5单位/秒，另有起停时间。

## 原协议七份样例

bundle v5 / context v1 / area v2，每份8圈217格、缺格0；本次全部入口判定为None。旧工业区的GroundDiscontinuity结论不再适用于新起点。Unity现行解析器导出/回读与往返通过，查询不改变地图记忆。

| 文件 | 用途 |
| --- | --- |
| departure-rail.json | 新工业区实际车头起步点 |
| departure-candidate.json | 工业区附近适宜陆地参考点，距车头约0.97单位 |
| arrival-rail.json | 湖畔实际终停点 |
| arrival-candidate.json | 湖畔聚落内适宜陆地参考点，距终停约2.69单位 |
| lake-rail.json | arrival-rail兼容别名 |
| lake-bank.json | B5干岸的独立查询，站口8圈样例不覆盖此处 |
| nuclear-rail.json | 本路线距既有核坑最近的轨道采样，仅为历史接口文件名；不是辐射事件，也不保证能看见核坑 |

采用 `AtlasExplorationBundle.FromJson(json)` 读取。原点0、朝向(0,1)、比例1和visitSeed1120是这些接口样例的参数，不是固定探险小图的摆放参数。当前核坑最近轨点也为 OutsideLocalZone，不新增扣血或强行盖格红灯。候选点适宜性不是步行导航或自动传送授权。

## 两站固定探险

`Stations/industrial-context.json`、`Stations/lakeside-context.json` 是真实固定图使用的context v1，范围和统一比例按各自建筑/节点覆盖需要计算。湖畔包含B5；不要把七份8圈包的217格假定套在固定站点上。

工业示例已更新为扩图后原 Unity 的实际捕获：32圈、2608个有效源格、561个查询格在世界外被省略；这是查询圆盘的边界，不是当前工业棋盘缺561格。19×17地形的323个格中心与规划采样已实际验证均有来源。旧17圈样例的913个有效格全部包含且字段一致，世界身份、centerCell28239、投影原点/朝向/比例保持。源查询缺格不能当作雪地填补，也不能据此直接允许玩家行走。

固定探险的建筑展开坐标和路格由 `Project/snowrail/Assets/Resources/Expedition/Stations/Industrial.asset` 提供，地形尺寸来自同目录 `IndustrialWorld.asset`；context仅提供原世界事实与投影，不包含故事节点的新摆放位置。工业区入口格为A1(-4,-3)、A2(4,-1)、A3(-1,4)，出生A1。11/23新增纯交通节点 A-boarding(-3,2)，A3旁四格铺装路连接站台，登车位置已迁至 A-boarding；旧版本167格不作为最新格数。湖畔配置和示例保持原样。不要把展开坐标反写为沙盘地标坐标，也不要只更新JSON而漏掉配套Unity配置。

这些是固定开局展开，不是随机探险的新协议。`contentRevision=opening-stations-v1`仍描述既有上下文投影；数据范围通过areaId/radiusCells表达，当前布局以站点配置为准。完整空间与验证边界见[工业起点空间展开](../../工业起点空间展开-2026-11-22.md)。

`Opening/layout.json` 更新到同一worldId，layout revision2，包含建筑、围栏、道路与湖岸木阶锚点。伴随文件不改变v5协议。探险已消费这些锚点作为固定节点和同源外观；旧通用建筑footprint仍不是房间或物品牌库存。

旧接法见 [两站探险交接](../../Harry探险接手核对-2026-11-21.md)，最新正式入口与验证以[新版 UI 与两站剧情接入](../../新版UI与两站剧情接入-2026-11-22.md)为准：八条Tutorial与卡面已本地接入，实际ID为 `NOD-a1-dutyroom` 等，不带旧`tut-`前缀。A1巧克力奖励与两站离开分支往返已实测；完整分支、所有声音、室内细交互与最终UI验收尚未完成。

11/23兼容补验：原Unity新站台版捕获的工业区context与本目录industrial-context.json解析后逐字段完全相等（含area、投影、比例、版本与visitSeed），因此不重写相同样例。新增站台由Unity站点配置表达，沿用原铁路来源身份。证据tmp/context-cards-20261123/context-compatibility.json。

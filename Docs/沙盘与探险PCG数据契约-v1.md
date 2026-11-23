# 沙盘 → 探险PCG数据契约 v1

11月20日两站演示实际样例：[首站/湖岸/下一站停车与下车候选](Examples/TwoStationDemo/README.md)。沿用组合包v5/context v1/area v2；首末站车头格并非自动关联聚落，交接明确区分轨线位置、站口候选与当前目标，查询不移动玩家或列车。

当前日常版本接入样例：[附近事实与玩家路况分开读取](Examples/AtlasWaysideKnowledge/README.md)。探险/事件生成器可读真实断桥，玩家提示仍只读已获知识；不把未知当成畅通。

2026-11-16 地区远征补充：[列车沿途与探险现场](地区远征-列车沿途与探险现场.md)。地区世界使用 `RegionAtlasExploration` / `AtlasExplorationBundle`，车头按需查询使用 `RegionAtlasJourney.TryReadWayside`。下文 bootstrap 入口用于原大沙盘，不应拿它初始化地区候选。

最新组合包为 **v5**：[网络断路交接](地区远征-网络断路交接.md)新增 `networkDamage`，包含局部断口对应的真实线路、损坏前轨心、两端外向和来源。下文 v1–v3 段落保留为演进记录，不能当作当前组合包版本。共享 Core 的探索上下文仍为 v1。

2026-11-14，按用户要求确立地图侧交接格式。**地图侧已实现并验证；探险生成器尚未消费此接口，未声称组员已经确认或完成接线。**不用再造第二张世界底图，也不要求把沙盘里的每棵树、每栋楼复制进探险图。

## 1. 一张地图，两层内容

沙盘决定“这是哪里、周围有什么、大致怎样相连”；探险PCG决定“玩家进去以后具体怎样探索”。城市、村庄、散居、荒野共用一个结构。

| 必须保留的地图基础 | 探险PCG可以补充 |
| --- | --- |
| 地点身份、地形版本、地表高低关系、水陆分布、河湖方位、聚落所在侧及占地/关联范围 | 节点图、曲折小路、街区内巷道、房间、院落与微地形 |
| 已有聚落的规模与生计提案；已登记矿洞等地点的身份和位置 | 同一地点内部的废屋、仓储、探索点、可搜刮区域；不直接赋予不存在的生产能力 |
| 冻土/林区等生态基础；已明确的局部危险标记 | 单棵树、石头、雪堆、脚印、破损物件及小型临时营地 |
| 原始资源类型与初始丰度的含义；未知能力标记 | 遭遇、敌人、拾取物、任务与访问状态，但由各自系统控制收益和消耗 |

禁止用“必须有湖、森林至少30%、起终点固定雪原”等旧随机规则改写现实大地貌。探险节点/连线可以抽象，但连线跨湖不能自动声称实际可走，需消费方提供桥、绕行、冰面可达性等玩法依据。节点安全清场只挪细节，不把湖填掉。

## 2. 已实现的数据类型与入口

- 类型：`Snowrail.Map.PCG.PcgExplorationContext`，位于`Assets/Scripts/Map/PCG/Core/PcgExplorationContext.cs`。
- 外层标识：`format="snowrail.exploration-context"`，`schemaVersion=1`。
- `area`复用`PcgLocalAreaSnapshot` v2，没有再建立第二套地理权威源。
- 生产入口：`bootstrap.LocalArea.CaptureExploration(...)`，需`bootstrap.IsReady`。
- `ToJson(true)`导出；`PcgExplorationContext.FromJson(json)`还原并验证。直接对象传递和JSON语义一致，不包含GameObject、Transform或Unity实例ID。
- JSON结构规范：`Docs/探险上下文-v1.schema.json`。结构校验之外，C#边界检查还核对坐标、格子数量/身份、关联地点、单位朝向与拒绝原因。

```csharp
using Snowrail.Map.PCG;
using UnityEngine;

// radiusCells、scale、heading由探险侧的范围配置决定；下面数值仅为调用示例。
var context = bootstrap.LocalArea.CaptureExploration(
    chosenLandingWorld,       // 已选择的候选下车点，不能直接用车厢中心代替
    radiusCells: 8,
    paperOrigin: new Vector2(0, -1.6f),
    mapLocalForward: Vector2.up, // 纸面上方对应沙盘局部+Z；不是屏幕/列车当前朝向
    paperUnitsPerMapUnit: 1f, // 纸面单位/沙盘局部单位；不是现实叙事比例尺
    contentRevision: "expedition-v1",
    visitSeed: visitSeed);

if (!context.MapEntrySuitable) {
    // 向上层返回 context.Area.Rejection；不悄悄换地点或允许下车。
    return;
}
string json = context.ToJson(true);
var restored = PcgExplorationContext.FromJson(json);

// 探险画板x/z转换为接口Vector2(x,z)。false=该处无快照事实，不是雪原。
if (restored.TrySample(new Vector2(paperX, paperZ), out var cell)) {
    string terrain = cell.Terrain;
    bool water = cell.HasWater;
    string placeId = cell.PlaceId;
    // 将事实交给已有地形/节点规划步骤；不要在这里随机重掷水陆。
}
int persistentLayoutSeed = restored.DeriveContentSeed("micro-layout", false);
int encounterSeed = restored.DeriveContentSeed("encounters", true);
```

`MapEntrySuitable`仅表示地图查询没拒绝该位置；列车停稳、下车操作权限、玩家选择与探险成本由上层负责。水面/桥梁/建筑占地/陡坡等可被拒绝；被拒绝的点仍可读取快照供预览。周边候选使用既有`Locations.NearbyAvailable`，需调用方明确选择；查询不移动列车。

## 3. 字段与语义

| 数据 | 字段/读取项 | 消费约束 |
| --- | --- | --- |
| 身份与修订 | `areaId`, `terrainRevision`, `surfaceRevision`, `placeRevision`, `routeRevision`, `stopRevision` | 存档时带齐；源版本变化需要明确迁移/重建，不沿用旧节点位置 |
| 地理随机 | `geographySeed` | 稳定地理种子，不混日期/访问时刻/迷雾/相机。已有地形仍以cells为事实，不能只拿seed重掷一张世界 |
| 内容随机 | `contentRevision`, `visitSeed`, `DeriveContentSeed(channel,varyByVisit)` | 街区/房间用固定通道且false；遭遇/浮动装饰可true。不能用访问种子重排山湖和永久建筑 |
| 请求与适宜性 | `requestedWorld`, `groundWorld`, `rejection` | 保留原请求；`None`之外不代表允许下车；不是“这格没有可采资源” |
| 采样范围 | `centerCell`, `radiusCells`, `missingCellCount`, `cellWidth` | 0–32圈；完整数量`1+3r(r+1)`，最大3169格；边界缺格不补造 |
| 地形格 | `cellId,q,r,mapLocalCenter,surfaceKnown,terrain,baseTerrainCode` | Y为地图表现地表高度；surfaceKnown=false时高度不能当真；邻格中心可估计起伏但不是精确坡面/碰撞 |
| 生态、水陆 | `biomeName,baseForestWeight,hasWater,isLake,isRiver,climateIceClass` | biomeName当前是显示名，不是永不变化的枚举；baseForestWeight是基础倾向；climateIceClass不是最终可行走冰面 |
| 区域/地点 | `region,placeId`及`places[]` | 不只看单格Region来决定城市事件；必须同时检查地点关联和占地。事件路由由事件系统负责 |
| 地点信息 | `placeId,kind,scale,designStatus,proposedLivelihood,centerCell,mapLocalCenter` | ID尾数不等于中心格；设计提案不等于真实住户、资源或运营能力 |
| 范围关系 | `footprintCellsInArea,associatedCellsInArea` | 前者是预留净空占地（不等于建筑基底），后者是站台/入镇等关联格（不等于聚落建筑）；地点中心可在快照外，不能把整座城塞进本图 |
| 邻接 | `neighbours` | 真实沙盘邻格；ID可在快照外，不代表可步行通过 |
| 资源 | `resources[].id,initialAbundanceKnown,initialAbundance` | 初始生成丰度，不是剩余数量或奖励额度；unknown不能当0；不支持资源种类应显式报告/不实现 |
| 核污染 | `radiationRevision,radiationScope,radiationBand,radiationSourceId` | 当前仅人为指定弹坑局部范围；OutsideLocalZone只表示不在该局部圈，不能推断安全或水源可用 |
| 信息可见性 | `explored` | 给生成器的内部事实，不可直接变成玩家已知情报；不要自动揭露桃花源或未发现地点 |
| 能力缺口 | `unsupported[]` | 明确未知；与“没有”“安全”“资源有效”不同。不得静默省略这些边界 |

## 4. 地图到二维纸面的映射

原点是快照中心格的局部XZ中心，投影到`paperOrigin`；它**不是自动把真实下车点移到该中心**。准确请求/地面世界位置仍保存在area里。`MapLocalToPaper`只做统一比例和旋转，不镜像、不分别拉伸X/Z；输出Vector2.y对应探险场景Z。高度作为独立事实保留，纸面图可用坡/山插画表现。

`mapLocalForward=(0,1)`表示上北下南、左西右东；如果采用行进方向构图，先由调用方提供“沙盘局部XZ”的方向。全图一起旋转；不要为迁就节点朝向单独移动湖和镇。

TrySample按实际轴向六边坐标查找，格内返回同一个事实格；不会在边界外找最近一格来铺满画板。圆形六边邻域外的纸边可以留白或遮罩；若可玩节点落在无数据处，需要扩大明确请求范围或缩小可玩域，而不是补造地形。纸边装饰与真实雪地分开。

25.46×16.26是组员的画板表现尺寸，不是沙盘覆盖米数。**首版范围继续由调用方显式选择**，未擅自替双方敲定探索半径。8圈样例217格、12圈469格；大城市可能只展开一个边缘街区。若确需整城超过32圈，应另行扩展请求契约，不偷偷放大当前图。

AreaId含中心格和半径；同一次探险存档必须固定范围、投影、内容版本及布局种子。改变范围可能改变局部布局种子；重叠区域的大地貌仍来自同一cellId事实。读取旧JSON不会自动核验现役世界修订，进入前由调用方比较版本；不支持版本报错，不能降级成随机雪原。

## 5. 对现有探险生成器的接入约定

已重新核对GitHub当前默认分支，规则文件及四份生成源码的blob与11月13日参考副本一致。入口仍是`ExpeditionMapPlanner.Build(int seed, ExpeditionTerrainRules rules, out report)`，不会自动读取本接口。

接线时保留现有节点→地形→道具→校验的总体流程：

1. 先接收并Validate上下文、检查版本/下车适宜性；缓存一份，不每帧读全图。
2. 节点可以先排，但候选位置用TrySample约束到已知适合地形；节点biome从该位置事实取得。不得先随机biome，再强制改写周围地形。
3. `ExpeditionTerrainField`在有效范围采样沙盘；林缘表现可以细化，主要水陆、山地高低关系及已有聚落位置保留。节点/装饰清场不改写水体。
4. `ExpeditionFeatureField`依据实际山水范围摆图，取消本区不存在的大山湖硬配额；铁路/矿洞/温泉等语义不足时不能凭名字臆造路线与设施功能。
5. `ExpeditionPoiField`结合地点种类、规模、生计与区域选主题；自创小POI不冒充沙盘已有大城市或稀有粮食盆地。玩法奖励与资源事实另行核对。
6. `ExpeditionTerrainValidator`新增地理一致性检查：地点身份、水陆方位、范围外节点、未知能力误用。冲突时调整节点或返回明确失败；不能沿用“返回违规最少图”把地理冲突悄悄交给玩家。原seed-only入口只作为独立随机预览。

建议探险侧最终增加`Build(PcgExplorationContext context, ExpeditionTerrainRules rules, out report)`，上面是接线约定，**该重载本轮未代组员实现**。数据结构已经能直接读；生成算法如何使用它仍需消费方接线。

## 6. v1明确没承诺的部分

尚未导出最终双层森林覆盖、温泉最终融冰形状、完整铁路/桥隧线段、全部地标轮廓和设施目录；也没有徒步路径可达性、实时资源消耗、污染风/水传播与定居点供给有效性。已有mine等登记地点会出现在places，但一个可见温泉/军用模型不保证已经是独立语义记录。

因此本版能锁定“地形/水陆/聚落/相对方位的基础”，不能保证每个可见地物一一复刻。消费方缺少必需事实时应报告不支持，不能把它随机补成不同地理。未修改`Assets/Scripts/Core`，仅读取现有`HexCoord`；接口在地图模块，不改事件enum、列车、场景切换或探险生成代码。

## 7. 真实样例与本轮验证

`Docs/Examples/ExplorationContextV1/`包含从当前主工程实际捕获的林材镇接近点、水岸、地图边界、桃花源四份JSON及passed.txt。样例用于读取/调试，不是所有种子都固定读取这四处。

Unity已验证：JSON往返、重复捕获一致；四种旋转下每个格子映射回来仍是原cellId；水陆和地点关联不变；访问种子不改变地理/固定布局；水面拒绝保留；地图边界缺格不补造；非法版本/空JSON/零朝向/零比例拒绝；查询不修改探索记录。四份JSON同时通过Draft2020-12结构校验。菜单：`Snowrail → 地图交接 → 导出探险上下文并检查`。

该菜单短暂进入已保存主沙盘读取事实，然后回到编辑模式。未进行全图重生成、整段性能测试或重新打包。

## 8. 地区远征断路补充（2026-11-15）

上文样例与局部污染说明属于旧主沙盘；地区版当前事实以 `Docs/沙盘-从这里开始.md` 为准。地区的 `RegionAtlasExploration.TryCapture` 沿用此契约，新增 `rail-damage` 地点；格子仍可能优先归属包围它的军事遗址。

需要断轨详情时，对同一上下文调用 `AtlasRouteDamageContext.Capture(world, context)`，读取 `snowrail.route-damage-context` v1：断口身份、类型、相关军事遗址、占地与既有停车点。只返回与此次局部格子相交的现场，不揭露其他线路；列车停车点不等于可下车点。详见 [断路现场](地区远征-断路现场.md)。地区版仍不提供核污染传播、修复玩法或探险消费方实现。

## 地区版静态污染更新（2026-11-15）
地区版已导出局部沉降/同湖和既有下游方向的静态污染；这取代上文“地区版无核污染”的旧边界。格子辐射档直接在主包读取。水源、资源可用性与聚落停止补给需要对同一主包调用 `AtlasFalloutContext.Capture(world, context)`；它不修改 Core，也不替代主快照。字段、实例及消费方尚未接线的边界详见[污染与取水](地区远征-污染与取水.md)。数据查询不等于玩家获知，不代表动态核物理模拟。

## 地区版林团疏密补充（2026-11-15）

主包的 `baseForestWeight` 仍表示自然格的基础森林倾向。需要与沙盘林团、空隙一致时，对同一主包调用 `AtlasForestContext.Capture(world, context)`，返回 `snowrail.forest-context` v1；`worldId`、`areaId` 和每项 `cellId` 与主包对应，不返回区域外内容，也不修改共享 Core。

- `naturalForestWeight`：原自然森林潜力，不是木材产量。
- `patchMultiplier`：保存世界的林团倍率；只对配置的林地群落生效，旧世界为1。消费方可用基础森林倾向乘此倍率，再叠加自身植被细节与占地规则。
- `sandboxTree`：该沙盘细格实际是否有树。它用于对照，不要求探险地图逐棵复刻，也不代表可采集资源、碰撞或路径可达性。

大水系、群落与地点边界继续以主包为准。林团倍率不授权在水面、铁路、建筑或已登记地标内种树。地图侧已接入；探险消费方仍未接线。

## 地区版：车停在城边时怎么读

从 `area.centerCell` 找停车所在格，再用该格的 `placeId` 查同包的 `places`。如果地点是聚落，且中心格只在 `associatedCellsInArea`、不在 `footprintCellsInArea`，它就是入镇的站口或短引道。此时可以用聚落规模和生计作为探险背景，仍保留脚下的铁路或雪地；不能凭聚落身份就生成房屋或强制城市事件。只选择“出现在周边列表里的第一座城”会把附近荒野也算进城。

地区数据修订为 `<worldId>/sites-v2`。站口必须属于该地的实际运输线，并在窄带内经相邻干地接上聚落占地；不跨水、断轨、过大的相邻高差或其他地点。普通聚落的 `routeConnected` 表示原有铁路服务关系，不保证当前支线完好、可以步行抵达或仍有补给。读取下车适宜性仍用 `area.rejection`。此变更不重建地形、线路或存档；地图侧已导出，探险和事件消费方尚未接入。

## 地区版：一次读取同一地点的上下文

最初的组合包 v1 新增 `AtlasExplorationBundle.TryCapture`，参数与 `RegionAtlasExploration.TryCapture` 相同，输出改为组合包。`snowrail.atlas-exploration-bundle` v1 包含原样的 `context` 主包，以及 `forest`、`fallout`、`traces`、`routeDamage` 四份附加包。原主包与单独读取接口继续可用；没有修改共享 Core 或探险生成器。

```csharp
if (AtlasExplorationBundle.TryCapture(world, requested, 8, Vector2.zero,
    Vector2.up, 1, "expedition-v1", visitSeed, out var bundle, out var error))
{
    // Capture success does not grant permission to disembark.
    bool suitable = bundle.context.MapEntrySuitable;
    string saved = bundle.ToJson();
    var restored = AtlasExplorationBundle.FromJson(saved);
}
```

`Validate` 检查包版本、世界/区域身份、森林和污染格子与主包一一对应，痕迹/供给失效所属地点，以及断路占地与局部范围相交。完整痕迹或断路占地可以伸出本次范围，不应把外侧格子当作已读取的地形。`relatedLegId` 保留货场的实际运输支线关联。各包的 `unsupported` 保留原能力边界。

所有输出记录为独立副本，消费方修改不回写沙盘。读取不揭雾、不授予路况知识；数据包不是玩家界面可直接展示的情报清单。水面等不适宜下车的位置仍可获得预览上下文，调用方须继续检查 `MapEntrySuitable`、停车状态及玩法条件；不自动移动列车。世界范围外/无效坐标返回失败；非法参数或不匹配的包明确报错。

此入口聚合已有事实，不补造奖励、敌人、NPC、实时污染或完整铁路曲线。探险消费方仍未接线。

当前保存世界 `atlas-v6-8BC2EFE48BFD` 的四份样例在 [AtlasExplorationBundleV1](Examples/AtlasExplorationBundleV1/)：树林、货场中心单格、污染水源周边、断轨中心单格。Unity 已检查 JSON 往返、完整占地跨出局部范围、水面拒绝保留、身份/版本/格子/地点错配拒绝、副本修改不影响权威世界及查询不改变探索知识。可通过 `Snowrail.ArtTools.Regions.ExplorationBundleCheck.Run` 在已有场景执行局部数据检查；未做重生成或全程行车。


## 地区组合包 v2：粮谷与窄口道路（2026-11-15）

`AtlasExplorationBundle.TryCapture` 现在输出组合包 **schemaVersion=2**，新增 `sanctuary`，聚合已有 `AtlasSanctuaryContext` v1。主 `PcgExplorationContext` 和各附加包的格式版本保持原样；组合包版本与主快照版本是两回事。现有四个附加包继续保留。没有修改共享 Core，也没有实现探险生成消费方。

`FromJson` 继续读取旧组合包 v1；旧组合包 v1 的 `sanctuary` 始终返回 null（v1 不声明该字段），意思是“当时未捕获”，不能解读成“此处没有粮谷”。新 v2 必须有该上下文：成功查询且附近没有相关粮谷时，`sanctuary.sanctuaries` 是空数组。读取旧文件不补查当前世界、不悄悄升级事实。

### 粮谷内与山口外的区别

局部快照包含原粮谷内部，或者与保存的运粮山道格相交时，返回 `food-sanctuary` 地点和同身份的粮谷记录。只读取窄口/山道单格也能获得关联：`places[].associatedCellsInArea` 包含该格，但 `footprintCellsInArea` 为空，格子的 `region` 仍为 `Wilderness`，不把道路改为建筑或农区。消费方可通过关联格找到道路对应的粮谷，不应仅凭地点列表就在脚下生成房屋。

单独接触周围山脊、远处其他聚落，不会因为靠近就返回粮谷；不会改写玩家已探索状态。当前地点数据修订为 `<worldId>/sites-v3`，旧存档快照保持原修订，调用方不可把两次修订视为同一份地点内容。

### 读取同源事实

| 字段 | 含义和使用边界 |
| --- | --- |
| `id` | 与主包的 `worldId + "/" + id` 地点身份对应 |
| `waterSource` / `natureCell` | 全图**粗自然格**编号，不能当成本地细格 `cellId`；不把源格编号直接当作取水位置或可饮用判定 |
| `heatSource` | 当前指定的局部天然地热设定；不是热扩散模拟结果 |
| `supplyStatus` | `AuthoredFoodExporter` 表示设计上的粮食输出地，不能当作实际产量、库存或交易可用性 |
| `position` / `entrance` / `approach` | 保存的沙盘坐标；可通过主包 `MapLocalToPaper` 按相同尺度和朝向投影 |
| `road` | 按行进顺序保存的山道坐标，可细化表现；不保证探险地图导航可达 |
| `roadCells` | 排序后的道路细格 ID 集合，**不是道路行进顺序** |
| `interiorCells` / `modifiedCells` / `heights` | 粮谷内部、地形改动格及一一对应高度；属于完整地点记录，可能超出本次局部快照 |
| `sunlightDirection` | 选址检查使用的预设日照方向，不是季节太阳轨迹或当前灯光 |
| `unsupported` | 产量、贸易、幸存者、热模拟、季节光照、徒步导航等仍未实现 |

完整粮谷记录可含范围外的道路、入口与地形改动。**探险可玩范围仍由 `context.Area.Cells` 限定**：只能在已捕获格子内展开内容，范围外坐标不等于已查询地形，更不等于玩家已知。该交接不移动列车、不解除水面或陡坡的下车拒绝、不自动揭露隐蔽粮谷。

`Validate` 除既有检查外，要求粮谷附加包世界/区域/版本一致，与主包 `food-sanctuary` 地点一一对应；缺包、缺记录、重复记录及无关记录明确拒绝。所有嵌套数组为独立副本，消费方修改不会回写沙盘。


本轮真实样例与检查证据见 [AtlasExplorationBundleV2](Examples/AtlasExplorationBundleV2/README.md)：世界 `atlas-v6-75A5DDA2D001` 的粮谷内部、窄口单格、山道外端单格、无关聚落。Unity 已通过道路关联/占地区分、完整同源记录、JSON往返、身份/版本/遗漏/重复/无关记录拒绝、四份真实旧v1读取、嵌套副本隔离及探索记录不变检查。入口检查保留实际下车拒绝，不将测试成功当成允许下车。

运行入口为 `Snowrail.ArtTools.Regions.SanctuaryBundleCheck.Run`，只读取已保存场景；本轮没有地图重生成、照片变化或全程行车。旧四份v1样例保留在原目录。

## 贸易设施并入统一组合包（v3）

`AtlasExplorationBundle.TryCapture` 当前输出 **schemaVersion=3**，新增 `trade`，包含原 `AtlasTradeContext` v1。此前的 `context`、`forest`、`fallout`、`traces`、`routeDamage`、`sanctuary` 全部保留；主快照版本和独立附加包版本没有变化。仅地图侧聚合入口升级，未修改共享 Core 或探险生成器。

新调用方只需读取 `bundle.trade.places`，不用另查贸易接口。独立的 `AtlasTradeContext.Capture(world, bundle.context)` 仍可用，结果与统一入口一致。

| 字段 | 含义与边界 |
|---|---|
| `siteId` / `placeId` | 原聚落身份 / 带世界前缀的身份，必须属于本次主快照地点 |
| `commodity` / `role` | 资源种类及收购、集散等地图侧角色 |
| `sourceCells` | 全图粗格资源来源编号；不是探险细格编号，也不表示可领取产量 |
| `haulCells` | 全图细格短驳路径，完整记录可超出本次局部快照 |
| `potentialPartnerId` | 潜在伙伴的聚落身份，可能位于快照外；不包含对方完整地点信息 |
| `inventoryStatus` | 当前固定为 `Unknown`；不把缺少库存当作库存为零 |
| `partnerRouteStatus` | 当前固定为 `NotVerified`；短驳存在不等于两个镇之间商路已验证 |
| `supplySuspended` | 与原局部污染供给关闭记录同源，不代表实现了实际交易结算 |

新v3包必须带有效 `trade` 头和 `places` 数组。没有本地贸易点时数组为空；旧v1/v2经 `FromJson` 读取时 `trade=null`，表示当时没有捕获这一类信息，不能解释成附近没有贸易。旧v1同时保持 `sanctuary=null`。旧JSON样例继续保留。

贸易记录不得冒充玩家已知情报。来源粗格与潜在伙伴引用可以用于生成一致的背景，但不会自动揭开迷雾、标出远方伙伴或授予可用物资。下车是否合法仍读取 `context.MapEntrySuitable`。

v3实际样例与当前检查结果见 [AtlasExplorationBundleV3](Examples/AtlasExplorationBundleV3/README.md)。检查入口为 `Snowrail.ArtTools.Regions.TradeBundleCheck.Run`；它只读保存世界、输出样例，不重生成地图或运行列车。探险消费方仍未接线。

## v4追加铁路隧道（2026-11-16）

当前统一组合包输出v4，新增`tunnels`（格式`snowrail.tunnel-context`，schemaVersion=1）。基础地图接口不变。隧道记录分别保存轨道路径、洞口、净空和完整洞顶占地；caps中的surface为山顶、floor为下方地面、underside为覆土下沿，outline为世界坐标水平多边形。不能将上下两层合并；主快照的格子高度采用surface，地下线路由附加记录解释。

洞内下车请求返回既有Tunnel拒绝；山顶不误判为洞内，但仍需遵守其他地形拒绝条件。v1–v3读取`tunnels=null`代表未查询，v4空数组表示本次范围内无隧道。完整占地可超出局部范围，消费方应裁切。示例为[当前隧道组合包](地区远征第二版照片集-2026-11-14/铁路隧道接入/exploration.json)，实现及检查见[铁路隧道接入](地区远征-铁路隧道接入.md)。探险消费方仍未接入。

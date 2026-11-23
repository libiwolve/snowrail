# 林边住户与旧运材痕迹：当前同源现场包

世界 `atlas-v6-7E40A9F17DCE`，2026-11-16，现有 v5 格式。三份包来自同一世界的三个真实位置，半径三格；沿途读取与对应探险包投影一致，查询未修改玩家知识。劈柴垛更换前后包逐字节相同。

| 文件 | 本次范围内的地点 | 含义 |
| --- | --- | --- |
| rail-bundle.json | 无 | 最近铁路位置；该范围未包含下面两处地点，不表示附近整片地区无人。 |
| home-bundle.json | household-n569 | settlement / Dwelling / InhabitedHouseholdInventoryUnknown；生计 forestry，routeConnected=false。有人居住，库存与能否补给未承诺。 |
| trace-bundle.json | trace-logging-sled-3733 | human-trace / Micro / AuthoredScenario；routeConnected=false。运材活动痕迹，不应自动当住宅，也不能推导为全局无人。 |

地点字段见 `context.area.places`。照片中的炉烟、暖窗和柴垛只表达生活外观，不创建资源库存或奖励。地图事实和玩家已知路况仍分开读取；不能仅凭现场包提前授予路况知识。

[共同读取入口](../../地区远征-列车沿途与探险现场.md) · [本批实拍与接入](../../地区远征-住户劈柴垛.md)。消费方未接线。

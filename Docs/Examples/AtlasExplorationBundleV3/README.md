# 统一探险组合包 v3：贸易样例

来自主工程保存世界 `atlas-v6-9DFF931B3E4F` 的实际局部查询。

| 文件 | 地点 | 读取结果 |
|---|---|---|
| `site-n1487.json` | 林业镇木材收购台 | wood / ResourceCollectionYard，5个粗格来源、9格短驳 |
| `site-extra-n14145.json` | 渔村收鱼棚 | fish / FishCollectionShed，5个粗格来源、13格短驳 |
| `site-extra-n11499.json` | 鱼货集散镇 | fish / FishFreightDepot，1个粗格来源、13格短驳 |
| `unrelated-site.json` | 无贸易设施的聚落 | `trade.places=[]`，已查询但没有本地贸易记录 |

入口 `AtlasExplorationBundle.TryCapture` 一次带齐原主快照、林团、污染、痕迹、断路、粮谷与贸易；读取 `trade.places` 即可，独立贸易查询保留。字段说明见[数据契约](../../沙盘与探险PCG数据契约-v1.md)。库存为未知，潜在伙伴路线未验证，不据此生成已可领取的物资。

Unity 局部检查实际覆盖三类贸易地点：统一/独立查询一致、JSON往返、身份与局部地点范围、错误头/重复或外部地点/缺失数组/虚构库存状态拒绝、嵌套数组副本隔离、世界与探索记录保持。另读取了原目录中的4份v1与4份v2真实样例，旧包的 `trade` 保持null，表示未捕获。

`passed.txt` 是本次输出。只做数据交接检查，没有地图重生成、列车实跑、性能检查或探险消费端实现。三处新样例的查询成功也不保证中心点允许下车，请读取各自主快照的下车有效性。

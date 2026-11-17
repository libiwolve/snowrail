# 沙盘事件剧情设计（PR60，2026-11-16；2026-11-18 落地）

> 这些是 **17 条沙盘事件（Sandbox）**，已按 T1/T2/T3 补成完整 md。
> 已落 17 份 `EventData/Sandbox/EVS-*.json`、42 张 NOD 卡；与通用事件分区。
> 运行时只从 `Sandbox` source 抽取，不放进 `Common`，也不进通用 EventDeck。

来源：
- `Docs/Events/沙盘事件表-2026-11-16.md`
- `Docs/Examples/AtlasSandboxEvents/README.md`

## 清单

| ID | 名称 | 复杂度 | 地图依据 | 入口卡 | 模块数 | 文件 |
|---|---|---|---|---|---:|---|
| `EVS-buriedroof` | 雪下的屋顶 | T1 | `trace:snow-buried-house` | `EVT-buriedroof` | 5 | `EVS-buriedroof.md](EVS-buriedroof.md) |
| `EVS-cliffline` | 崖口断线 | T3 | `hazard:Cliff` | `EVT-cliffline` | 11 | `EVS-cliffline.md](EVS-cliffline.md) |
| `EVS-coalyard` | 煤镇采装场 | T2 | `trace:coal-town-yard` | `EVT-coalyard` | 8 | `EVS-coalyard.md](EVS-coalyard.md) |
| `EVS-emptycart` | 被搬空的弃车 | T1 | `trace:abandoned-cart` | `EVT-emptycart` | 5 | `EVS-emptycart.md](EVS-emptycart.md) |
| `EVS-freightend` | 停用装卸台 | T1 | `trace:freight-terminus` | `EVT-freightend` | 5 | `EVS-freightend.md](EVS-freightend.md) |
| `EVS-hotspring` | 未冻的温泉 | T2 | `spring:` | `EVT-hotspring` | 8 | `EVS-hotspring.md](EVS-hotspring.md) |
| `EVS-household` | 荒野住户 | T2 | `household:` | `EVT-household` | 8 | `EVS-household.md](EVS-household.md) |
| `EVS-loggingrelic` | 林缘运材遗址 | T1 | `trace:logging-sled` | `EVT-loggingrelic` | 5 | `EVS-loggingrelic.md](EVS-loggingrelic.md) |
| `EVS-lookout` | 林区旧瞭望塔 | T1 | `trace:forest-lookout` | `EVT-lookout` | 5 | `EVS-lookout.md](EVS-lookout.md) |
| `EVS-nucleargap` | 核坑断线 | T3 | `hazard:NuclearGap` | `EVT-nucleargap` | 12 | `EVS-nucleargap.md](EVS-nucleargap.md) |
| `EVS-nuclearruin` | 核坑军址 | T2 | `impact:` | `EVT-nuclearruin` | 7 | `EVS-nuclearruin.md](EVS-nuclearruin.md) |
| `EVS-pump` | 停摆取水泵房 | T1 | `trace:water-intake` | `EVT-pump` | 5 | `EVS-pump.md](EVS-pump.md) |
| `EVS-railrecord` | 旧路况记录 | T1 | `report:` | `EVT-railrecord` | 5 | `EVS-railrecord.md](EVS-railrecord.md) |
| `EVS-relay` | 失联中继站 | T1 | `trace:silent-relay` | `EVT-relay` | 5 | `EVS-relay.md](EVS-relay.md) |
| `EVS-rockfall` | 落石断线 | T3 | `hazard:Landslide` | `EVT-rockfall` | 10 | `EVS-rockfall.md](EVS-rockfall.md) |
| `EVS-shoreboat` | 岸边废船 | T1 | `trace:stranded-boat` | `EVT-shoreboat` | 5 | `EVS-shoreboat.md](EVS-shoreboat.md) |
| `EVS-waiting` | 风雪候车亭 | T1 | `trace:rail-shelter` | `EVT-waiting` | 5 | `EVS-waiting.md](EVS-waiting.md) |

## 全局状态

- 17 条完整 md 设计，共 **114 个模块**；T1 10 / T2 4 / T3 3。
- NOD 共 **42 个**：入口 17，内部 25。
- 42 张 `EVT-` NOD 卡已落 CardData / Prefab / CardCatalog，每张 NOD 独立卡。
- 17 份 EventStory JSON 已落 `Assets/Resources/EventData/Sandbox/`。
- `EventSystem.Library.Stories` 已载入 17 条 Sandbox 剧情。
- 权重保留提案的 1，未平衡；地图资格已接。

## NOD 卡清单

42 个 NOD 的逐卡文字见
[`stories2-NOD卡牌缺口-2026-11-17.md`](stories2-NOD卡牌缺口-2026-11-17.md)。
美术交付说明见
[`卡牌美术交付-第二轮-NOD卡-2026-11-17.md`](../卡牌美术交付-第二轮-NOD卡-2026-11-17.md)。

## 分区约定

1. 这 17 条是 **Sandbox** 事件，只放 `EventData/Sandbox/`。
2. 不要放进 `EventData/Common/`，也不要加进通用 `EventDeck`。
3. 卡牌仍共用全局 `CardCatalog`；NOD 卡本身不属于某个 source。
4. 沙盘 roll 时只从 `EventStorySource.Sandbox` 的这 17 条中抽取；通用事件是否同时出现由 `StoriesFor` 的 Common 规则决定。

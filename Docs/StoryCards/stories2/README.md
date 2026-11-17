# 新事件剧情设计（PR60，2026-11-16；2026-11-17 补全）

> 这些是沙盘侧在 PR60 新增的 **17 条故事设计**，现已按 T1/T2/T3 补成完整 md。
> **仍不是可玩运行时**：没有 EventStory JSON、没有卡面/CardData，尚未接线。
> 继续放在 `stories2/`，等卡面和事件接线后再迁入正式 `stories/`。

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
- 需要 **42 张 `EVT-` 卡**，当前 **0 张存在**（入口和内部 NOD 卡都待做）。
- 没有 EventStory JSON；`EventSystem.Library.Stories` 里仍不存在这 17 条。
- 权重保留提案的 1，未平衡；地图资格已接，抽牌/绑定仍未接线。

## NOD 卡缺口

共 42 个 NOD，需要 42 张独立 `EVT-` 卡（入口 17 + 内部 25）；
清单见 [`stories2-NOD卡牌缺口-2026-11-17.md`](stories2-NOD卡牌缺口-2026-11-17.md)。
美术交付说明见 ``卡牌美术交付-第二轮-NOD卡-2026-11-17.md`](../卡牌美术交付-第二轮-NOD卡-2026-11-17.md)。

## 使用约定

1. 不要把这 17 条直接塞进 `loadedStoryIds` 放行；
2. 剧情 md 已完整，但还要补 42 张 NOD 卡面和 EventStory JSON；
3. 卡面/描述必须与真实地点一致，每个 NOD 用独立卡；
4. 卡面、JSON、事件接线都完成后，再迁入正式目录。

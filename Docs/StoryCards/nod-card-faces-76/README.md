# NOD 卡面备份（76 张）

> 来源：`Docs/CleverXiaobai/nod-card-faces-76(1)`，2026-11-18 收到。
> 内容：76 张 NOD 事件卡面 + `manifest.json`。不含 CardData / Prefab / Material。

## 范围

| 来源 | 数量 |
|---|---:|
| stories 内部 NOD | 34 |
| stories2 NOD | 42 |
| **合计** | **76** |

## 文件

- `EVT-*_face.png`：76 张 512×715 卡面。
- `manifest.json`：`id / kind=Event / displayName / description`，和卡面一一对应。

## 用途

- 工程内副本：`Project/snowrail/Assets/Cards/Textures/Faces/`
- 导入源：`Project/snowrail/Assets/Cards/NodImport/`
- 卡牌资产：`Assets/Data/Cards/`、`Assets/Prefabs/Cards/`、`Assets/Cards/Materials/`
- 卡牌索引：`Assets/Resources/EventData/CardCatalog.asset`
- 事件池入口卡：`Assets/Resources/EventData/EventDeck.asset`

## 注意

- 每个 NOD 一张独立卡，不能复用入口卡。
- 这 76 张是美术交付备份；最终以工程内 face 和 CardData 为准。
- 文字、标题、卡 id 的逐卡清单见：
  - `stories/stories-NOD卡牌缺口-2026-11-17.md`
  - `stories2/stories2-NOD卡牌缺口-2026-11-17.md`

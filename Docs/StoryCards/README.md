# Story & Card Backup（公开备份）

> 2026-11-18 ｜ 范围：22 条正式故事 + 17 条 stories2 故事（md + EventStory JSON）、
> 第一轮 93 张卡面、第二轮 76 张 NOD 卡面、176 张卡牌定义。
> 这是**内容、运行时文本与贴图备份**，不是 Unity 生成物备份。

## 包含什么

| 内容 | 数量 | 位置 |
|---|---:|---|
| 正式故事设计稿 | 22 条 | [`stories/`](stories/) |
| stories2 故事设计稿 | 17 条 | [`stories2/`](stories2/) |
| 开头引导故事与美术 | 8 条 + 20 张图 | [`intro/`](intro/) |
| 正式故事 EventStory JSON | 22 份 | [`json/`](json/) |
| stories2 EventStory JSON | 17 份 | [`json-stories2/`](json-stories2/) |
| 第一轮交付卡面 | 93 张 | [`card-faces/`](card-faces/) |
| 第二轮 NOD 卡面 | 76 张 | [`nod-card-faces-76/`](nod-card-faces-76/) |
| 第一轮卡牌定义清单 | 93 条 | [`manifest.json`](manifest.json) |
| NOD 卡牌定义清单 | 76 条 | [`nod-card-faces-76/manifest.json`](nod-card-faces-76/manifest.json) |
| 故事总览 / 卡牌总表 | 2 份 | [`stories/README.md`](stories/README.md)、[`stories/卡牌总表.md`](stories/卡牌总表.md) |
| 动作牌美术方向 | 1 份 | [`stories/动作牌美术方向-2026-11-14.md`](stories/动作牌美术方向-2026-11-14.md) |
| 美术交付 / 评审记录 | 多份 | 本目录根下、`stories/` |

合计：

- **169 张卡面** = 93 第一轮 + 76 第二轮 NOD
- **176 张卡牌定义** = 100 现有 + 76 NOD

## 事件分区

- **通用事件（Common）**：`stories/` + `json/`，22 条，运行时 `EventData/Common/`
- **沙盘事件（Sandbox）**：`stories2/` + `json-stories2/`，17 条，运行时 `EventData/Sandbox/`
- 通用事件可出现在沙盘；沙盘事件不会进入通用/探索抽取
- 通用 `EventDeck` 只保留 22 张通用事件入口卡，不包含 17 张沙盘入口卡
- 卡牌共用全局 `CardCatalog`，NOD 卡面不按 source 复制两份

## 不包含什么

- **不包含 Unity 生成物**：`CardData`、Prefab、材质、`CardCatalog`、`EventDeck` 都是可再生成的。
- **不包含旧卡**：`EVT-discover-bush`、`EVT-rock-pile`、4 张旧 `ACT-*`、`ITM-stone` 不属于这两批故事。
- **不包含 `EVS-bush` / `EVS-stones` 的 JSON**：它们是旧样例，不在 22 + 17 条内。
- **开头引导音效不在本备份**：声音资源单独交付，之后接。

## 以后怎么重新导入

Unity 工程在：

```text
Project/snowrail
```

第一轮卡面与清单：

```text
Project/snowrail/Assets/Cards/Import/
  manifest.json
  <cardId>_face.png
```

然后运行：

```text
Tools → Snowrail → 卡牌 → 第一轮：导入 92 张卡面并生成卡牌
```

第二轮 NOD 卡面与清单：

```text
Project/snowrail/Assets/Cards/NodImport/
  manifest.json
  <cardId>_face.png
```

NOD 卡已按同一套 CardData/Prefab/Material/face 结构生成；
若重做，保持 `Kind = Event`、每张卡面独立文字，不要复用入口卡。

剧情 JSON 放回：

```text
Project/snowrail/Assets/Resources/EventData/Common/EVS-*.json
Project/snowrail/Assets/Resources/EventData/Sandbox/EVS-*.json
```

`StoryLibrary` 会从 `Common` / `Sandbox` 载入 22 + 17 条。

## 读故事

- 先看 [`stories/README.md`](stories/README.md)：22 条正式故事总览。
- stories2 看 [`stories2/README.md`](stories2/README.md)：17 条 T1/T2/T3 完整设计。
- 正式运行时剧情看 [`json/`](json/)；stories2 看 [`json-stories2/`](json-stories2/)。
- 卡牌 id / 名称 / 出现故事看 [`stories/卡牌总表.md`](stories/卡牌总表.md)。
- NOD 卡面缺口与文字见 `stories/stories-NOD卡牌缺口-2026-11-17.md`、`stories2/stories2-NOD卡牌缺口-2026-11-17.md`。

## 来源

- 故事设计：`Docs/CleverXiaobai/stories/`、`Docs/CleverXiaobai/stories2/`
- 第一轮美术：`Docs/CleverXiaobai/card-faces-92/`
- 第二轮 NOD 美术：`Docs/CleverXiaobai/nod-card-faces-76(1)/`
- 工程：`Project/snowrail`

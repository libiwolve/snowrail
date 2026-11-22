# Story & Card Backup（公开备份）

> 2026-11-22 ｜ 范围：22 条正式故事 + 17 条 stories2 + 8 条开头引导，
> 对应 md、EventStory JSON、卡面、底图和开头引导音效。
> 这是**内容、运行时文本、贴图与音效备份**，不是 Unity 生成物备份。

## 目录按类型分

```text
Docs/StoryCards/
  README.md              ← 本索引
  md/                    ← 只放故事 md（不带总览/评审/清单）
  storyjson/             ← 所有 EventStory JSON
  cardjson/              ← 所有卡牌/底图 manifest
  textures/              ← 所有卡面与空间底图
  audio/                 ← 所有音效文件
```

## 包含什么

| 内容 | 数量 | 位置 |
|---|---:|---|
| 正式故事 md | 22 条 | [`md/stories/`](md/stories/) |
| stories2 md | 17 条 | [`md/stories2/`](md/stories2/) |
| 开头引导 md | 8 条 | [`md/intro/`](md/intro/) |
| 正式故事 JSON | 22 份 | [`storyjson/common/`](storyjson/common/) |
| stories2 JSON | 17 份 | [`storyjson/stories2/`](storyjson/stories2/) |
| 开头引导 JSON | 8 份 | [`storyjson/intro/`](storyjson/intro/) |
| 第一轮卡面 | 93 张 | [`textures/card-faces/`](textures/card-faces/) |
| 第二轮 NOD 卡面 | 76 张 | [`textures/nod-card-faces-76/`](textures/nod-card-faces-76/) |
| 开头引导卡面 | 12 张 | [`textures/intro-cards/`](textures/intro-cards/) |
| 开头引导底图 | 8 张 | [`textures/intro-backgrounds/`](textures/intro-backgrounds/) |
| 开头引导音效包 | 102 个文件 / 31.5MB | [`audio/intro/`](audio/intro/) |
| 卡牌/底图 manifest | 3 份 | [`cardjson/`](cardjson/) |

合计：

- **181 张卡面** = 93 第一轮 + 76 NOD + 12 开头引导
- **8 张开头引导底图**
- **188 张卡牌定义** = 100 现有 + 76 NOD + 12 开头引导
- **8 条开头引导故事 + 8 份 Tutorial JSON + 完整音效候选包**

## 事件分区

- **通用事件（Common）**：`md/stories/` + `storyjson/common/`，22 条
- **沙盘事件（Sandbox）**：`md/stories2/` + `storyjson/stories2/`，17 条
- **开头引导（Tutorial）**：`md/intro/` + `storyjson/intro/`，8 条；不进入随机抽取
- 通用事件可出现在沙盘；沙盘事件和 Tutorial 不进入通用随机池
- 通用 `EventDeck` 只保留 22 张通用事件入口卡

## 不包含什么

- **不包含 Unity 生成物**：`CardData`、Prefab、材质、`CardCatalog`、`EventDeck` 都是可再生成的。
- **不包含旧卡**：`EVT-discover-bush`、`EVT-rock-pile`、4 张旧 `ACT-*`、`ITM-stone` 不属于这批故事。
- **不包含 `EVS-bush` / `EVS-stones` 的 JSON**：它们是旧样例，不在 22 + 17 + 8 条内。

## 重新导入

Unity 工程：

```text
Project/snowrail
```

剧情 JSON 放回：

```text
Project/snowrail/Assets/Resources/EventData/Common/EVS-*.json
Project/snowrail/Assets/Resources/EventData/Sandbox/EVS-*.json
Project/snowrail/Assets/Resources/EventData/Tutorial/EVS-*.json
```

卡面和底图按 manifest 放回对应 `Assets/Cards/Textures/Faces/` 与 `Assets/Art/Intro/Backgrounds/`。

音效包完整保留在 [`audio/intro/`](audio/intro/)；运行时已按 `story.sfx + EventEffect.sfxIndex` 接入 11 个 cue。

## 读什么

- 22 条正式故事：直接看 [`md/stories/`](md/stories/) 下的 `01-`…`22-` 文件
- 17 条 stories2：直接看 [`md/stories2/`](md/stories2/) 下的 `EVS-*.md`
- 8 条开头引导：直接看 [`md/intro/`](md/intro/) 下的 `A1`–`B5` 文件
- `md/` 只保留故事正文；总览、评审、卡牌总表、执行审计等文档没有放进公区备份

## 来源

- 故事设计：本备份 `md/`（源目录已按需清理）
- 第一轮美术：`textures/card-faces/`
- 第二轮 NOD 美术：`textures/nod-card-faces-76/`
- 开头引导美术：`textures/intro-cards/`、`textures/intro-backgrounds/`
- 开头引导音效：`audio/intro/`
- 工程：`Project/snowrail`

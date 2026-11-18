# Story & Card Backup（公开备份）

> 2026-11-17 ｜ 范围：已落地的 22 条故事内容（md + EventStory JSON）+ 第一轮 92 张卡面 + 当前 93 张卡牌定义。
> 这是**内容、运行时文本与贴图备份**，不是 Unity 生成物备份。

## 包含什么

| 内容 | 数量 | 位置 |
|---|---:|---|
| 故事设计稿 | 22 条 | [`stories/`](stories/) |
| 运行时 EventStory JSON | 22 份 | [`json/`](json/) |
| 故事总览 / 卡牌总表 | 2 份 | [`stories/README.md`](stories/README.md)、[`stories/卡牌总表.md`](stories/卡牌总表.md) |
| 动作牌美术方向 | 1 份 | [`stories/动作牌美术方向-2026-11-14.md`](stories/动作牌美术方向-2026-11-14.md) |
| 第一轮交付卡面 | 92 张 | [`card-faces/`](card-faces/) |
| 现有 `ITM-firewood` 卡面 | 1 张 | [`card-faces/ITM-firewood_face.png`](card-faces/ITM-firewood_face.png) |
| 卡牌定义清单 | 93 条 | [`manifest.json`](manifest.json) |
| 美术交付 / 落地 / 评审记录 | 3 份 | 本目录根下 |

合计 **93 张卡面** = 92 张新交付 + 1 张现有 `ITM-firewood`；对应 `manifest.json` 的 93 条定义。

## 不包含什么

- **不包含 `stories2/`**：那是 PR60 新增的 17 条事件提案，尚未落剧情/卡面，不算已落地内容。
- **不包含 Unity 生成物**：`CardData`、Prefab、材质、`CardCatalog`、`EventDeck` 都是可再生成的。
- **不包含旧卡**：`EVT-discover-bush`、`EVT-rock-pile`、4 张旧 `ACT-*`、`ITM-stone` 不属于这 22 条故事。
- **不包含 `EVS-bush` / `EVS-stones` 的 JSON**：它们是旧样例，不在本轮 22 条内。

## 以后怎么重新导入

Unity 工程在：

```text
Project/snowrail
```

把本备份的卡面与清单放进工程内：

```text
Project/snowrail/Assets/Cards/Import/
  manifest.json
  01...  <cardId>_face.png
```

然后运行：

```text
Tools → Snowrail → 卡牌 → 第一轮：导入 92 张卡面并生成卡牌
```

导入完成后，`Assets/Cards/Import/` 可以删掉。生成器会重建 CardData、Prefab、材质、CardCatalog 和 EventDeck。

> 也可以把 `manifest.json` 与卡面直接留在 `Assets/Cards/Textures/Faces/`，同一菜单会直接用现有卡面重生成。

剧情 JSON 放回：

```text
Project/snowrail/Assets/Resources/EventData/Common/EVS-*.json
```

`StoryLibrary` 会从 `Common` 载入这 22 条。

## 读故事

- 先看 [`stories/README.md`](stories/README.md)：22 条故事总览、复杂度、模块与卡牌数量。
- 运行时剧情看 [`json/`](json/)：`EVS-*.json`。
- 卡牌 id / 名称 / 出现故事看 [`stories/卡牌总表.md`](stories/卡牌总表.md)。
- 单条故事从 `stories/01-EVS-wreck.md` 到 `stories/22-EVS-bunkerdoor.md`。

## 来源

- 故事与卡牌表：`Docs/CleverXiaobai/stories/`
- 第一轮卡面：`Docs/CleverXiaobai/card-faces-92/`
- 现有 `ITM-firewood` 卡面：`Project/snowrail/Assets/Cards/Textures/Faces/`
- 清单：`Project/snowrail/Assets/Cards/Textures/Faces/manifest.json`

本目录是上述已落地内容的公开副本；源文件仍以工程与 `Docs/CleverXiaobai` 为准。

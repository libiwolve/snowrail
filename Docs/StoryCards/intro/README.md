# 开头引导 · 故事与美术备份（2026-11-22）

> 范围：`Docs/CleverXiaobai/tut/` 的 8 条开头引导故事 + 12 张卡面 + 8 张空间底图。
> 这是公区内容/贴图备份；不含 CardData/Prefab/材质等可再生成物。

## 包含

| 内容 | 数量 | 位置 |
|---|---:|---|
| 故事 / 节点图 / 清单 md | 14 | [`stories/`](stories/) |
| Tutorial EventStory JSON | 8 | [`json/`](json/) |
| 入口事件卡面 | 8 | [`card-faces/`](card-faces/) |
| 新物品卡面 | 4 | [`card-faces/`](card-faces/) |
| 空间底图 | 8 | [`backgrounds/`](backgrounds/) |
| 卡牌/底图清单 | — | [`manifest.json`](manifest.json) |

## 卡面

8 张入口卡：

```text
EVT-a1-dutyroom
EVT-a2-storeroom
EVT-a3-shed
EVT-b1-platform
EVT-b2-heating
EVT-b3-home
EVT-b4-dutyoffice
EVT-b5-shore
```

4 张物品卡：

```text
ITM-chocolate
ITM-photo
ITM-fishingrod
ITM-fish
```

规格：512×715 PNG，RGBA，sRGB，完整卡框和烤字。

## 底图

```text
A1_dutyroom_bg.png
A2_storeroom_bg.png
A3_shed_bg.png
B1_platform_bg.png
B2_heating_bg.png
B3_home_bg.png
B4_dutyoffice_bg.png
B5_shore_bg.png
```

规格：1920×1080 PNG，16:9，满幅无编号/无灰边。

## 运行时

- 卡面：`Assets/Cards/Textures/Faces/`
- 底图：`Assets/Art/Intro/Backgrounds/`
- JSON：`Assets/Resources/EventData/Tutorial/`
- 音效：之后单独接；本备份不含音频。

## 说明

- 每个探险地图节点只有一条故事；A1/A2/A3/B1–B5 不是故事节点。
- B1 只写初到；返程/Second departure 收在 B4 故事内。
- 卡面文字以 `stories/` 内对应故事为准；最终卡面提供的是排版后的紧凑文案。

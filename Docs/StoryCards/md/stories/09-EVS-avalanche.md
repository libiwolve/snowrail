# 09 · EVS-avalanche 雪崩坡

> **复杂度** T2 进阶｜**入口** `NOD-avalanche`（原表 `avalanche01`）｜**基础** 0.9｜**时段** Day 1 / Night 1.2｜**天气** Clear 0.7 / Snow 1.0 / Blizzard 1.4｜**区域** Wilderness 1.0｜**Vars** 无
>
> 一句话：三十度的雪坡，慢过、冲过，还是绕？坡那边，雪里还露着一只手。

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-avalanche<br/>发现雪坡<br/>EVT-avalanche"]:::node
    D1{{"DMD-avalanche-cross<br/>怎么过坡<br/>槽 0 动作 + 槽 1 绳索"}}:::demand
    N2["NOD-avalanche-far<br/>到了坡那边<br/>卡面 EVT-avalanche"]:::node
    D2{{"DMD-avalanche-survivor<br/>救不救<br/>槽 0 动作 + 槽 1 工具"}}:::demand
    N3["NOD-avalanche-thanks<br/>雪里的人是活的<br/>卡面 EVT-avalanche"]:::node
    S1("STL-avalanche-survivor<br/>他留下的东西<br/>奖励 0~2"):::settle
    S2("STL-avalanche-pack<br/>他的背包<br/>奖励 0~2"):::settle
    S3("STL-avalanche-buried<br/>被雪埋住<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"冲刺 + 绳索 · 架绳"| N2
    D1 -->|"屏息慢过 / bodyTemp -4, satiety -4"| N2
    D1 -->|"冲刺 · 成功 w2"| N2
    D1 -->|"冲刺 · 引发雪崩 w1"| S3
    D1 -->|"离开"| E1
    N2 --> D2
    D2 -->|"徒手挖 / health -8, bodyTemp -4, spirit +10"| N3
    D2 -->|"用工具挖 / satiety -4, spirit +10"| N3
    D2 -->|"拿走他的包 / spirit -8"| S2
    D2 -->|"离开"| E1
    N3 --> S1
    S1 --> E1
    S2 --> E1
    S3 --> E1
```

## 节点正文

- `NOD-avalanche`「发现雪坡」：前面的山坡有三十度，坡顶堆着新鲜的雪，看着随时要下来。
- `DMD-avalanche-cross`「怎么过坡」：雪面有一道新裂，风把坡顶的雪吹得沙沙响。慢慢挪、趁一口气冲过去，还是从坡脚绕？
- `NOD-avalanche-far`「到了坡那边」：你回头看，坡顶的雪檐还在，像一排在等你走远的牙齿。坡脚的雪堆里露出一只手，手指还在动。
- `DMD-avalanche-survivor`「救不救」：那人被压在雪下面，只露出一只手和半张脸。徒手挖、用工具挖，还是先看看他的包？
- `NOD-avalanche-thanks`「雪里的人是活的」：你把他拖出来，他咳了半天，从怀里摸出一只急救包和一张被体温焐软的地图残页，塞给你。
- `STL-avalanche-survivor`「他留下的东西」：急救包、地图残页和一只罐头。他没说谢谢，只是指了指坡另一边的路。
- `STL-avalanche-pack`「他的背包」：包里有废铁、罐头和几块布。你没有回头看雪堆里的那只手。
- `STL-avalanche-buried`「被雪埋住」：先是头顶一声闷响，然后世界变成白的。你只记得自己拼命往上游，指甲里全是冰。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-avalanche` | node | 卡面 `EVT-avalanche` | → `DMD-avalanche-cross` |
| `DMD-avalanche-cross` | demand | 临时牌 `ACT-sneak` / `ACT-run` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-rope` | 冲刺 + 绳（`slot0=="ACT-run" && slot1=="ITM-rope"`）→ `NOD-avalanche-far`；慢过 → `NOD-avalanche-far`（bodyTemp -4、satiety -4）；冲刺 · 成功 `w2`（`slot0=="ACT-run" && slot1!="ITM-rope"`）→ `NOD-avalanche-far`（satiety -3）；冲刺 · 雪崩 `w1`（同条件）→ `STL-avalanche-buried`（health -25、bodyTemp -8）；离开 → 结束；兜底 → 结束 |
| `NOD-avalanche-far` | node | 卡面 EVT-avalanche | → `DMD-avalanche-survivor` |
| `DMD-avalanche-survivor` | demand | 临时牌 `ACT-dig` / `ACT-take` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-toolkit` | 徒手挖（`slot0=="ACT-dig" && slot1!="ITM-toolkit"`）→ `NOD-avalanche-thanks`（health -8、bodyTemp -4、spirit +10）；用工具挖（`slot0=="ACT-dig" && slot1=="ITM-toolkit"`）→ `NOD-avalanche-thanks`（satiety -4、spirit +10）；拿走他的包 → `STL-avalanche-pack`（spirit -8）；离开 → 结束；兜底 → 结束 |
| `NOD-avalanche-thanks` | node | 卡面 EVT-avalanche | → `STL-avalanche-survivor` |
| `STL-avalanche-survivor` | settlement | 奖励 `ITM-medkit`、`ITM-map-fragment`、`ITM-canned-food`（0~2） | → 结束 |
| `STL-avalanche-pack` | settlement | 奖励 `ITM-scrap`、`ITM-canned-food`、`ITM-cloth`（0~2） | → 结束 |
| `STL-avalanche-buried` | settlement | 惩罚 `EFT-frostbite`（1~1） | → 结束 |

## 卡牌

事件 `EVT-avalanche`（雪崩坡）｜动作 `ACT-sneak`（轻手轻脚）、`ACT-run`（快跑 / 冲刺）、`ACT-leave`（离开）、`ACT-dig`（挖）、`ACT-take`（拿走 / 收下）｜物品 `ITM-rope`（绳索；手牌）、`ITM-toolkit`（工具包；手牌）、`ITM-medkit`（急救包）、`ITM-map-fragment`（地图残页）、`ITM-canned-food`（罐头）、`ITM-cloth`（破布）、`ITM-scrap`（废铁）｜惩罚 `EFT-frostbite`（冻伤）

## 设计备注

- T2 的新结构是**跨坡后的道德选择**：救人的代价是 health -8 / bodyTemp -4（徒手）或 satiety -4（有工具），换来 spirit +10 和急救包 / 地图残页；拿走背包则拿资源但 spirit -8。
- 工具槽只影响“挖得快不快”，不改变“救不救得出来”：没工具也能救，只是更疼。它不是一个“没工具就死”的门。
- 救人后的奖励是 `ITM-medkit` + `ITM-map-fragment`，这两个都不是食物，偏向“后面可能有用”的长线物品；拿包则是立刻能用的废铁 / 罐头 / 布。
- 雪崩风险仍在前一段：2/3 过、1/3 被埋；救人的分支只在成功过坡后出现，所以这条故事的风险是“先赌命，再赌良心”。

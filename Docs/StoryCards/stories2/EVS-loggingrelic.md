# EVS-loggingrelic 林缘运材遗址

> **复杂度** T1 基础｜**入口** `NOD-loggingrelic-find`｜**基础** 1（提案未平衡值，原样保留）｜**时段** Day 1 / Night 1｜**天气** all 1｜**区域** all 1｜**地图依据** `trace:logging-sled`｜**Vars** 无
>
> 一句话：林缘的原木旁停着旧运材橇，绞盘还绷着半截钢索；看、撬，还是走？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-loggingrelic-find<br/>林缘运材遗址<br/>EVT-loggingrelic"]:::node
    D1{{"DMD-loggingrelic-haul<br/>先动哪里<br/>槽 0 动作 + 槽 1 工具"}}:::demand
    N2["NOD-loggingrelic-sled<br/>橇上的货斗<br/>卡面 EVT-loggingrelic-sled"]:::node
    S1("STL-loggingrelic-salvage<br/>橇上的东西<br/>奖励 0~2"):::settle
    S2("STL-loggingrelic-splinter<br/>钢索抽手<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"检查绞盘 / bodyTemp -2"| N2
    D1 -->|"撬下钢索 + 工具包 / satiety -4"| S1
    D1 -->|"硬撬 · 成功 w2"| S1
    D1 -->|"硬撬 · 抽手 w1"| S2
    D1 -->|"离开"| E1
    N2 --> S1
    S1 --> E1
    S2 --> E1
```

## 节点正文

- `NOD-loggingrelic-find`「林缘运材遗址」：覆雪的原木旁停着旧运材橇，绞盘已经生锈。原木端面上还留着锯口和去年冬天划的编号，橇辕朝来路歪着，像走到一半就停下了。
- `DMD-loggingrelic-haul`「先动哪里」：绞盘上还绷着半截钢索，橇座下面压着一个冻死的货斗。你是先看、先撬，还是走？
- `NOD-loggingrelic-sled`「橇上的货斗」：你蹲下去把橇座上的雪扫开，货斗的盖子冻得死死的，缝里露出一截断锯条和一角布。你把能看见的都看了一遍，没有硬掰。
- `STL-loggingrelic-salvage`「橇上的东西」：一截断锯条、几块废铁、一根还能烧的干木料，还有一只曾经被谁攥得很紧的手套。
- `STL-loggingrelic-splinter`「钢索抽手」：钢索在最后一刻松开，绞盘跟着倒转。你缩手慢了半拍——手套裂开，掌心多了一道口子。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-loggingrelic-find` | node | 卡面 `EVT-loggingrelic`（林缘运材遗址） | → `DMD-loggingrelic-haul` |
| `DMD-loggingrelic-haul` | demand | 临时牌 `ACT-check` / `ACT-pry` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-toolkit` | 检查绞盘（`slot0=="ACT-check"`）→ `NOD-loggingrelic-sled`（bodyTemp -2）；撬下钢索 + 工具包（`slot0=="ACT-pry" && slot1=="ITM-toolkit"`）→ `STL-loggingrelic-salvage`（satiety -4）；硬撬 · 成功 `w2`（`slot0=="ACT-pry" && slot1!="ITM-toolkit"`）→ `STL-loggingrelic-salvage`（health -5）；硬撬 · 抽手 `w1`（同条件）→ `STL-loggingrelic-splinter`（health -15）；离开 → 结束；兜底 → 结束 |
| `NOD-loggingrelic-sled` | node | 卡面 `EVT-loggingrelic-sled`（橇上的货斗） | → `STL-loggingrelic-salvage` |
| `STL-loggingrelic-salvage` | settlement | 奖励 `ITM-scrap`、`ITM-cloth`、`ITM-firewood`（0~2） | → 结束 |
| `STL-loggingrelic-splinter` | settlement | 惩罚 `EFT-wound`（1~1） | → 结束 |

## 卡牌

事件 `EVT-loggingrelic`（林缘运材遗址）、`EVT-loggingrelic-sled`（橇上的货斗）｜动作 `ACT-check`（检查 / 观察 / 探路）、`ACT-pry`（撬）、`ACT-leave`（离开）｜物品 `ITM-scrap`（废铁）、`ITM-cloth`（破布）、`ITM-firewood`（干柴捆）、`ITM-toolkit`（工具包；手牌判定）｜惩罚 `EFT-wound`（伤口）

## 设计备注

- 保留项：ID `EVS-loggingrelic`、中文名、入口 `NOD-loggingrelic-find`、地图依据 `trace:logging-sled`、提案描述「覆雪的原木旁停着旧运材橇，绞盘已经生锈。」、权重（基础 1、昼夜 1/1、天气 all 1、区域 all 1）全部原样保留，未重新平衡。
- T1 只做一次决断：看、撬、走。三条路都在同一个场景里解决，不换地点、不加第二个买卖口，符合 4–5 模块的上限。
- 内部 NOD `NOD-loggingrelic-sled` 的作用是把「看」这条线落成一次真实的现场阅读：断锯条、冻死的货斗、攥紧的手套。它不提供新的选项，只通向同一个结算，代价是体温而不是血——看清了再拿，和硬掰，是两种不同的账单。
- 风险不用随机数，用同条件两条出口：`ACT-pry` 且没带 `ITM-toolkit` 时 `w2` 成功、`w1` 抽手。工具包不是唯一解（硬撬也能成），所以不存在「必带工具才能过」；它只是把 2/3 的赌注换成一次确定的消耗。
- 结算奖励只给现场真实存在的东西：断锯条/废铁、破布、能烧的干木料。没有凭空出现的补给，也不给地图或钥匙类线索。
- 不写时间推进：整条线没有过夜、歇脚、等待类动作，也没有时间流逝的结算。
- 现场不出现人、不解释这些运材工为什么停下；「物是人非」由编号、锯口、手套暗示，不写成背景故事。
- 入口卡 `EVT-loggingrelic` 是原提案已有的待做卡；内部节点卡 `EVT-loggingrelic-sled` 是新缺口，当前都不存在，不要当成已落库卡面。
- 昼夜权重都是 1：本遗址没有夜间专属内容，夜里看得见生锈的绞盘，但看不清钢索的松紧，感受差异交给卡面文字而不是数值。

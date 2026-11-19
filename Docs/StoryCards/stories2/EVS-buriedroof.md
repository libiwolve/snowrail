# EVS-buriedroof 雪下的屋顶

> **复杂度** T1 基础｜**入口** `NOD-buriedroof-find`｜**基础** 1（未平衡提案值）｜**时段** Day 1 / Night 1（未平衡）｜**天气** all 1（未平衡）｜**区域** all 1（未平衡）｜**地图依据** `trace:snow-buried-house`｜**Vars** 无
>
> 一句话：坡脚雪堆里露出旧屋顶、烟囱与一截门框，挖到门前，还是掰开塌掉的半边屋面？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-buriedroof-find<br/>雪下的屋顶<br/>EVT-buriedroof"]:::node
    D1{{"DMD-buriedroof-approach<br/>挖门还是掰屋面<br/>临时牌 ×3"}}:::demand
    N2["NOD-buriedroof-inside<br/>门后的屋子<br/>卡面 EVT-buriedroof-inside"]:::node
    S1("STL-buriedroof-cache<br/>摸到的东西<br/>奖励 0~2"):::settle
    S2("STL-buriedroof-collapse<br/>铁皮和雪一起塌<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"挖开门前的雪 / satiety -3, bodyTemp -2"| N2
    D1 -->|"掰铁皮 · 成功 w2 / health -5"| N2
    D1 -->|"掰铁皮 · 塌下来 w1"| S2
    D1 -->|"离开"| E1
    N2 --> S1
    S1 --> E1
    S2 --> E1
```

## 节点正文

- `NOD-buriedroof-find`「雪下的屋顶」：坡脚雪堆里露出旧屋顶、烟囱与一截门框。雪把侧墙埋到屋檐，只剩烟囱口和半截门框还认得出这曾是间屋子；门前的雪冻得发亮，屋顶却是斜的。
- `DMD-buriedroof-approach`「挖门还是掰屋面」：门前的雪堆到膝盖以上，一脚踩下去只陷一个指节。屋顶有一半边是塌的，铁皮翘在外面，用手就能掰动。你是挖到门口，还是从塌的那边掰开进去？
- `NOD-buriedroof-inside`「门后的屋子」：屋里比外面静，也比外面黑。雪从屋面缺口落进来一小堆，桌子还在原位，上面结着一层霜；靠墙的柜子没有倒，门后面堆着拆下来的铁皮和几根弯钉。
- `STL-buriedroof-cache`「摸到的东西」：柜子最下层有几只罐头，一件还完整的厚外套，一卷没冻透的布；你把它们从柜底抽出来，抖掉上面的霜。
- `STL-buriedroof-collapse`「铁皮和雪一起塌」：你掰第二下，屋面剩下的半边整片滑下来。雪跟着灌进领口，膝盖先着地，铁皮边缘在手臂上划开一道。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-buriedroof-find` | node | 卡面 `EVT-buriedroof` | → `DMD-buriedroof-approach` |
| `DMD-buriedroof-approach` | demand | 临时牌 `ACT-dig` / `ACT-pry` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 挖开门前的雪 → `NOD-buriedroof-inside`（satiety -3、bodyTemp -2）；掰铁皮 · 成功 `w2`（`slot0=="ACT-pry"`）→ `NOD-buriedroof-inside`（health -5）；掰铁皮 · 塌下来 `w1`（同条件）→ `STL-buriedroof-collapse`（health -15、bodyTemp -4）；离开 → 结束；兜底 → 结束 |
| `NOD-buriedroof-inside` | node | 卡面 `EVT-buriedroof-inside` | → `STL-buriedroof-cache` |
| `STL-buriedroof-cache` | settlement | 奖励 `ITM-canned-food`、`ITM-cloth`、`ITM-warmcoat`、`ITM-scrap`（0~2） | → 结束 |
| `STL-buriedroof-collapse` | settlement | 惩罚 `EFT-wound`（1~1） | → 结束 |

## 卡牌

事件 `EVT-buriedroof`（雪下的屋顶）、`EVT-buriedroof-inside`（门后的屋子）｜动作 `ACT-dig`（挖）、`ACT-pry`（撬）、`ACT-leave`（离开）｜物品 `ITM-canned-food`（罐头）、`ITM-cloth`（破布）、`ITM-warmcoat`（御寒衣物）、`ITM-scrap`（废铁）｜惩罚 `EFT-wound`（伤口）

## 设计备注

- 这是 T1 单决策事件：入口、一次处置、一个内部节点、两个结算。没有第二层选择，也没有 `story.*` 状态，所以头部 Vars 为空。
- 原提案全部保留：ID `EVS-buriedroof`、入口 `NOD-buriedroof-find`、入口卡 `EVT-buriedroof`、卡面标题「雪下的屋顶」、卡面描述「坡脚雪堆里露出旧屋顶、烟囱与一截门框。」、地图依据 `trace:snow-buried-house`，以及未平衡权重（基础 1 / Day 1 · Night 1 / 天气 all 1 / 区域 all 1）。本轮不重平衡。
- 内部 NOD `NOD-buriedroof-inside` 的卡 `EVT-buriedroof-inside` 目前不存在，是待补卡；没有复用入口卡，也不假装它已产出。
- 现场两份外观都能进这个事件：屋脊尚存的一份走"挖到门前"，半边塌顶的一份走"掰开翘起的铁皮"。事件不写屋里有人，也不写烟或灯——雪埋屋只是过去活动的遗留。
- 风险只有一条，用同条件 `w2/w1`：`slot0=="ACT-pry"` 时 2/3 进得去（health -5），1/3 屋面整片滑落（health -15、bodyTemp -4、`EFT-wound`）。不用随机数，也不做"必须带工具"的强制槽。
- 挖门是稳妥路线，但要付 satiety -3、bodyTemp -2；两条进法都在出口 `onTake` 上付代价，进入 `NOD-buriedroof-inside` 时玩家已经付过。
- 事件内不推进时间；也不在屋里再开一轮翻找 demand，因为沙盘侧没有可进入的室内场景，叙事上的"屋里"只用来交代这些物品是从哪来的。
- 奖励 0~2 只是"从柜底和门后能摸到多少"的范围；`ITM-warmcoat` 是这间屋子最后留下的衣物，不暗示这里能补给。可见雪埋屋全图仅 6 处，权重仍按提案的 1 占位。

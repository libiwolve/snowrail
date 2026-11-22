# 05 · EVS-grave 墓地

> **复杂度** T1 基础｜**入口** `NOD-grave`（原表 `grave01`）｜**基础** 0.5｜**时段** Day 1 / Night 1｜**天气** Clear 1.0 / Snow 0.8 / Blizzard 0.4｜**区域** Wilderness 1.0｜**Vars** 无
>
> 一句话：七块木牌，读、修，还是挖？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-grave<br/>发现墓地<br/>EVT-grave"]:::node
    D1{{"DMD-grave-respond<br/>读、修还是挖<br/>临时牌 ×4"}}:::demand
    N2["NOD-grave-names<br/>读名字<br/>卡面 EVT-grave"]:::node
    N3["NOD-grave-repaired<br/>扶正木牌<br/>卡面 EVT-grave"]:::node
    S1("STL-grave-goods<br/>墓里的东西<br/>奖励 0~2"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"读名字 / spirit +4"| N2
    D1 -->|"扶正木牌 / bodyTemp -3, spirit +8"| N3
    D1 -->|"挖开 / spirit -12, bodyTemp -2"| S1
    D1 -->|"离开"| E1
    N2 --> E1
    N3 --> E1
    S1 --> E1
```

## 节点正文

- `NOD-grave`「发现墓地」：七块木牌歪在雪里，有的刻着名字和日期，最新一块是去年冬天。
- `DMD-grave-respond`「读、修还是挖」：风把雪吹进字缝里。你可以读一遍、把牌子扶正，或者看看下面埋了什么。
- `NOD-grave-names`「读名字」：你蹲下来，一个一个把雪从刻痕里抠出来。有两个姓是一样的，日期只差三天。
- `NOD-grave-repaired`「扶正木牌」：你把七块牌子重新插进冻土，手冻得握不住刀，但每一块都朝着同一个方向。
- `STL-grave-goods`「墓里的东西」：木牌下面压着一只铁盒，里面有一张地图残页、一块铭牌和几块废铁。你没有回头看那些名字。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-grave` | node | 卡面 `EVT-grave` | → `DMD-grave-respond` |
| `DMD-grave-respond` | demand | 临时牌 `ACT-read` / `ACT-repair` / `ACT-dig` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 读名字 → `NOD-grave-names`（spirit +4）；扶正 → `NOD-grave-repaired`（bodyTemp -3、spirit +8）；挖开 → `STL-grave-goods`（spirit -12、bodyTemp -2）；离开 → 结束；兜底 → 结束 |
| `NOD-grave-names` | node | 卡面 EVT-grave | → 结束 |
| `NOD-grave-repaired` | node | 卡面 EVT-grave | → 结束 |
| `STL-grave-goods` | settlement | 奖励 `ITM-map-fragment`、`ITM-nameplate`、`ITM-scrap`（0~2） | → 结束 |

## 卡牌

事件 `EVT-grave`（墓地）｜动作 `ACT-read`（读）、`ACT-repair`（扶正 / 修）、`ACT-dig`（挖）、`ACT-leave`（离开）｜物品 `ITM-map-fragment`（地图残页）、`ITM-nameplate`（铭牌）、`ITM-scrap`（废铁）｜惩罚 —

## 设计备注

- 三个「回应」里有两个不产出任何卡牌：读名字 +4 精神，修木牌 +8 精神但掉 3 体温。它是一条精神恢复线，不是资源线。
- 挖墓给地图残页 / 铭牌 / 废铁，但精神 -12，比冻死旅人的 -8 更重——因为这里埋的是有名字的人。
- 铭牌和地图残页暂时只是物品，后续可以接「路线信息 / 聚落线索」，本设计不假装它们已经有用。
- 七块木牌、最新一块是去年冬天：这个细节保留在正文里，不写成变量；它不影响机制，只影响玩家读到的东西。

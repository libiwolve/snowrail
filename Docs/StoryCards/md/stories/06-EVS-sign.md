# 06 · EVS-sign 旧世界路牌

> **复杂度** T1 基础｜**入口** `NOD-sign`（原表 `sign01`）｜**基础** 0.8｜**时段** Day 1 / Night 0.7｜**天气** Clear 1.3 / Snow 0.7 / Blizzard 0.2｜**区域** Wilderness 1.0｜**Vars** 无
>
> 一句话：只剩一半的路牌，读它还是拆它？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-sign<br/>发现路牌<br/>EVT-sign"]:::node
    D1{{"DMD-sign-respond<br/>读还是拆<br/>临时牌 ×3"}}:::demand
    N2["NOD-sign-read<br/>读路牌<br/>卡面 EVT-sign"]:::node
    S1("STL-sign-plate<br/>拆下铁皮<br/>奖励 0~2"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"读路牌 / spirit +3"| N2
    D1 -->|"拆牌子 / bodyTemp -1"| S1
    D1 -->|"离开"| E1
    N2 --> E1
    S1 --> E1
```

## 节点正文

- `NOD-sign`「发现路牌」：一根歪掉的金属杆，牌子只剩一半，还能认出「前方 3km 温泉度假区」。
- `DMD-sign-respond`「读还是拆」：字被雪磨得发白。你可以把方向记下来，也可以把剩下的铁皮拧下来。
- `NOD-sign-read`「读路牌」：你顺着箭头看了一眼东北方向。那边只有雪和更远的山，但「3km」这几个字让人心里有点暖。
- `STL-sign-plate`「拆下铁皮」：螺栓冻死了，你用刀背敲了半天才拧下一块。铁皮边缘割破了手套。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-sign` | node | 卡面 `EVT-sign` | → `DMD-sign-respond` |
| `DMD-sign-respond` | demand | 临时牌 `ACT-read` / `ACT-pry` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 读路牌 → `NOD-sign-read`（spirit +3）；拆牌子 → `STL-sign-plate`（bodyTemp -1）；离开 → 结束；兜底 → 结束 |
| `NOD-sign-read` | node | 卡面 EVT-sign | → 结束 |
| `STL-sign-plate` | settlement | 奖励 `ITM-scrap` ×2（0~2） | → 结束 |

## 卡牌

事件 `EVT-sign`（旧世界路牌）｜动作 `ACT-read`（读）、`ACT-pry`（撬）、`ACT-leave`（离开）｜物品 `ITM-scrap`（废铁）｜惩罚 —

## 设计备注

- 这是一条很轻的故事：不产食物、不产装备，只有一个方向和一个念想。它负责让荒野「有旧世界的痕迹」，不负责给资源。
- 「温泉度假区」是给 `EVS-springcamp` 留的叙事钩子。本设计**不**让路牌真的改地图或解锁地点；要做导航，得另接 `g.region` / 地图数据。
- 拆牌子给两块废铁，代价只有 1 点体温。它是最稳的「不空手」选项，适合低风险玩家。
- 权重偏晴天（1.3）：雪把字糊住时，这条故事出现得少。

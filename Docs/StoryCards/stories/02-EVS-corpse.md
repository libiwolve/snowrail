# 02 · EVS-corpse 冻死的旅人

> **复杂度** T1 基础｜**入口** `NOD-corpse`（原表 `corpse01`）｜**基础** 0.7｜**时段** Day 0.5 / Night 1.4｜**天气** Clear 1.2 / Snow 0.9 / Blizzard 0.4｜**区域** Wilderness 1.0｜**Vars** 无
>
> 一句话：冻成冰雕的一家人，拿走还是掩埋？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-corpse<br/>发现旅人<br/>EVT-corpse"]:::node
    D1{{"DMD-corpse-respond<br/>怎么回应<br/>临时牌 ×3"}}:::demand
    S1("STL-corpse-take<br/>拿走遗物<br/>奖励 0~2"):::settle
    N2["NOD-corpse-bury<br/>堆个记号<br/>卡面 EVT-corpse"]:::node
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"搜身 / spirit -8"| S1
    D1 -->|"掩埋 / bodyTemp -3, spirit +10"| N2
    D1 -->|"离开"| E1
    S1 --> E1
    N2 --> E1
```

## 节点正文

- `NOD-corpse`「发现旅人」：三个人靠在一块大石头背风的一侧抱在一起，已经冻成了冰雕，大人把小孩护在中间。
- `DMD-corpse-respond`「怎么回应」：他们的包袱还在，手已经和衣服冻在一起。你蹲下去，还是找石头？
- `STL-corpse-take`「拿走遗物」：罐头、一件还完整的厚外套、几块布。你尽量不碰他们的脸，但手还是抖。
- `NOD-corpse-bury`「堆个记号」：雪下面是冻土，挖不动。你只能用石头和碎木堆一个矮堆，把他们的脸盖住。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-corpse` | node | 卡面 `EVT-corpse` | → `DMD-corpse-respond` |
| `DMD-corpse-respond` | demand | 临时牌 `ACT-search` / `ACT-bury` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 搜身 → `STL-corpse-take`（spirit -8）；掩埋 → `NOD-corpse-bury`（bodyTemp -3、spirit +10）；离开 → 结束；兜底 → 结束 |
| `STL-corpse-take` | settlement | 奖励 `ITM-canned-food`、`ITM-warmcoat`、`ITM-cloth`（0~2） | → 结束 |
| `NOD-corpse-bury` | node | 卡面 EVT-corpse | → 结束 |

## 卡牌

事件 `EVT-corpse`（冻死的旅人）｜动作 `ACT-search`（翻找 / 搜索）、`ACT-bury`（掩埋）、`ACT-leave`（离开）｜物品 `ITM-canned-food`（罐头）、`ITM-warmcoat`（御寒衣物）、`ITM-cloth`（破布）｜惩罚 —

## 设计备注

- 这是纯道德抉择，没有随机失败：拿东西一定拿得到，但精神 -8；掩埋一定不拿东西，但体温 -3、精神 +10。
- 选择用 `char.spirit` 而不是惩罚牌来结算，是因为「你做了什么」比「你拿到什么坏牌」更贴近这个场景。
- 掩埋要徒手在雪里搬石头，体温代价写在出口 `onTake`，进入 `NOD-corpse-bury` 时玩家已经付过了。
- 夜晚权重 1.4：在夜里更容易撞见，也更容易做错决定；白天权重 0.5，白天看得太清楚，反而少一点。

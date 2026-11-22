# 07 · EVS-camp 废弃营地

> **复杂度** T1 基础｜**入口** `NOD-camp`（原表 `camp01`）｜**基础** 1｜**时段** Day 1 / Night 0.9｜**天气** Clear 1.0 / Snow 0.9 / Blizzard 0.4｜**区域** Wilderness 1.0｜**Vars** 无
>
> 一句话：塌帐篷和冻锅，搜刮还是歇脚？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-camp<br/>发现营地<br/>EVT-camp"]:::node
    D1{{"DMD-camp-respond<br/>搜刮还是歇脚<br/>临时牌 ×3"}}:::demand
    N2["NOD-camp-rest<br/>生火歇脚<br/>卡面 EVT-camp"]:::node
    S1("STL-camp-loot<br/>营地物资<br/>奖励 0~2"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"搜刮"| S1
    D1 -->|"歇脚 / satiety -6, hydration -6"| N2
    D1 -->|"离开"| E1
    N2 --> E1
    S1 --> E1
```

## 节点正文

- `NOD-camp`「发现营地」：帐篷塌了一半，锅还架在石头上，里面冻着一层冰。
- `DMD-camp-respond`「搜刮还是歇脚」：帐篷布还能挡一点风，锅底还剩几根没烧完的柴。你是翻东西，还是坐下来把火重新点着？
- `NOD-camp-rest`「生火歇脚」：你把锅里的冰敲出来，化了一锅水，就着剩下的干粮吃了几口。风还在，但背风的一面是暖的。
- `STL-camp-loot`「营地物资」：你在帐篷夹层里摸出几块布、一只没开的罐头和一把柴；锅太重，带不走。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-camp` | node | 卡面 `EVT-camp` | → `DMD-camp-respond` |
| `DMD-camp-respond` | demand | 临时牌 `ACT-search` / `ACT-rest` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 搜刮 → `STL-camp-loot`；歇脚 → `NOD-camp-rest`（satiety -6、hydration -6）；离开 → 结束；兜底 → 结束 |
| `NOD-camp-rest` | node | 卡面 EVT-camp；进入时 bodyTemp +5、spirit +5；若手上有 `ITM-firewood` 再 +4 bodyTemp | → 结束 |
| `STL-camp-loot` | settlement | 奖励 `ITM-cloth`、`ITM-canned-food`、`ITM-firewood`（0~2） | → 结束 |

## 卡牌

事件 `EVT-camp`（废弃营地）｜动作 `ACT-search`（翻找 / 搜索）、`ACT-rest`（歇脚 / 过夜）、`ACT-leave`（离开）｜物品 `ITM-cloth`（破布）、`ITM-canned-food`（罐头）、`ITM-firewood`（干柴捆）｜惩罚 —

## 设计备注

- 歇脚是恢复线：+5 体温、+5 精神，代价是 6 饱食 / 6 水分（你坐下来吃了东西、化了雪水）。
- 如果手上有 `ITM-firewood`，额外 +4 体温。这是 `g.hand` 在 **effect 的 `when`** 里的用法，不需要额外槽位；没柴也能歇，只是没那么暖。
- 搜刮是资源线：布、罐头、柴。它不消耗体温，因为翻帐篷是短动作；代价是「你没把火生起来」。
- 白天权重 1、晚上 0.9：夜里在废弃营地生火更诱人，但火光也更显眼——这一点留给以后的夜间事件系统，本设计不额外加机制。

# 04 · EVS-tracks 雪地脚印

> **复杂度** T1 基础｜**入口** `NOD-tracks`（原表 `tracks01`）｜**基础** 1.5｜**时段** Day 1.2 / Night 0.4｜**天气** Clear 1.6 / Snow 0.5 / Blizzard 0.1｜**区域** Wilderness 1.0｜**Vars** 无
>
> 一句话：半填平的脚印，快追还是慢跟？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-tracks<br/>发现脚印<br/>EVT-tracks"]:::node
    D1{{"DMD-tracks-follow<br/>快追还是慢跟<br/>临时牌 ×3"}}:::demand
    S1("STL-tracks-full<br/>雪橇里的东西<br/>奖励 0~2"):::settle
    S2("STL-tracks-partial<br/>只捡到表面<br/>奖励 0~1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"快追 / satiety -6, bodyTemp -2"| S1
    D1 -->|"慢跟 / bodyTemp -1"| S2
    D1 -->|"返回"| E1
    S1 --> E1
    S2 --> E1
```

## 节点正文

- `NOD-tracks`「发现脚印」：一串脚印从林子那边过来往东北去了，雪已经填平了一半，看深度是昨天的。
- `DMD-tracks-follow`「快追还是慢跟」：再下一场雪就什么都没了。你是加快脚步追上去，还是照着痕迹慢慢走？
- `STL-tracks-full`「雪橇里的东西」：脚印尽头是一架半埋的货橇，帆布下面压着废铁、罐头和一卷绳子。
- `STL-tracks-partial`「只捡到表面」：你走到时雪已经又厚了一层，只从帆布边缘摸出一只罐头和几块布。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-tracks` | node | 卡面 `EVT-tracks` | → `DMD-tracks-follow` |
| `DMD-tracks-follow` | demand | 临时牌 `ACT-chase` / `ACT-follow` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 快追 → `STL-tracks-full`（satiety -6、bodyTemp -2）；慢跟 → `STL-tracks-partial`（bodyTemp -1）；返回 → 结束；兜底 → 结束 |
| `STL-tracks-full` | settlement | 奖励 `ITM-scrap`、`ITM-canned-food`、`ITM-rope`（0~2） | → 结束 |
| `STL-tracks-partial` | settlement | 奖励 `ITM-canned-food`、`ITM-cloth`（0~1） | → 结束 |

## 卡牌

事件 `EVT-tracks`（雪地脚印）｜动作 `ACT-chase`（快追）、`ACT-follow`（慢跟）、`ACT-leave`（离开）｜物品 `ITM-scrap`（废铁）、`ITM-canned-food`（罐头）、`ITM-rope`（绳索）、`ITM-cloth`（破布）｜惩罚 —

## 设计备注

- 快追 = 更好的奖励 + 6 饱食 / 2 体温；慢跟 = 少拿一点 + 只掉 1 体温。这是「时间换体力」的直白选择。
- 天气权重把这条故事压在晴天（Clear 1.6），暴风雪里几乎不会出现（0.1）：脚印在雪里留不住，符合直觉。
- 没有随机失败：追上去不会遇袭。它是一条「收获线」，不是「风险线」。

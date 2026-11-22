# 13 · EVS-springcamp 温泉营地

> **复杂度** T1 基础｜**入口** `NOD-springcamp`（原表 `springcamp01`）｜**基础** 0.6｜**时段** Day 1 / Night 1.3｜**天气** Clear 1.0 / Snow 1.0 / Blizzard 0.3｜**区域** Geothermal 1.0｜**Vars** 无
>
> 一句话：温泉边的火塘，泡、过夜，还是搜？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-springcamp<br/>发现温泉营地<br/>EVT-springcamp"]:::node
    D1{{"DMD-springcamp-respond<br/>泡、过夜还是搜<br/>临时牌 ×4"}}:::demand
    N2["NOD-springcamp-soak<br/>泡温泉<br/>卡面 EVT-springcamp"]:::node
    N3["NOD-springcamp-night<br/>火塘边过夜<br/>卡面 EVT-springcamp"]:::node
    S1("STL-springcamp-loot<br/>营地物资<br/>奖励 0~2"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"泡温泉 / satiety -6, hydration -4"| N2
    D1 -->|"火塘边过夜 / satiety -12, hydration -10"| N3
    D1 -->|"搜营地"| S1
    D1 -->|"离开"| E1
    N2 --> E1
    N3 --> E1
    S1 --> E1
```

## 节点正文

- `NOD-springcamp`「发现温泉营地」：温泉边上有一圈石头围的火塘，几根削尖的木头插在雪里，像是有人在这儿守过夜。
- `DMD-springcamp-respond`「泡、过夜还是搜」：水汽把周围的雪化出一圈黑土，火塘里还有没烧尽的柴。你是下水、在火塘边睡一觉，还是翻他们留下的东西？
- `NOD-springcamp-soak`「泡温泉」：你把外套挂在石头上，水没过胸口，冷和热在皮肤上打架。十分钟后，手指才重新听使唤。
- `NOD-springcamp-night`「火塘边过夜」：你把火重新点起来，靠着石头睡了一会儿。醒来时火快灭了，但骨头里的寒气散了大半。
- `STL-springcamp-loot`「营地物资」：你在削尖的木头下面找到几块布、一把柴和一只罐头；火塘边还有几根没烧完的柴。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-springcamp` | node | 卡面 `EVT-springcamp` | → `DMD-springcamp-respond` |
| `DMD-springcamp-respond` | demand | 临时牌 `ACT-soak` / `ACT-rest` / `ACT-search` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 泡温泉 → `NOD-springcamp-soak`（satiety -6、hydration -4）；过夜 → `NOD-springcamp-night`（satiety -12、hydration -10）；搜营地 → `STL-springcamp-loot`；离开 → 结束；兜底 → 结束 |
| `NOD-springcamp-soak` | node | 卡面 EVT-springcamp；进入时 bodyTemp +10、spirit +8；若夜间（`g.hour >= 18` 或 `g.hour < 6`）再 +4 spirit | → 结束 |
| `NOD-springcamp-night` | node | 卡面 EVT-springcamp；进入时 bodyTemp +12、spirit +6 | → 结束 |
| `STL-springcamp-loot` | settlement | 奖励 `ITM-cloth`、`ITM-firewood`、`ITM-canned-food`（0~2） | → 结束 |

## 卡牌

事件 `EVT-springcamp`（温泉营地）｜动作 `ACT-soak`（泡）、`ACT-rest`（歇脚 / 过夜）、`ACT-search`（翻找 / 搜索）、`ACT-leave`（离开）｜物品 `ITM-cloth`（破布）、`ITM-firewood`（干柴捆）、`ITM-canned-food`（罐头）｜惩罚 —

## 设计备注

- 三个「留下」选项对应三种恢复强度：泡温泉（+10 体温，6 饱食 / 4 水分）、过夜（+12 体温，12 饱食 / 10 水分）、搜营地（拿资源，不恢复）。
- 夜里泡温泉额外 +4 精神：这是 `g.hour` 在 effect `when` 里的用法，不新增变量。夜里的温泉比白天更像一个「可以停一下」的地方。
- 过夜的饱食 / 水分代价很重，适合在资源充足时换一次深度恢复；它不是无脑最优。
- 区域权重只写 Geothermal 1.0：温泉营地不该出现在荒野或矿区。其它区域用默认值 1 会稀释这个限制——如果要做硬限制，把默认区域写成 0，只留 Geothermal。

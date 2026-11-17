# 16 · EVS-trackbreak 断轨

> **复杂度** T1 基础｜**入口** `NOD-trackbreak`（原表 `trk01`）｜**基础** 1.2｜**时段** Day 1 / Night 1.6｜**天气** Clear 0.9 / Snow 1.4 / Blizzard 1.7｜**区域** Wilderness 1.0｜**Vars** 无
>
> 一句话：被整段拆走的轨道，查还是追？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-trackbreak<br/>发现断轨<br/>EVT-trackbreak"]:::node
    D1{{"DMD-trackbreak-investigate<br/>查还是追<br/>临时牌 ×3"}}:::demand
    S1("STL-trackbreak-spike<br/>断口处的道钉<br/>奖励 1"):::settle
    S2("STL-trackbreak-cache<br/>沿轨的藏匿点<br/>奖励 0~2"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"检查断口 / spirit +3"| S1
    D1 -->|"沿轨搜寻 / satiety -5, bodyTemp -2"| S2
    D1 -->|"离开"| E1
    S1 --> E1
    S2 --> E1
```

## 节点正文

- `NOD-trackbreak`「发现断轨」：前面三十米轨道没了。不是断了，是被人整段拆走了，雪下面只剩两排钉孔。
- `DMD-trackbreak-investigate`「查还是追」：钉孔还很新，雪没来得及填满。你是蹲下来看断口，还是顺着拖痕往林子里追？
- `STL-trackbreak-spike`「断口处的道钉」：你从冻土里拔出一根还剩半截的道钉，螺纹上全是新刮痕。
- `STL-trackbreak-cache`「沿轨的藏匿点」：拖痕尽头是一处用雪和树枝盖住的窝棚，里面堆着拆下来的轨枕、工具和几根道钉。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-trackbreak` | node | 卡面 `EVT-trackbreak` | → `DMD-trackbreak-investigate` |
| `DMD-trackbreak-investigate` | demand | 临时牌 `ACT-check` / `ACT-follow` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 检查断口 → `STL-trackbreak-spike`（spirit +3）；沿轨搜寻 → `STL-trackbreak-cache`（satiety -5、bodyTemp -2）；离开 → 结束；兜底 → 结束 |
| `STL-trackbreak-spike` | settlement | 奖励 `ITM-spike`（1~1） | → 结束 |
| `STL-trackbreak-cache` | settlement | 奖励 `ITM-scrap`、`ITM-toolkit`、`ITM-spike`（0~2） | → 结束 |

## 卡牌

事件 `EVT-trackbreak`（断轨）｜动作 `ACT-check`（检查 / 观察 / 探路）、`ACT-follow`（慢跟）、`ACT-leave`（离开）｜物品 `ITM-spike`（道钉）、`ITM-scrap`（废铁）、`ITM-toolkit`（工具包）｜惩罚 —

## 设计备注

- 检查断口是「读线索」：只给一根道钉 + 3 精神，但不用走远、不掉体温。它适合不想追的人。
- 沿轨搜寻是「追赃」：给废铁 / 工具 / 道钉，但要离开轨道走一段，掉 5 饱食 / 2 体温。
- 天气权重偏雪天（Snow 1.4、Blizzard 1.7）：雪把轨道埋住，列车不得不慢下来，玩家才有机会发现断口。
- 这是一条「人祸」故事：没有怪物，没有冰冻，只有被拆走的轨和被藏起来的工具。叙事上不要写成天灾。

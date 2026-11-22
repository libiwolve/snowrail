# 17 · EVS-tunnelcave 隧道塌方

> **复杂度** T2 进阶｜**入口** `NOD-tunnelcave`（原表 `tnc01`）｜**基础** 0.9｜**时段** Day 1 / Night 1.1｜**天气** Clear 1.0 / Snow 0.9 / Blizzard 1.2｜**区域** Wilderness 1.0｜**Vars** 无
>
> 一句话：碎石堵住的洞口，挖、钻，还是绕？钻过去之后，维护间的柜子还锁着。

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-tunnelcave<br/>发现塌方<br/>EVT-tunnelcave"]:::node
    D1{{"DMD-tunnelcave-clear<br/>挖、钻还是绕<br/>槽 0 动作 + 槽 1 工具"}}:::demand
    N2["NOD-tunnelcave-through<br/>隧道另一侧<br/>卡面 EVT-tunnelcave"]:::node
    D2{{"DMD-tunnelcave-room<br/>维护间里拿什么<br/>临时牌 ×3"}}:::demand
    S1("STL-tunnelcave-cache<br/>架上的东西<br/>奖励 0~2"):::settle
    S2("STL-tunnelcave-locker<br/>工具柜<br/>奖励 0~2"):::settle
    S3("STL-tunnelcave-stuck<br/>卡住 / 划伤<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"用工具挖（有 ITM-toolkit）"| N2
    D1 -->|"徒手挖 / satiety -10, bodyTemp -3"| N2
    D1 -->|"钻缝 · 成功 w2 / health -5, bodyTemp -2"| N2
    D1 -->|"钻缝 · 卡住 w1"| S3
    D1 -->|"绕行 / bodyTemp -4, satiety -6"| E1
    D1 -->|"离开"| E1
    N2 --> D2
    D2 -->|"拿架上的"| S1
    D2 -->|"撬工具柜 · 成功 w2"| S2
    D2 -->|"撬工具柜 · 划伤 w1 / health -8"| S1
    D2 -->|"退出去"| E1
    S1 --> E1
    S2 --> E1
    S3 --> E1
```

## 节点正文

- `NOD-tunnelcave`「发现塌方」：洞口被碎石堵了大半，缝隙里透出一点风，说明里面还有路。
- `DMD-tunnelcave-clear`「挖、钻还是绕」：碎石之间有道能侧身过去的缝。你是用工具挖开、徒手扒，还是从山那边绕？
- `NOD-tunnelcave-through`「隧道另一侧」：你从碎石堆里钻出来，隧道另一侧的灯还亮着一盏，维护间的门半开着。架子上放着东西，墙角有一只上锁的工具柜。
- `DMD-tunnelcave-room`「维护间里拿什么」：架子上有提灯和燃料，工具柜的锁已经锈死。你是拿架上的、撬柜子，还是趁手还没冻僵退出去？
- `STL-tunnelcave-cache`「架上的东西」：一只提灯、半桶燃料和几块废铁，像是塌方前有人刚放下。
- `STL-tunnelcave-locker`「工具柜」：柜子里有一套还能用的工具、一只急救包、半桶燃料和几块废铁。
- `STL-tunnelcave-stuck`「卡住 / 划伤」：你的肩膀卡在两块石头之间，或者手被柜门上的铁皮划开。你花了很久才把自己弄出来。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-tunnelcave` | node | 卡面 `EVT-tunnelcave` | → `DMD-tunnelcave-clear` |
| `DMD-tunnelcave-clear` | demand | 临时牌 `ACT-dig` / `ACT-squeeze` / `ACT-detour` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-toolkit` | 用工具挖（`slot0=="ACT-dig" && slot1=="ITM-toolkit"`）→ `NOD-tunnelcave-through`（satiety -4）；徒手挖（`slot0=="ACT-dig" && slot1!="ITM-toolkit"`）→ `NOD-tunnelcave-through`（satiety -10、bodyTemp -3）；钻缝 · 成功 `w2` → `NOD-tunnelcave-through`（health -5、bodyTemp -2）；钻缝 · 卡住 `w1` → `STL-tunnelcave-stuck`（health -15、bodyTemp -3）；绕行 → 结束（bodyTemp -4、satiety -6）；离开 → 结束；兜底 → 结束 |
| `NOD-tunnelcave-through` | node | 卡面 EVT-tunnelcave | → `DMD-tunnelcave-room` |
| `DMD-tunnelcave-room` | demand | 临时牌 `ACT-take` / `ACT-pry` / `ACT-back`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 拿架上的 → `STL-tunnelcave-cache`；撬工具柜 · 成功 `w2` → `STL-tunnelcave-locker`；撬工具柜 · 划伤 `w1` → `STL-tunnelcave-cache`（health -8）；退出去 → 结束；兜底 → 结束 |
| `STL-tunnelcave-cache` | settlement | 奖励 `ITM-lantern`、`ITM-fuel`、`ITM-scrap`（0~2） | → 结束 |
| `STL-tunnelcave-locker` | settlement | 奖励 `ITM-toolkit`、`ITM-medkit`、`ITM-fuel`、`ITM-scrap`（0~2） | → 结束 |
| `STL-tunnelcave-stuck` | settlement | 惩罚 `EFT-wound`（1~1） | → 结束 |

## 卡牌

事件 `EVT-tunnelcave`（隧道塌方）｜动作 `ACT-dig`（挖）、`ACT-squeeze`（钻缝）、`ACT-detour`（绕行）、`ACT-leave`（离开）、`ACT-take`（拿走 / 收下）、`ACT-pry`（撬）、`ACT-back`（退回）｜物品 `ITM-toolkit`（工具包；手牌）、`ITM-lantern`（提灯）、`ITM-medkit`（急救包）、`ITM-fuel`（燃料）、`ITM-scrap`（废铁）｜惩罚 `EFT-wound`（伤口）

## 设计备注

- T2 的新结构是**第二段搜刮**：第一段决定“怎么进来”，第二段决定“拿稳的还是撬锁的”。工具柜的成功是 2/3，失败不是空手，而是“只拿到架上的 + health -8”。
- 工具槽在第一段是“挖得快”，在第二段不是必需的；撬柜子只看运气，不看工具。这样同一个物品不会变成两段的万能钥匙。
- 绕行仍然不产出任何东西，但比离开多付 4 体温 / 6 饱食；它是给“不想钻缝、又不想白来”的玩家一条叙事上的退路。
- 维护间的提灯是给矿井 / 隧道深处的前置物品；T2 的故事开始承担“给后面的故事留工具”的作用。

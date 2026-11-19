# 21 · EVS-bearcave 熊的冬眠洞

> **复杂度** T3 复杂｜**入口** `NOD-bearcave`（原表 `ber01`）｜**基础** 0.5｜**时段** Day 0.7 / Night 1.2｜**天气** Clear 1.0 / Snow 0.9 / Blizzard 0.4｜**区域** Wilderness 1.0｜**Vars** `story.trap = 0`
>
> 一句话：熊在睡觉，退、偷，还是设陷阱？洞口侧面还有一条被雪盖住的旧道。

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-bearcave<br/>发现熊洞<br/>EVT-bearcave"]:::node
    D1{{"DMD-bearcave-approach<br/>观察、设陷阱还是摸进去<br/>槽 0 动作 + 槽 1 绳索"}}:::demand
    N2["NOD-bearcave-side<br/>侧面的旧道<br/>卡面 EVT-bearcave"]:::node
    D2{{"DMD-bearcave-side<br/>从侧面拿什么<br/>临时牌 ×3"}}:::demand
    N3["NOD-bearcave-wait<br/>在洞口等<br/>卡面 EVT-bearcave"]:::node
    D3{{"DMD-bearcave-wait<br/>陷阱、诱饵还是干等<br/>槽 0 动作 + 手牌食物"}}:::demand
    S1("STL-bearcave-meat<br/>熊肉和熊皮<br/>奖励 0~2"):::settle
    S2("STL-bearcave-mauled<br/>被熊扑倒<br/>惩罚 1"):::settle
    S3("STL-bearcave-hide<br/>洞口的旧皮<br/>奖励 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"观察洞口"| N2
    D1 -->|"设陷阱 + 绳索 / trap = 1, health -3"| N3
    D1 -->|"设陷阱没绳 / trap = 0, health -5"| N3
    D1 -->|"直接摸进去 · 成功 w2 / bodyTemp -2"| S1
    D1 -->|"直接摸进去 · 惊醒 w1"| S2
    D1 -->|"悄悄退开"| E1
    N2 --> D2
    D2 -->|"从侧洞偷肉 · 成功 w2"| S1
    D2 -->|"从侧洞偷肉 · 惊醒 w1"| S2
    D2 -->|"只拿洞口的旧皮"| S3
    D2 -->|"退开"| E1
    N3 --> D3
    D3 -->|"检查陷阱（trap = 1）"| S1
    D3 -->|"用食物引它（手上有罐头）"| S1
    D3 -->|"干等 · 成功 w2"| S1
    D3 -->|"干等 · 惊动 w1"| S2
    D3 -->|"退开"| E1
    S1 --> E1
    S2 --> E1
    S3 --> E1
```

## 节点正文

- `NOD-bearcave`「发现熊洞」：洞口有一摊冻硬的东西，还有被蹭掉的树皮——里面应该有个大家伙在睡。
- `DMD-bearcave-approach`「观察、设陷阱还是摸进去」：洞里的呼吸声很慢，但很深。洞口侧面有一道被雪盖住的旧道，地上还有熊掌印。你是先观察、在洞口设陷阱，还是直接摸进去？
- `NOD-bearcave-side`「侧面的旧道」：旧道通向洞的侧面，那里有一个被熊蹭开的窄口。你能看见里面堆着的骨头和一张半埋的旧皮，熊的呼吸声在另一边。
- `DMD-bearcave-side`「从侧面拿什么」：窄口够一个人侧身进去，但退出来会很慢。你是从侧洞偷一块肉、只拿洞口的旧皮，还是退开？
- `NOD-bearcave-wait`「在洞口等」：你把陷阱支在洞口，退到上风处。里面的呼吸声没变，雪落在绳子上，很快就白了。
- `DMD-bearcave-wait`「陷阱、诱饵还是干等」：你可以去检查陷阱、用罐头把它引出来，或者继续干等。风在往洞里灌。
- `STL-bearcave-meat`「熊肉和熊皮」：你拖出一大块肉和一张还带着体温的皮。雪地上留下的拖痕很快被风盖住。
- `STL-bearcave-mauled`「被熊扑倒」：它比你想的快得多。你只记得一股热气和一股腥味，然后是肩膀上一阵剧痛。
- `STL-bearcave-hide`「洞口的旧皮」：你只从洞口拖出一张被啃过的旧皮，没有惊动里面。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-bearcave` | node | 卡面 `EVT-bearcave` | → `DMD-bearcave-approach` |
| `DMD-bearcave-approach` | demand | 临时牌 `ACT-check` / `ACT-trap` / `ACT-enter` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-rope` | 观察洞口 → `NOD-bearcave-side`；设陷阱 + 绳（`slot0=="ACT-trap" && slot1=="ITM-rope"`）→ `NOD-bearcave-wait`（`story.trap=1`、health -3）；设陷阱没绳（`slot0=="ACT-trap" && slot1!="ITM-rope"`）→ `NOD-bearcave-wait`（`story.trap=0`、health -5）；直接摸进去 · 成功 `w2` → `STL-bearcave-meat`（bodyTemp -2）；直接摸进去 · 惊醒 `w1` → `STL-bearcave-mauled`（health -30、bodyTemp -5）；悄悄退开 → 结束；兜底 → 结束 |
| `NOD-bearcave-side` | node | 卡面 EVT-bearcave | → `DMD-bearcave-side` |
| `DMD-bearcave-side` | demand | 临时牌 `ACT-sneak` / `ACT-take` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 从侧洞偷肉 · 成功 `w2` → `STL-bearcave-meat`（bodyTemp -2）；从侧洞偷肉 · 惊醒 `w1` → `STL-bearcave-mauled`（health -30、bodyTemp -5）；只拿洞口的旧皮 → `STL-bearcave-hide`；退开 → 结束；兜底 → 结束 |
| `NOD-bearcave-wait` | node | 卡面 EVT-bearcave | → `DMD-bearcave-wait` |
| `DMD-bearcave-wait` | demand | 临时牌 `ACT-check` / `ACT-bait` / `ACT-wait` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 检查陷阱（`slot0=="ACT-check" && story.trap==1`）→ `STL-bearcave-meat`；用食物引它（`slot0=="ACT-bait" && "ITM-canned-food" in g.hand`）→ `STL-bearcave-meat`（health -5）；干等 · 成功 `w2` → `STL-bearcave-meat`；干等 · 惊动 `w1` → `STL-bearcave-mauled`（health -30、bodyTemp -5）；退开 → 结束；兜底 → 结束 |
| `STL-bearcave-meat` | settlement | 奖励 `ITM-bearmeat` ×2、`ITM-bearhide`（0~2） | → 结束 |
| `STL-bearcave-mauled` | settlement | 惩罚 `EFT-wound`（1~1） | → 结束 |
| `STL-bearcave-hide` | settlement | 奖励 `ITM-bearhide`（1~1） | → 结束 |

## 卡牌

事件 `EVT-bearcave`（熊的冬眠洞）｜动作 `ACT-check`（检查 / 观察 / 探路）、`ACT-trap`（设陷阱）、`ACT-enter`（进入 / 深入）、`ACT-leave`（离开）、`ACT-sneak`（轻手轻脚）、`ACT-take`（拿走 / 收下）、`ACT-bait`（用食物引）、`ACT-wait`（干等）｜物品 `ITM-rope`（绳索；手牌）、`ITM-canned-food`（罐头；手牌）、`ITM-bearmeat`（熊肉）、`ITM-bearhide`（熊皮）｜惩罚 `EFT-wound`（伤口）

## 设计备注

- T3 的核心是**三条进洞路线**：直接摸进去（2/3 拿肉，1/3 被扑）、侧面旧道（2/3 拿肉，1/3 被扑，但可以只拿旧皮保底）、洞口设陷阱（有绳 `trap=1`，之后能安全检查；没绳 `trap=0`，只能干等 50/50）。
- `story.trap` 是这条故事唯一的状态：设陷阱时有没有绳，决定第三段“检查陷阱”这个安全出口在不在。没绳也能设，但只能算半个陷阱。
- “用食物引它”要求手上有 `ITM-canned-food`：这是 `g.hand` 在出口条件里的用法，不是消耗。它给没绳的人一条额外的安全线，但会 health -5（靠得太近）。
- 旧皮保底是给“不想赌”的人：1 张熊皮，不触发任何风险。T3 的复杂度是“有更多路”，不是“每条路都必须赌”。

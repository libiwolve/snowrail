# 15 · EVS-bridge 断桥

> **复杂度** T3 复杂｜**入口** `NOD-bridge`（原表 `brg01`）｜**基础** 1｜**时段** Day 1 / Night 1｜**天气** Clear 1.0 / Snow 1.0 / Blizzard 1.5｜**区域** Wilderness 1.0｜**Vars** `story.helped = 0`
>
> 一句话：塌了半边的桥，扶索、下桥底，还是绕？桥底有人，桥那头有间锁着的工具棚。

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-bridge<br/>发现断桥<br/>EVT-bridge"]:::node
    D1{{"DMD-bridge-cross<br/>怎么过桥<br/>槽 0 动作 + 槽 1 绳索"}}:::demand
    N2["NOD-bridge-far<br/>到了对岸<br/>卡面 EVT-bridge"]:::node
    D2{{"DMD-bridge-shed<br/>工具棚怎么开<br/>临时牌 ×3"}}:::demand
    N3["NOD-bridge-under<br/>桥底<br/>卡面 EVT-bridge"]:::node
    D3{{"DMD-bridge-under<br/>救不救<br/>临时牌 ×3"}}:::demand
    S1("STL-bridge-cache-rich<br/>工具棚里的东西<br/>奖励 0~2"):::settle
    S2("STL-bridge-cache<br/>桥头物资<br/>奖励 0~2"):::settle
    S3("STL-bridge-under-loot<br/>桥底的包<br/>奖励 0~2"):::settle
    S4("STL-bridge-fall<br/>从枕木上滑下去<br/>惩罚 1"):::settle
    S5("STL-bridge-shed-collapse<br/>棚子塌了<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"扶索 + 绳索 · 架绳"| N2
    D1 -->|"扶索 · 成功 w2"| N2
    D1 -->|"扶索 · 失足 w1"| S4
    D1 -->|"下桥底 / health -5, bodyTemp -2"| N3
    D1 -->|"绕路 / bodyTemp -3, satiety -5"| N2
    D1 -->|"离开"| E1
    N2 --> D2
    D2 -->|"用幸存者的方法开棚（helped = 1）"| S1
    D2 -->|"撬棚 · 成功 w2"| S2
    D2 -->|"撬棚 · 塌了 w1 / health -10"| S5
    D2 -->|"只拿门口的"| S2
    D2 -->|"离开"| E1
    N3 --> D3
    D3 -->|"帮幸存者 / health -8, bodyTemp -4, spirit +8"| N2
    D3 -->|"拿他的包 / spirit -8"| S3
    D3 -->|"只捡散落的"| S3
    D3 -->|"离开"| E1
    S1 --> E1
    S2 --> E1
    S3 --> E1
    S4 --> E1
    S5 --> E1
```

## 节点正文

- `NOD-bridge`「发现断桥」：桥面塌了半边，剩下的枕木还挂在钢索上，底下是黑的——看不出多深。
- `DMD-bridge-cross`「怎么过桥」：钢索还在晃，枕木上有旧脚印。扶着索过去、下到桥底看看，还是从上游绕？
- `NOD-bridge-far`「到了对岸」：你踩上实地，手还抓着那根钢索。桥在身后轻轻响了一声。桥头有一间塌了半边的工具棚，门从里面锁着。
- `DMD-bridge-shed`「工具棚怎么开」：锁是旧的，但门框还结实。你是用幸存者说的方法开、直接撬，还是只拿门口够得着的？
- `NOD-bridge-under`「桥底」：桥底比上面安静，钢梁上挂着一卷旧绳和几块被水冲下来的废铁。一个人被压在断梁下面，还在喘气。
- `DMD-bridge-under`「救不救」：他的腿被钢梁压住了，包就掉在手边。你是帮他把梁抬开、拿他的包，还是只捡散落的东西？
- `STL-bridge-cache-rich`「工具棚里的东西」：棚子里有一套工具、一只急救包、半桶燃料和几块废铁，还有一张写着桥体裂缝位置的旧图。
- `STL-bridge-cache`「桥头物资」：你从棚子门口够到几块废铁、一只罐头和半桶燃料，没敢把整个门拆开。
- `STL-bridge-under-loot`「桥底的包」：包里有一卷旧绳和几块废铁。桥底的呼吸声没有停，也没有追你。
- `STL-bridge-fall`「从枕木上滑下去」：一根枕木在你脚下转了半圈。你抓住钢索，身体撞在桥墩上，最后落在桥下的雪堆里。
- `STL-bridge-shed-collapse`「棚子塌了」：你撬门时整面墙跟着倒下来，门框和铁皮一起压在手背上。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-bridge` | node | 卡面 `EVT-bridge` | → `DMD-bridge-cross` |
| `DMD-bridge-cross` | demand | 临时牌 `ACT-balance` / `ACT-descend` / `ACT-detour` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-rope` | 扶索 + 绳（`slot0=="ACT-balance" && slot1=="ITM-rope"`）→ `NOD-bridge-far`；扶索 · 成功 `w2`（`slot0=="ACT-balance" && slot1!="ITM-rope"`）→ `NOD-bridge-far`；扶索 · 失足 `w1`（同条件）→ `STL-bridge-fall`（health -25、bodyTemp -6）；下桥底 → `NOD-bridge-under`（health -5、bodyTemp -2）；绕路 → `NOD-bridge-far`（bodyTemp -3、satiety -5）；离开 → 结束；兜底 → 结束 |
| `NOD-bridge-far` | node | 卡面 EVT-bridge | → `DMD-bridge-shed` |
| `DMD-bridge-shed` | demand | 临时牌 `ACT-open` / `ACT-pry` / `ACT-take` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 用幸存者的方法开棚（`slot0=="ACT-open" && story.helped==1`）→ `STL-bridge-cache-rich`；撬棚 · 成功 `w2`（`slot0=="ACT-pry"`）→ `STL-bridge-cache`；撬棚 · 塌了 `w1`（同条件）→ `STL-bridge-shed-collapse`（health -10）；只拿门口的 → `STL-bridge-cache`；离开 → 结束；兜底 → 结束 |
| `NOD-bridge-under` | node | 卡面 EVT-bridge | → `DMD-bridge-under` |
| `DMD-bridge-under` | demand | 临时牌 `ACT-help` / `ACT-take` / `ACT-search` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 帮幸存者 → `NOD-bridge-far`（health -8、bodyTemp -4、spirit +8、`story.helped=1`）；拿他的包 → `STL-bridge-under-loot`（spirit -8）；只捡散落的 → `STL-bridge-under-loot`；离开 → 结束；兜底 → 结束 |
| `STL-bridge-cache-rich` | settlement | 奖励 `ITM-toolkit`、`ITM-medkit`、`ITM-fuel`、`ITM-scrap`（0~2） | → 结束 |
| `STL-bridge-cache` | settlement | 奖励 `ITM-scrap`、`ITM-canned-food`、`ITM-fuel`（0~2） | → 结束 |
| `STL-bridge-under-loot` | settlement | 奖励 `ITM-rope`、`ITM-scrap`（0~2） | → 结束 |
| `STL-bridge-fall` | settlement | 惩罚 `EFT-wound`（1~1） | → 结束 |
| `STL-bridge-shed-collapse` | settlement | 惩罚 `EFT-wound`（1~1） | → 结束 |

## 卡牌

事件 `EVT-bridge`（断桥）｜动作 `ACT-balance`（扶索）、`ACT-descend`（下到）、`ACT-detour`（绕行）、`ACT-leave`（离开）、`ACT-help`（救人）、`ACT-take`（拿走 / 收下）、`ACT-search`（翻找 / 搜索）、`ACT-open`（打开）、`ACT-pry`（撬）｜物品 `ITM-rope`（绳索；手牌 + 奖励）、`ITM-toolkit`（工具包）、`ITM-medkit`（急救包）、`ITM-fuel`（燃料）、`ITM-canned-food`（罐头）、`ITM-scrap`（废铁）｜惩罚 `EFT-wound`（伤口）

## 设计备注

- T3 的核心是**延迟后果**：桥底救不救那个被压住的人，决定的不是当下的结算，而是到对岸之后能不能“用幸存者的方法开棚”。`story.helped` 在桥底被写成 1，在桥头的工具棚才被读。
- 桥底不是“道德按钮”，它也是一条资源路线：拿包给绳索 + 废铁，救人给 spirit +8 和一个安全开棚的资格。两条路都能到对岸，但一条是“我拿了你的东西”，一条是“你告诉我怎么开那扇门”。
- 工具棚有三档：安全开（helped=1）→ `STL-bridge-cache-rich`；撬开 2/3 → `STL-bridge-cache`；撬塌 1/3 → 伤口。门口拿是保底，不赌。
- 过桥本身仍是原来的风险：架绳安全，扶索 2/3，失足很重。T3 的复杂度放在“过桥之后”，不是把过桥本身变成三次判定。

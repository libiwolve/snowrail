# 22 · EVS-bunkerdoor 避难所入口

> **复杂度** T4 纵深｜**入口** `NOD-bunkerdoor`（原表 `bnk01`）｜**基础** 0.3｜**时段** Day 1 / Night 0.9｜**天气** Clear 1.0 / Snow 0.9 / Blizzard 0.5｜**区域** Wilderness 1.0｜**Vars** `story.power = 0`、`story.trust = 0`
>
> 一句话：结霜的转盘门，转、撬，还是走？门后有发电机、有住户，还有一扇要电和密码的铁门。

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-bunkerdoor<br/>发现入口<br/>EVT-bunkerdoor"]:::node
    D1{{"DMD-bunkerdoor-open<br/>转、撬还是走<br/>临时牌 ×3"}}:::demand
    N2["NOD-bunkerdoor-foyer<br/>门厅<br/>卡面 EVT-bunkerdoor"]:::node
    D2{{"DMD-bunkerdoor-foyer<br/>搜、去发电机还是往里<br/>临时牌 ×3"}}:::demand
    N3["NOD-bunkerdoor-generator<br/>发电机房<br/>卡面 EVT-bunkerdoor"]:::node
    D3{{"DMD-bunkerdoor-generator<br/>加油、手摇还是不修<br/>槽 0 动作 + 手牌燃料"}}:::demand
    N4["NOD-bunkerdoor-dorm<br/>宿舍<br/>卡面 EVT-bunkerdoor"]:::node
    D4{{"DMD-bunkerdoor-dorm<br/>谈、拿还是走<br/>临时牌 ×3"}}:::demand
    N5["NOD-bunkerdoor-armory<br/>铁门<br/>卡面 EVT-bunkerdoor"]:::node
    D5{{"DMD-bunkerdoor-armory<br/>密码、硬撬还是摸黑<br/>临时牌 ×3"}}:::demand
    S1("STL-bunkerdoor-supplies<br/>门厅物资<br/>奖励 0~2"):::settle
    S2("STL-bunkerdoor-broken<br/>转盘撬断<br/>惩罚 1"):::settle
    S3("STL-bunkerdoor-armory-rich<br/>铁门后的储藏室<br/>奖励 0~2"):::settle
    S4("STL-bunkerdoor-armory-pry<br/>撬开的铁门<br/>奖励 0~2 + 惩罚 1"):::settle
    S5("STL-bunkerdoor-armory-dark<br/>摸黑拿到的<br/>奖励 0~1"):::settle
    S6("STL-bunkerdoor-armory-trap<br/>门后的绊索<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"转开转盘 / health -5"| N2
    D1 -->|"撬门 · 成功 w2 / health -8"| N2
    D1 -->|"撬门 · 撬断 w1"| S2
    D1 -->|"离开"| E1
    N2 --> D2
    D2 -->|"搜门厅"| S1
    D2 -->|"去发电机房"| N3
    D2 -->|"往里走 / power = 0"| N4
    N3 --> D3
    D3 -->|"加油启动（有 ITM-fuel）/ power = 1, health -2"| N4
    D3 -->|"手摇启动 / power = 1, health -12"| N4
    D3 -->|"不修了 / power = 0"| N4
    N4 --> D4
    D4 -->|"和里面的人说话 / trust = 1, spirit +5"| N5
    D4 -->|"拿走桌上的东西 / trust = 0, spirit -6"| N5
    D4 -->|"离开"| E1
    N5 --> D5
    D5 -->|"用密码开（power = 1, trust = 1）"| S3
    D5 -->|"有电硬撬 · 成功 w2 / power = 1, trust = 0"| S4
    D5 -->|"有电硬撬 · 绊索 w1"| S6
    D5 -->|"摸黑进去（power = 0）"| S5
    D5 -->|"退出去"| E1
    S1 --> E1
    S2 --> E1
    S3 --> E1
    S4 --> E1
    S5 --> E1
    S6 --> E1
```

## 节点正文

- `NOD-bunkerdoor`「发现入口」：半埋在雪里的水泥门框，一扇锈成暗红的铁门，转盘上结着霜。
- `DMD-bunkerdoor-open`「转、撬还是走」：转盘冻住了，门缝里没有光。你是用力转、把撬棍插进门缝，还是当没看见？
- `NOD-bunkerdoor-foyer`「门厅」：门后是一段向下的水泥台阶，墙上的应急灯还亮着一盏。门厅的柜子半开着，走廊深处有发电机的声音，另一头是一扇标着“宿舍”的门。
- `DMD-bunkerdoor-foyer`「搜、去发电机还是往里」：柜子里有东西，发电机房的门没锁，宿舍门关着。你是先搜门厅、去发电机房，还是直接往里走？
- `NOD-bunkerdoor-generator`「发电机房」：发电机还在低速运转，旁边堆着燃料桶和一套工具。控制台上有一个手摇启动杆，油箱的指针快到底了。
- `DMD-bunkerdoor-generator`「加油、手摇还是不修」：油箱还能撑一会儿，手摇杆很沉。你是用身上的燃料启动、手摇启动，还是不修了直接往里走？
- `NOD-bunkerdoor-dorm`「宿舍」：宿舍里有一张床、一张桌子和一个坐在床边的人。桌上放着半杯没结冰的水和一只急救包。
- `DMD-bunkerdoor-dorm`「谈、拿还是走」：那个人看着你，没有起身。桌上东西够得着，门后的铁门也需要有人告诉你密码。
- `NOD-bunkerdoor-armory`「铁门」：走廊尽头是一扇厚铁门，门上有一个电子锁和一道手动插销。门缝里透出冷气，门后有金属架的回声。
- `DMD-bunkerdoor-armory`「密码、硬撬还是摸黑」：电子锁的灯是灭的，插销锈死了。你是用密码开、硬撬，还是在没电的情况下摸黑进去？
- `STL-bunkerdoor-supplies`「门厅物资」：柜子里有几只罐头、一个急救包和半桶燃料；墙上挂着一张褪色的值班表。
- `STL-bunkerdoor-broken`「转盘撬断」：门里的锁舌断了，门却还卡着。你的手被撬棍回弹打中，门缝里只透出一点冷气。
- `STL-bunkerdoor-armory-rich`「铁门后的储藏室」：门后是一间干燥的储藏室，里面有一只急救包、一套工具、几桶燃料和几只罐头。
- `STL-bunkerdoor-armory-pry`「撬开的铁门」：门开了，但门后的绊索被扯动，铁架倒下来擦过你的肩膀。里面还有罐头、燃料和一套工具。
- `STL-bunkerdoor-armory-dark`「摸黑拿到的」：你摸到几只罐头和几块布，没敢往里走。铁门后面很冷，但没有东西扑上来。
- `STL-bunkerdoor-armory-trap`「门后的绊索」：门刚开一条缝，一根绷紧的铁丝就弹了起来。你后退得够快，但手背还是被划开。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-bunkerdoor` | node | 卡面 `EVT-bunkerdoor` | → `DMD-bunkerdoor-open` |
| `DMD-bunkerdoor-open` | demand | 临时牌 `ACT-turn` / `ACT-pry` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 转开转盘 → `NOD-bunkerdoor-foyer`（health -5）；撬门 · 成功 `w2` → `NOD-bunkerdoor-foyer`（health -8）；撬门 · 撬断 `w1` → `STL-bunkerdoor-broken`（health -15）；离开 → 结束；兜底 → 结束 |
| `NOD-bunkerdoor-foyer` | node | 卡面 EVT-bunkerdoor | → `DMD-bunkerdoor-foyer` |
| `DMD-bunkerdoor-foyer` | demand | 临时牌 `ACT-search` / `ACT-enter` / `ACT-move`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 搜门厅 → `STL-bunkerdoor-supplies`；去发电机房 → `NOD-bunkerdoor-generator`；往里走 → `NOD-bunkerdoor-dorm`（`story.power=0`）；兜底 → 结束 |
| `NOD-bunkerdoor-generator` | node | 卡面 EVT-bunkerdoor | → `DMD-bunkerdoor-generator` |
| `DMD-bunkerdoor-generator` | demand | 临时牌 `ACT-refuel` / `ACT-crank` / `ACT-move`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 加油启动（`slot0=="ACT-refuel" && "ITM-fuel" in g.hand`）→ `NOD-bunkerdoor-dorm`（`story.power=1`、health -2）；手摇启动（`slot0=="ACT-crank"`）→ `NOD-bunkerdoor-dorm`（`story.power=1`、health -12）；不修了（`slot0=="ACT-move"`）→ `NOD-bunkerdoor-dorm`（`story.power=0`）；兜底 → 结束 |
| `NOD-bunkerdoor-dorm` | node | 卡面 EVT-bunkerdoor | → `DMD-bunkerdoor-dorm` |
| `DMD-bunkerdoor-dorm` | demand | 临时牌 `ACT-talk` / `ACT-take` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 和里面的人说话 → `NOD-bunkerdoor-armory`（`story.trust=1`、spirit +5）；拿走桌上的东西 → `NOD-bunkerdoor-armory`（`story.trust=0`、spirit -6）；离开 → 结束；兜底 → 结束 |
| `NOD-bunkerdoor-armory` | node | 卡面 EVT-bunkerdoor | → `DMD-bunkerdoor-armory` |
| `DMD-bunkerdoor-armory` | demand | 临时牌 `ACT-open` / `ACT-pry` / `ACT-enter` / `ACT-back`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 用密码开（`slot0=="ACT-open" && story.power==1 && story.trust==1`）→ `STL-bunkerdoor-armory-rich`；有电硬撬 · 成功 `w2`（`slot0=="ACT-pry" && story.power==1 && story.trust==0`）→ `STL-bunkerdoor-armory-pry`；有电硬撬 · 绊索 `w1`（同条件）→ `STL-bunkerdoor-armory-trap`（health -15）；摸黑进去（`slot0=="ACT-enter" && story.power==0`）→ `STL-bunkerdoor-armory-dark`（health -5）；退出去 → 结束；兜底 → 结束 |
| `STL-bunkerdoor-supplies` | settlement | 奖励 `ITM-canned-food`、`ITM-medkit`、`ITM-fuel`（0~2） | → 结束 |
| `STL-bunkerdoor-broken` | settlement | 惩罚 `EFT-wound`（1~1） | → 结束 |
| `STL-bunkerdoor-armory-rich` | settlement | 奖励 `ITM-medkit`、`ITM-toolkit`、`ITM-fuel`、`ITM-canned-food`（0~2） | → 结束 |
| `STL-bunkerdoor-armory-pry` | settlement | 奖励 `ITM-canned-food`、`ITM-fuel`、`ITM-toolkit`（0~2）；惩罚 `EFT-wound`（1~1） | → 结束 |
| `STL-bunkerdoor-armory-dark` | settlement | 奖励 `ITM-canned-food`、`ITM-cloth`（0~1） | → 结束 |
| `STL-bunkerdoor-armory-trap` | settlement | 惩罚 `EFT-wound`（1~1） | → 结束 |

## 卡牌

事件 `EVT-bunkerdoor`（避难所入口）｜动作 `ACT-turn`（转开转盘）、`ACT-pry`（撬）、`ACT-leave`（离开）、`ACT-search`（翻找 / 搜索）、`ACT-enter`（进入 / 深入）、`ACT-move`（往里走）、`ACT-refuel`（加油启动）、`ACT-crank`（手摇启动）、`ACT-talk`（交谈）、`ACT-take`（拿走 / 收下）、`ACT-open`（打开）、`ACT-back`（退回）｜物品 `ITM-fuel`（燃料；手牌 + 奖励）、`ITM-canned-food`（罐头）、`ITM-medkit`（急救包）、`ITM-toolkit`（工具包）、`ITM-cloth`（破布）｜惩罚 `EFT-wound`（伤口）

## 设计备注

- T4 的结构是**一条主走廊 + 两个状态开关**：`story.power`（发电机）和 `story.trust`（宿舍里的人）共同决定铁门怎么开。任意一个没拿到，铁门就换一条路：没电摸黑、有电没信任硬撬。
- 门厅的“搜物资”是提前结束的出口：拿门厅的保底物资，不进入后面的风险。它给低血量 / 低资源的玩家一个“到这儿就够了”的选择。
- 发电机房不是强制：可以“不修了直接往里走”，把 `power` 留在 0，后面只能摸黑。加油启动要手上有 `ITM-fuel`，手摇启动 health -12；两条都能把电恢复，但一条花资源、一条花身体。
- 宿舍的“拿东西”不是必须：和里面的人说话（trust=1）才能用密码开铁门；拿桌上的东西（trust=0）会 spirit -6，后面只能硬撬。这里没有“打起来”的选项，只有“他愿不愿意告诉你密码”。
- T4 的结算有 6 个，但大部分是“提前退出”或“失败”；真正的富奖励只有密码开和硬撬成功两条。复杂度不是奖励变多，而是**通向奖励的路变多、退路也变多**。

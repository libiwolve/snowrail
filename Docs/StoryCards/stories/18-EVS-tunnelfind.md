# 18 · EVS-tunnelfind 隧道深处

> **复杂度** T4 纵深｜**入口** `NOD-tunnelfind`（原表 `tnf01`）｜**基础** 0.5｜**时段** Day 1 / Night 1｜**天气** Clear 1.0 / Snow 0.8 / Blizzard 0.6｜**区域** Wilderness 1.0｜**Vars** `story.key = 0`、`story.trust = 0`
>
> 一句话：侧壁被凿开的洞，看一眼还是钻进去？里面有三间屋、一个人和一扇锁着的铁门。

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-tunnelfind<br/>发现凿洞<br/>EVT-tunnelfind"]:::node
    D1{{"DMD-tunnelfind-enter<br/>看一眼还是进去<br/>临时牌 ×3"}}:::demand
    N2["NOD-tunnelfind-room1<br/>工具间<br/>卡面 EVT-tunnelfind"]:::node
    D2{{"DMD-tunnelfind-room1<br/>翻墙、拿工具还是往里<br/>临时牌 ×3"}}:::demand
    N3["NOD-tunnelfind-room2<br/>有人住过的房间<br/>卡面 EVT-tunnelfind"]:::node
    D3{{"DMD-tunnelfind-room2<br/>喊、翻还是绕<br/>临时牌 ×3"}}:::demand
    N4["NOD-tunnelfind-squatter<br/>住在这里的人<br/>卡面 EVT-tunnelfind"]:::node
    D4{{"DMD-tunnelfind-squatter<br/>谈、分食物还是拿礼物<br/>临时牌 ×4"}}:::demand
    N5["NOD-tunnelfind-hatch<br/>铁门<br/>卡面 EVT-tunnelfind"]:::node
    D5{{"DMD-tunnelfind-hatch<br/>钥匙、工具还是硬撬<br/>槽 0 动作 + 槽 1 工具"}}:::demand
    S1("STL-tunnelfind-peek<br/>洞口的东西<br/>奖励 0~1"):::settle
    S2("STL-tunnelfind-cache-rich<br/>铁门后的储藏间<br/>奖励 0~2"):::settle
    S3("STL-tunnelfind-cache<br/>铁门边的杂物<br/>奖励 0~2"):::settle
    S4("STL-tunnelfind-collapse<br/>支架塌了<br/>惩罚 1"):::settle
    S5("STL-tunnelfind-gift<br/>他给的东西<br/>奖励 0~1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"探头看 / bodyTemp -1"| S1
    D1 -->|"钻进去 / health -3"| N2
    D1 -->|"离开"| E1
    N2 --> D2
    D2 -->|"翻墙上的木板 / key = 1, bodyTemp -2"| N3
    D2 -->|"拿走工具"| N3
    D2 -->|"直接往里走"| N3
    N3 --> D3
    D3 -->|"喊一声"| N4
    D3 -->|"翻他的包 / spirit -8"| N5
    D3 -->|"绕过去"| N5
    N4 --> D4
    D4 -->|"说明来意 / spirit +5"| N5
    D4 -->|"分他一点食物 / key = 1, spirit +8"| N5
    D4 -->|"收下他的东西离开"| S5
    D4 -->|"离开"| E1
    N5 --> D5
    D5 -->|"用钥匙开（key = 1）"| S2
    D5 -->|"用工具撬 / health -5"| S2
    D5 -->|"硬撬 · 成功 w2"| S3
    D5 -->|"硬撬 · 支架塌 w1"| S4
    D5 -->|"退出去"| E1
    S1 --> E1
    S2 --> E1
    S3 --> E1
    S4 --> E1
    S5 --> E1
```

## 节点正文

- `NOD-tunnelfind`「发现凿洞」：隧道侧壁被凿开一个洞，不是塌的——是有人挖的，边上有旧脚手架的痕迹。
- `DMD-tunnelfind-enter`「看一眼还是进去」：洞口边缘很整齐，里面黑着。你探头看一眼，还是侧身钻进去？
- `NOD-tunnelfind-room1`「工具间」：里面只有一人高，墙上钉着木板，地上有一把还能用的工具。木板后面像是空的。
- `DMD-tunnelfind-room1`「翻墙、拿工具还是往里」：木板后面有风，工具就放在脚边。你是翻墙、拿工具，还是直接往里走？
- `NOD-tunnelfind-room2`「有人住过的房间」：这间有床、有水壶，炉子里还有一点温灰。墙上挂着一件旧外套，人不在。
- `DMD-tunnelfind-room2`「喊、翻还是绕」：床边的包半开着，里面可能有钥匙。你是喊一声、翻包，还是绕过去？
- `NOD-tunnelfind-squatter`「住在这里的人」：一个瘦削的人从暗处走出来，手里握着一根铁钎。他没有先动手，只是看着你。
- `DMD-tunnelfind-squatter`「谈、分食物还是拿礼物」：他看了看你的背包，又看了看你身后的出口。你是说明来意、分他一点食物，还是收下他递过来的东西离开？
- `NOD-tunnelfind-hatch`「铁门」：走廊尽头是一扇半埋的铁门，门框上有一把新换的锁。门后有风，也有铁架的回声。
- `DMD-tunnelfind-hatch`「钥匙、工具还是硬撬」：锁孔是新的，门缝里透出一点冷气。你是用钥匙、用工具撬，还是硬撬？
- `STL-tunnelfind-peek`「洞口的东西」：你伸手够到洞口的几块废铁和一块布，没有进去。
- `STL-tunnelfind-cache-rich`「铁门后的储藏间」：门后是一间干燥的储藏室，里面有一套工具、一只急救包、几桶燃料和一张地图残页。
- `STL-tunnelfind-cache`「铁门边的杂物」：门没开，你只从门边的木箱里摸出几块废铁、几块布和一只罐头。
- `STL-tunnelfind-collapse`「支架塌了」：你硬撬时，门框上的旧支架先响了一声，然后整段碎石一起落下来。
- `STL-tunnelfind-gift`「他给的东西」：他把一只急救包和一只罐头塞给你，指了指门外，没有再多说。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-tunnelfind` | node | 卡面 `EVT-tunnelfind` | → `DMD-tunnelfind-enter` |
| `DMD-tunnelfind-enter` | demand | 临时牌 `ACT-check` / `ACT-enter` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 探头看 → `STL-tunnelfind-peek`（bodyTemp -1）；钻进去 → `NOD-tunnelfind-room1`（health -3）；离开 → 结束；兜底 → 结束 |
| `NOD-tunnelfind-room1` | node | 卡面 EVT-tunnelfind | → `DMD-tunnelfind-room1` |
| `DMD-tunnelfind-room1` | demand | 临时牌 `ACT-search` / `ACT-take` / `ACT-move`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 翻墙上的木板 → `NOD-tunnelfind-room2`（`story.key=1`、bodyTemp -2）；拿走工具 → `NOD-tunnelfind-room2`；直接往里走 → `NOD-tunnelfind-room2`；兜底 → 结束 |
| `NOD-tunnelfind-room2` | node | 卡面 EVT-tunnelfind | → `DMD-tunnelfind-room2` |
| `DMD-tunnelfind-room2` | demand | 临时牌 `ACT-call` / `ACT-steal` / `ACT-move`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 喊一声 → `NOD-tunnelfind-squatter`；翻他的包 → `NOD-tunnelfind-hatch`（spirit -8）；绕过去 → `NOD-tunnelfind-hatch`；兜底 → 结束 |
| `NOD-tunnelfind-squatter` | node | 卡面 EVT-tunnelfind；进入时 `story.trust=1` | → `DMD-tunnelfind-squatter` |
| `DMD-tunnelfind-squatter` | demand | 临时牌 `ACT-talk` / `ACT-share` / `ACT-take` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 说明来意 → `NOD-tunnelfind-hatch`（spirit +5）；分他一点食物（`slot0=="ACT-share" && "ITM-canned-food" in g.hand`）→ `NOD-tunnelfind-hatch`（`story.key=1`、spirit +8）；收下他的东西离开（`story.trust==1`）→ `STL-tunnelfind-gift`；离开 → 结束；兜底 → 结束 |
| `NOD-tunnelfind-hatch` | node | 卡面 EVT-tunnelfind | → `DMD-tunnelfind-hatch` |
| `DMD-tunnelfind-hatch` | demand | 临时牌 `ACT-open` / `ACT-pry` / `ACT-back`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-toolkit` | 用钥匙开（`slot0=="ACT-open" && story.key==1`）→ `STL-tunnelfind-cache-rich`；用工具撬（`slot0=="ACT-pry" && slot1=="ITM-toolkit"`）→ `STL-tunnelfind-cache-rich`（health -5）；硬撬 · 成功 `w2`（`slot0=="ACT-pry" && slot1!="ITM-toolkit"`）→ `STL-tunnelfind-cache`（health -5）；硬撬 · 支架塌 `w1`（同条件）→ `STL-tunnelfind-collapse`（health -25、bodyTemp -4）；退出去 → 结束；兜底 → 结束 |
| `STL-tunnelfind-peek` | settlement | 奖励 `ITM-scrap`、`ITM-cloth`（0~1） | → 结束 |
| `STL-tunnelfind-cache-rich` | settlement | 奖励 `ITM-toolkit`、`ITM-medkit`、`ITM-fuel`、`ITM-map-fragment`（0~2） | → 结束 |
| `STL-tunnelfind-cache` | settlement | 奖励 `ITM-scrap`、`ITM-cloth`、`ITM-canned-food`（0~2） | → 结束 |
| `STL-tunnelfind-collapse` | settlement | 惩罚 `EFT-wound`（1~1） | → 结束 |
| `STL-tunnelfind-gift` | settlement | 奖励 `ITM-medkit`、`ITM-canned-food`（0~1） | → 结束 |

## 卡牌

事件 `EVT-tunnelfind`（隧道深处）｜动作 `ACT-check`（检查 / 观察 / 探路）、`ACT-enter`（进入 / 深入）、`ACT-leave`（离开）、`ACT-search`（翻找 / 搜索）、`ACT-take`（拿走 / 收下）、`ACT-move`（往里走）、`ACT-call`（喊一声）、`ACT-steal`（偷 / 翻包）、`ACT-talk`（交谈）、`ACT-share`（分食物）、`ACT-open`（打开）、`ACT-pry`（撬）、`ACT-back`（退回）｜物品 `ITM-toolkit`（工具包；手牌）、`ITM-medkit`（急救包）、`ITM-fuel`（燃料）、`ITM-map-fragment`（地图残页）、`ITM-scrap`（废铁）、`ITM-cloth`（破布）、`ITM-canned-food`（罐头）｜惩罚 `EFT-wound`（伤口）

## 设计备注

- T4 的结构是**多房间 + 延迟状态**：第一间决定有没有 `story.key`，第二间决定要不要惊动住户，第三间才用钥匙开铁门。三个房间都可以中途退出，退出不没收已有状态，但也不给结算——玩家要自己判断“现在走还是再往里”。
- `story.trust` 在进入住户房间时置 1，代表“他愿意跟你说话”；第四间的“收下他的东西离开”读这个值。它给的是一个**提前结束但拿到小奖励**的出口，不是最优解，但适合低血量玩家。
- 铁门有三条路：钥匙（第一间翻墙 / 第三间分食物）→ 稳定富奖励；工具（槽 1）→ 富奖励但 health -5；硬撬 → 2/3 杂物、1/3 塌方。钥匙和工具都不是唯一解。
- 翻包是“偷”路线：省掉和住户的对话，直接到铁门，但 spirit -8。它不影响钥匙，所以偷的人只能硬撬或找工具。
- T4 的阅读负担主要在图和表上；落到 JSON 就是一条直线加几个条件出口，没有循环。玩家不会在同一间屋子里来回走，但会感到“每间屋子都有一扇可以退的门”。

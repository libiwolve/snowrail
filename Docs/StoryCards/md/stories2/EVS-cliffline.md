# EVS-cliffline 崖口断线

> **复杂度** T3 纵深｜**入口** `NOD-cliffline-find`｜**基础** 1（未平衡提案值，原样保留）｜**时段** Day 1 / Night 1（未平衡）｜**天气** all 1（未平衡）｜**区域** all 1（未平衡）｜**地图依据** `hazard:Cliff`｜**Vars** `story.anchorSeen = 0`
>
> 一句话：原运材线在崖口塌了路基，断口下埋着半台牵引机，崖底还有一间绞盘棚——是只捡断口边的散料，还是摸到崖底把车斗放下来？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-cliffline-find<br/>崖口断线<br/>EVT-cliffline"]:::node
    D1{{"DMD-cliffline-lip<br/>先看还是先下去<br/>临时牌 ×4"}}:::demand
    N2["NOD-cliffline-cradle<br/>断口下<br/>卡面 EVT-cliffline-cradle"]:::node
    D2{{"DMD-cliffline-line<br/>顺旧索还是顺坡面<br/>槽 0 动作 + 槽 1 绳索"}}:::demand
    N3["NOD-cliffline-shed<br/>崖底绞盘棚<br/>卡面 EVT-cliffline-shed"]:::node
    D3{{"DMD-cliffline-cable<br/>放索、松缆还是拆件<br/>临时牌 ×4"}}:::demand
    N4["NOD-cliffline-load<br/>悬着的车斗<br/>卡面 EVT-cliffline-load"]:::node
    S1("STL-cliffline-snag<br/>断口边的散料<br/>奖励 0~2"):::settle
    S2("STL-cliffline-shed-loot<br/>绞盘棚里的东西<br/>奖励 0~2"):::settle
    S3("STL-cliffline-cargo<br/>车斗上的货<br/>奖励 0~2"):::settle
    S4("STL-cliffline-fall<br/>滑下崖坡<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"检查断面 / anchorSeen = 1, bodyTemp -2"| N2
    D1 -->|"抓枕木直接下 / health -5"| N2
    D1 -->|"只拿断口边的"| S1
    D1 -->|"离开"| E1
    N2 --> D2
    D2 -->|"顺旧索下去（anchorSeen = 1）/ satiety -4"| N3
    D2 -->|"顺坡面 + 绳索 / satiety -4"| N3
    D2 -->|"顺坡面 · 落稳 w2 / health -8"| N3
    D2 -->|"顺坡面 · 滑坠 w1"| S4
    D2 -->|"退回崖顶"| E1
    N3 --> D3
    D3 -->|"转开绞盘放索 / satiety -4"| N4
    D3 -->|"硬掰棘爪 · 稳住 w2 / health -6"| S3
    D3 -->|"硬掰棘爪 · 翻落 w1"| S4
    D3 -->|"拆绞盘零件 / health -5"| S2
    D3 -->|"退回崖顶"| E1
    N4 --> S3
    S1 --> E1
    S2 --> E1
    S3 --> E1
    S4 --> E1
```

## 节点正文

- `NOD-cliffline-find`「崖口断线」：原运材线在崖口失去路基，旧线的去向留在断口两侧。断口不算宽，几根枕木连着钢轨悬在空里，下面是盖着雪的斜面；对岸的轨面还在，枕缝里长出来的草被雪压平了，看得出很久没有车过去。
- `DMD-cliffline-lip`「先看还是先下去」：断口边缘的雪被踩实过一层，不是你踩的。踩实的印子通到边上就断了，下面是被掏空的路基。你是先蹲下去把断面看明白，还是抓着悬着的枕木直接下？
- `NOD-cliffline-cradle`「断口下」：你贴着断面往下挪。路基是被水掏空的，不是被炸开的——底下那层冻土整片塌走，只剩上面一段枕木连着钢轨吊在半空。塌下来的道砟堆成一道斜面，中间埋着半台牵引机，卷筒上的钢索还绷着，一路扎进下面的雪里。
- `DMD-cliffline-line`「顺旧索还是顺坡面」：绷着的钢索从牵引机一直往下，绷得很直，摸上去冻手。坡面是塌下来的道砟，踩一脚滑一脚。你是跟着旧索慢慢摸下去，还是从坡面直下？退回去也还来得及。
- `NOD-cliffline-shed`「崖底绞盘棚」：崖底是一间半塌的绞盘棚，顶板被人抽走一半，剩下的一半压着雪。棚里立着一台手摇绞盘，卷筒上的索绕得很整，摇柄还插着；地上有几圈新一些的绳印，绕的方向和卷筒相反——有人在这儿换过索，没换完。
- `DMD-cliffline-cable`「放索、松缆还是拆件」：摇柄就插在绞盘上，卷筒上的索一直通到断口下侧那台绷着的车斗。慢慢放，车斗会顺着岩台滑下来；硬掰开棘爪，索会一下放到底。你是转开绞盘、硬掰，还是把绞盘上的零件拆走？
- `NOD-cliffline-load`「悬着的车斗」：索一点点放出去，车斗顺着岩台滑下来，最后停在棚顶齐眉的地方。斗身是旧的运材款，捆原木的绳冻成一整圈，木头被封在雪里。斗底钉着一块小铁牌，字被磨得只剩两个数字。
- `STL-cliffline-snag`「断口边的散料」：断口边的道砟里露出几截弯掉的钢索头、一块撕开的篷布、几根还直的枕木钉和半截能拆下来的碎木。你没有下去，只把够得着的捡了。
- `STL-cliffline-shed-loot`「绞盘棚里的东西」：棚里能拆的都拆了：一只还算完整的工具包、半桶没冻住的燃料、垫在卷筒下面的几块破布。绞盘基座上少了两颗螺栓，你把它们也收了起来。
- `STL-cliffline-cargo`「车斗上的货」：捆原木的绳一敲就散，木头滚下来一半砸在棚顶上。斗底压着一段没运走的方木、几截拆下来备用的钢索头，还有一个用油布裹着的罐头。
- `STL-cliffline-fall`「滑下崖坡」：道砟在你脚下整片滑开，你顺着坡面滚下去，最后被塌下来的碎石堆挡住。车斗在你头顶晃了一下，钢索发出很长的一声。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-cliffline-find` | node | 卡面 `EVT-cliffline`（崖口断线） | → `DMD-cliffline-lip` |
| `DMD-cliffline-lip` | demand | 临时牌 `ACT-check` / `ACT-descend` / `ACT-take` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 检查断面（`slot0=="ACT-check"`）→ `NOD-cliffline-cradle`（`story.anchorSeen=1`、bodyTemp -2）；抓着枕木直接下（`slot0=="ACT-descend"`）→ `NOD-cliffline-cradle`（health -5）；只拿断口边的（`slot0=="ACT-take"`）→ `STL-cliffline-snag`；离开 → 结束；兜底 → 结束 |
| `NOD-cliffline-cradle` | node | 卡面 `EVT-cliffline-cradle`（断口下） | → `DMD-cliffline-line` |
| `DMD-cliffline-line` | demand | 临时牌 `ACT-follow` / `ACT-descend` / `ACT-back`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-rope` | 跟着旧索摸下去（`slot0=="ACT-follow" && story.anchorSeen==1`）→ `NOD-cliffline-shed`（satiety -4）；顺坡面直下 + 绳索（`slot0=="ACT-descend" && slot1=="ITM-rope"`）→ `NOD-cliffline-shed`（satiety -4）；顺坡面直下 · 落稳 `w2`（`slot0=="ACT-descend" && slot1!="ITM-rope"`）→ `NOD-cliffline-shed`（health -8）；顺坡面直下 · 滑坠 `w1`（同条件）→ `STL-cliffline-fall`（health -20、bodyTemp -6）；退回崖顶（`slot0=="ACT-back"`）→ 结束；兜底 → 结束 |
| `NOD-cliffline-shed` | node | 卡面 `EVT-cliffline-shed`（崖底绞盘棚） | → `DMD-cliffline-cable` |
| `DMD-cliffline-cable` | demand | 临时牌 `ACT-turn` / `ACT-force` / `ACT-strip` / `ACT-back`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 转开绞盘慢慢放索（`slot0=="ACT-turn"`）→ `NOD-cliffline-load`（satiety -4）；硬掰开棘爪 · 车斗稳住 `w2`（`slot0=="ACT-force"`）→ `STL-cliffline-cargo`（health -6、bodyTemp -2）；硬掰开棘爪 · 车斗翻落 `w1`（同条件）→ `STL-cliffline-fall`（health -25、bodyTemp -4）；拆绞盘零件（`slot0=="ACT-strip"`）→ `STL-cliffline-shed-loot`（health -5）；退回崖顶（`slot0=="ACT-back"`）→ 结束；兜底 → 结束 |
| `NOD-cliffline-load` | node | 卡面 `EVT-cliffline-load`（悬着的车斗） | → `STL-cliffline-cargo` |
| `STL-cliffline-snag` | settlement | 奖励 `ITM-scrap`、`ITM-cloth`、`ITM-firewood`（0~2） | → 结束 |
| `STL-cliffline-shed-loot` | settlement | 奖励 `ITM-toolkit`、`ITM-fuel`、`ITM-cloth`（0~2） | → 结束 |
| `STL-cliffline-cargo` | settlement | 奖励 `ITM-firewood`、`ITM-scrap`、`ITM-canned-food`（0~2） | → 结束 |
| `STL-cliffline-fall` | settlement | 惩罚 `EFT-wound`（1~1） | → 结束 |

## 卡牌

事件 `EVT-cliffline`（崖口断线）、`EVT-cliffline-cradle`（断口下）、`EVT-cliffline-shed`（崖底绞盘棚）、`EVT-cliffline-load`（悬着的车斗）｜动作 `ACT-check`（检查 / 观察 / 探路）、`ACT-descend`（下到）、`ACT-take`（拿走 / 收下）、`ACT-leave`（离开）、`ACT-follow`（慢跟）、`ACT-back`（退回）、`ACT-turn`（转开转盘）、`ACT-force`（硬掰 / 砸）、`ACT-strip`（拆零件）｜物品 `ITM-rope`（绳索；手牌判定）、`ITM-scrap`（废铁）、`ITM-cloth`（破布）、`ITM-firewood`（干柴捆）、`ITM-toolkit`（工具包）、`ITM-fuel`（燃料）、`ITM-canned-food`（罐头）｜惩罚 `EFT-wound`（伤口）

## 设计备注

- 保留项：ID `EVS-cliffline`、中文名「崖口断线」、入口 `NOD-cliffline-find`、入口卡 `EVT-cliffline`、卡面标题「崖口断线」、地图依据 `hazard:Cliff`、提案描述「原运材线在崖口失去路基，旧线的去向留在断口两侧。」（作为入口节点首句原样保留）、权重（基础 1、昼夜 1/1、天气 all 1、区域 all 1）全部原样保留，未重新平衡。
- 地图依据 `hazard:Cliff` 在本设计里落成一个**两层楼高的路基断口**：断口两侧残轨都在，旧线的去向不解释。地图上这是原运材线的真实断口（约 6.53 单位落差），崖底有可落脚的岩台，车斗挂在岩台下方，所以“能下去、但下去要付代价”是现场事实，不是凭空加的难度。
- T3 结构：11 个模块 = 4 个 NOD（入口 + 断口下 + 绞盘棚 + 车斗）+ 3 个 DMD（崖口、坡面、绞盘）+ 4 个结算。每个 DMD 都留了退出/退回出口，“深入还是退出”是由玩家在每个口上重新决定的，不是一条必须走完的链。
- 状态门槛 `story.anchorSeen` 只在 `DMD-cliffline-lip` 的“检查断面”置 1：你看清了路基是被水掏空、牵引机的卷筒往哪边绷，才知道旧索能顺着摸下去。没看过的人只剩坡面一条路——要么拿绳换稳定，要么赌。
- 绳索只写在 `DMD-cliffline-line` 的槽 1，是可选项：有绳时“顺坡面直下 + 绳索”是一次确定消耗 `satiety -4`，没绳时同一条动作变成 `w2/w1` 的风险。`ITM-toolkit` 和其它物品不设强制槽，本故事不存在“必带某物才能过”。
- 两处风险都用**同条件两条出口**，不引入随机数：`DMD-cliffline-line` 的坡面无绳分支（`w2` 落稳 / `w1` 滑坠）、`DMD-cliffline-cable` 的硬掰分支（`w2` 稳住 / `w1` 翻落）。前者算的是“我下得去吗”，后者算的是“索会不会一下放到底”，代价不同但写法一致。
- `NOD-cliffline-load` 故意**不给选择**：它是“慢慢放索”的落点，只负责把画面交出来（车斗滑到棚顶齐眉、铁牌只剩两个数字），然后进结算。T3 的 DMD 上限是 3 个，再加第四个口只会把“深入还是退出”的节奏打散——这里要的是松一口气，不是再赌一次。
- 惩罚用 `EFT-wound` 而不是冻伤：滚下碎石坡是被石头撞停的，伤口对得上；冻伤留给真正在雪里躺久了的事件。同一故事里两次滑落共用一个 `STL-cliffline-fall`，只用 health / bodyTemp 的数值差别区分深浅。
- 奖励只给现场真实存在的东西：断口边的钢索头、篷布、枕木碎木；绞盘棚的工具包、燃料、垫索破布；车斗的方木、备用索头、油布裹的罐头。没有凭空出现的补给，崖底不是补给点。
- 不写时间推进：整条线没有歇脚、过夜、干等和时间流逝的模块或结算；昼夜权重仍都是 1。
- 现场不出现人，也不解释运材线为什么停、谁换过索没换完；“物是人非”只由踩实的雪、绕反的绳印、只剩两个数字的铁牌暗示。
- 强制槽只收本模块 `tempCards`：三个 demand 的槽 0 都只列本模块临时动作牌；物品只出现在 `DMD-cliffline-line` 槽 1 的可选位。
- 卡面状态：入口卡 `EVT-cliffline` 是原提案已有的待做卡；内部节点卡 `EVT-cliffline-cradle`、`EVT-cliffline-shed`、`EVT-cliffline-load` 是本次新增的 NOD 卡缺口，当前都不存在，不要当成已落库卡面。卡面标题取 NOD 中文名，卡面描述取节点正文原文。

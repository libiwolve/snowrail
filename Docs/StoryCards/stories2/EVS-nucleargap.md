# EVS-nucleargap 核坑断线

> **复杂度** T3 纵深｜**入口** `NOD-nucleargap-find`｜**基础** 1（未平衡提案值，原样保留）｜**时段** Day 1 / Night 1（未平衡）｜**天气** all 1（未平衡）｜**区域** all 1（未平衡）｜**地图依据** `hazard:NuclearGap`｜**Vars** `story.gapRead = 0`｜**模块** 12
>
> 一句话：铁路在核坑边断了，对面那截还在；是只捡坑缘的散件就走，还是顺着坑壁的旧线台摸过去，看看那辆歪在坑沿上的工程守车里还剩什么？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-nucleargap-find<br/>核坑断线<br/>EVT-nucleargap"]:::node
    D1{{"DMD-nucleargap-rim<br/>先看断面还是直接下去<br/>临时牌 ×4"}}:::demand
    N2["NOD-nucleargap-cut<br/>坑壁上的旧线台<br/>卡面 EVT-nucleargap-cut"]:::node
    D2{{"DMD-nucleargap-cross<br/>顺线台还是走碎石埂<br/>槽 0 动作 + 槽 1 绳索"}}:::demand
    N3["NOD-nucleargap-far<br/>对面的残轨<br/>卡面 EVT-nucleargap-far"]:::node
    D3{{"DMD-nucleargap-cab<br/>守车、线箱还是回头<br/>槽 0 动作 + 槽 1 工具"}}:::demand
    N4["NOD-nucleargap-line<br/>线路的去向<br/>卡面 EVT-nucleargap-line"]:::node
    S1("STL-nucleargap-rim<br/>坑缘的散件<br/>奖励 0~2"):::settle
    S2("STL-nucleargap-cab<br/>守车里的东西<br/>奖励 0~2"):::settle
    S3("STL-nucleargap-line<br/>线箱与路基上的散件<br/>奖励 0~2"):::settle
    S4("STL-nucleargap-mile<br/>里程标的铜牌<br/>奖励 0~1"):::settle
    S5("STL-nucleargap-slide<br/>滑进坑壁<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"蹲下看断面 / gapRead = 1, bodyTemp -2"| N2
    D1 -->|"抓着断轨直接下 / health -5"| N2
    D1 -->|"只捡坑缘的"| S1
    D1 -->|"离开"| E1
    N2 --> D2
    D2 -->|"顺着旧线台摸过去（gapRead = 1）/ satiety -4"| N3
    D2 -->|"顺着旧线台走到压掉的半截（gapRead = 0）"| E1
    D2 -->|"拴着绳走碎石埂 / health -4"| N3
    D2 -->|"走碎石埂 · 踩稳 w2 / health -8, bodyTemp -2"| N3
    D2 -->|"走碎石埂 · 埂塌 w1"| S5
    D2 -->|"退回坑缘"| E1
    N3 --> D3
    D3 -->|"用工具撬开侧门 / satiety -3"| S2
    D3 -->|"徒手掰开门缝 / health -8"| S2
    D3 -->|"把车门抬正 · 撑住 w2 / health -6"| S2
    D3 -->|"把车门抬正 · 车身往下沉 w1"| S5
    D3 -->|"拆倒杆上的线箱 / satiety -2"| S3
    D3 -->|"只捡路基上的散件"| S3
    D3 -->|"顺着对面的线路往里走"| N4
    D3 -->|"退回坑缘"| E1
    N4 --> S4
    S1 --> E1
    S2 --> E1
    S3 --> E1
    S4 --> E1
    S5 --> E1
```

## 节点正文

- `NOD-nucleargap-find`「核坑断线」：铁路在核坑边中断，远侧仍能辨认原来的线路。这侧的路基到坑沿就没了，最后三根枕木连着钢轨探进空里，道砟被冲击波推开，堆成一道斜着滑进坑壁的灰黑坡。坑是对穿的，坑壁上的土烧成了带亮面的硬壳，坑底黑着，看不出深浅。对面那截路基还在，轨面比这侧低一点，顺着坑沿往远处拐，绕过一道垭口就看不见了。坑沿外侧歪着一根里程标，白漆被崩掉一半。
- `DMD-nucleargap-rim`「先看断面还是直接下去」：坑沿的雪被踩塌过一层，不是你踩的。踩塌的地方正好在断头旁边，下面是一段还挂在壁上的旧路基台，台面窄得只够一个人侧身。你是蹲下去把断面和对面看明白，还是抓着悬着的断轨直接下到那段台子上？
- `NOD-nucleargap-cut`「坑壁上的旧线台」：你站在一段还挂在坑壁上的旧路基台上。脚下只有一层薄雪和碎道砟，台子往两侧各断一次；往对面那一侧一直伸进坑壁里，被崩下来的土压掉半截，压掉的那段下面看不见还搭不搭得住。碎石埂从你这侧的坑沿斜着插下去，在中段断开，断口下是空的。风从坑底往上灌，带着一点焦土的味道。
- `DMD-nucleargap-cross`「顺线台还是走碎石埂」：旧线台一直往对面伸，被崩土压掉的那半截能不能过人只有走近才知道；碎石埂能走，可它在半空断开，最后一跃要自己算。你是顺着旧线台摸过去，还是走碎石埂？退回去也就是几步。
- `NOD-nucleargap-far`「对面的残轨」：你落在对面的路肩上，回头才看见刚才踩的那段台子底下全是空的。这边的轨还是直的，枕木埋在雪里，路基比那侧完整得多。一排通信杆被冲击波朝同一个方向推倒，线还挂在两根倒杆之间，最低处离坑沿不到一人高。路基外侧侧翻着一辆工程守车，一半悬在坑沿上，车身压在碎石上，车门被撑开一条缝，门轴锈死了。
- `DMD-nucleargap-cab`「守车、线箱还是回头」：从门缝能看见一只翻倒的工具柜和一只扣着的箱子，车身越低越往坑那边沉。线箱挂在倒杆的横担上，扣盖是活的。你是撬开守车的侧门、把车门抬正、拆线箱，还是只捡路基上散着的东西？
- `NOD-nucleargap-line`「线路的去向」：你顺着还直的那段轨往里走了一小段。路基完整，枕木缝里的雪是平的，没人踩过；里程标歪在路基外侧，铜牌上的数字被风吹得发亮。线路绕过垭口就看不见了，风把对面坑沿的雪吹成一条横着的白线。
- `STL-nucleargap-rim`「坑缘的散件」：你没下去，只在坑缘的碎道砟里翻：几颗松动的道钉、一段弯掉的钢轨头、几块被崩开又冻硬的破布。坑底的冷风从下往上灌，你翻完就把手插回袖子里。
- `STL-nucleargap-cab`「守车里的东西」：门只开了一条能伸进胳膊的缝。里面是一只还扣得上的工具包、一只急救包、两罐没冻透的罐头。地板斜着，东西都堆在低的一侧；你把够得着的塞进内袋，没敢在里面多停。
- `STL-nucleargap-line`「线箱与路基上的散件」：线箱里是一小卷还完好的铜线、一张折成四折的线路检修单；路基边散着几颗道钉和几块裁好的布。铜线的两端被人松过，没接回去。
- `STL-nucleargap-mile`「里程标的铜牌」：里程标的木杆冻裂了，铜牌还能拧下来；杆座上压着两颗道钉，锈得只能用布包着。你把牌子翻过来看，背面的字比正面磨得更干净。
- `STL-nucleargap-slide`「滑进坑壁」：碎石在你脚下整片错开，你顺着坑壁滑下去，又被半截崩土挡住。守车的车身在你头顶沉了一下，锈死的门轴发出很长的一声。你爬回来的时候，外套里灌满了灰黑色的碎石。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-nucleargap-find` | node | 卡面 `EVT-nucleargap`（核坑断线） | → `DMD-nucleargap-rim` |
| `DMD-nucleargap-rim` | demand | 临时牌 `ACT-check` / `ACT-descend` / `ACT-take` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 蹲下看断面（`slot0=="ACT-check"`）→ `NOD-nucleargap-cut`（`story.gapRead=1`、bodyTemp -2）；抓着断轨直接下（`slot0=="ACT-descend"`）→ `NOD-nucleargap-cut`（health -5）；只捡坑缘的东西（`slot0=="ACT-take"`）→ `STL-nucleargap-rim`；离开（`slot0=="ACT-leave"`）→ 结束；兜底 → 结束 |
| `NOD-nucleargap-cut` | node | 卡面 `EVT-nucleargap-cut`（坑壁上的旧线台） | → `DMD-nucleargap-cross` |
| `DMD-nucleargap-cross` | demand | 临时牌 `ACT-follow` / `ACT-climb` / `ACT-back`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-rope` | 顺着旧线台摸过去（`slot0=="ACT-follow" && story.gapRead==1`）→ `NOD-nucleargap-far`（satiety -4）；顺着旧线台走到压掉的半截（`slot0=="ACT-follow" && story.gapRead!=1`）→ 结束（走到被崩土压掉的半截，过不去，退回）；拴着绳走碎石埂（`slot0=="ACT-climb" && slot1=="ITM-rope"`）→ `NOD-nucleargap-far`（health -4）；走碎石埂 · 踩稳 `w2`（`slot0=="ACT-climb" && slot1!="ITM-rope"`）→ `NOD-nucleargap-far`（health -8、bodyTemp -2）；走碎石埂 · 埂塌 `w1`（`slot0=="ACT-climb" && slot1!="ITM-rope"`）→ `STL-nucleargap-slide`（health -20、bodyTemp -4）；退回坑缘（`slot0=="ACT-back"`）→ 结束；兜底 → 结束 |
| `NOD-nucleargap-far` | node | 卡面 `EVT-nucleargap-far`（对面的残轨） | → `DMD-nucleargap-cab` |
| `DMD-nucleargap-cab` | demand | 临时牌 `ACT-pry` / `ACT-open` / `ACT-strip` / `ACT-take` / `ACT-move` / `ACT-back`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-toolkit` | 用工具撬开侧门（`slot0=="ACT-pry" && slot1=="ITM-toolkit"`）→ `STL-nucleargap-cab`（satiety -3）；徒手掰开门缝（`slot0=="ACT-pry" && slot1!="ITM-toolkit"`）→ `STL-nucleargap-cab`（health -8）；把车门抬正 · 撑住 `w2`（`slot0=="ACT-open"`）→ `STL-nucleargap-cab`（health -6）；把车门抬正 · 车身往下沉 `w1`（`slot0=="ACT-open"`）→ `STL-nucleargap-slide`（health -18、bodyTemp -4）；拆倒杆上的线箱（`slot0=="ACT-strip"`）→ `STL-nucleargap-line`（satiety -2）；只捡路基上的散件（`slot0=="ACT-take"`）→ `STL-nucleargap-line`；顺着对面的线路往里走（`slot0=="ACT-move"`）→ `NOD-nucleargap-line`；退回坑缘（`slot0=="ACT-back"`）→ 结束；兜底 → 结束 |
| `NOD-nucleargap-line` | node | 卡面 `EVT-nucleargap-line`（线路的去向） | → `STL-nucleargap-mile` |
| `STL-nucleargap-rim` | settlement | 奖励 `ITM-spike`、`ITM-scrap`、`ITM-cloth`（0~2） | → 结束 |
| `STL-nucleargap-cab` | settlement | 奖励 `ITM-toolkit`、`ITM-medkit`、`ITM-canned-food`（0~2） | → 结束 |
| `STL-nucleargap-line` | settlement | 奖励 `ITM-map-fragment`、`ITM-scrap`、`ITM-cloth`（0~2） | → 结束 |
| `STL-nucleargap-mile` | settlement | 奖励 `ITM-nameplate`、`ITM-spike`（0~1） | → 结束 |
| `STL-nucleargap-slide` | settlement | 惩罚 `EFT-wound`（1~1） | → 结束 |

## 卡牌

事件 `EVT-nucleargap`（核坑断线）、`EVT-nucleargap-cut`（坑壁上的旧线台）、`EVT-nucleargap-far`（对面的残轨）、`EVT-nucleargap-line`（线路的去向）｜动作 `ACT-check`（检查 / 观察 / 探路）、`ACT-descend`（下到）、`ACT-take`（拿走 / 收下）、`ACT-leave`（离开）、`ACT-follow`（慢跟）、`ACT-climb`（攀爬）、`ACT-back`（退回）、`ACT-pry`（撬）、`ACT-open`（打开）、`ACT-strip`（拆零件）、`ACT-move`（往里走）｜物品 `ITM-rope`（绳索；手牌判定）、`ITM-toolkit`（工具包；手牌判定 + 奖励）、`ITM-spike`（道钉）、`ITM-scrap`（废铁）、`ITM-cloth`（破布）、`ITM-medkit`（急救包）、`ITM-canned-food`（罐头）、`ITM-map-fragment`（地图残页）、`ITM-nameplate`（铭牌）｜惩罚 `EFT-wound`（伤口）

## 设计备注

- 保留项：ID `EVS-nucleargap`、中文名「核坑断线」、入口 `NOD-nucleargap-find`、入口卡 `EVT-nucleargap`、卡面标题「核坑断线」、地图依据 `hazard:NuclearGap`、提案描述「铁路在核坑边中断，远侧仍能辨认原来的线路。」（作为入口节点首句原样保留）、权重（基础 1、昼夜 1/1、天气 all 1、区域 all 1）全部原样保留，未重新平衡。原提案里的「没有 JSON / 卡面 / 回应 / 结算」状态由本文档取代，其余提案字段不作改判。
- 地图依据 `hazard:NuclearGap` 在本设计里落成**被炸断的战前运输线**：铁路在一处对穿的核坑边中断，这侧只剩最后三根悬在坑沿上的枕木，对面那截路基完整、轨面继续往垭口方向拐。坑两侧的线路几何都保留，故事不造一条只为弹坑到此结束的轨道；对面线路通向哪里只写「绕过垭口就看不见了」，不给地名、不给终点。
- T3 结构：12 个模块 = 4 个 NOD（入口 / 坑壁旧线台 / 对面的残轨 / 线路的去向）+ 3 个 DMD（坑缘、过坑、守车）+ 5 个结算（坑缘散件、守车、线箱、铜牌、滑落）。
- 第一个结构是**状态门槛**：`story.gapRead` 只在「蹲下看断面」时置 1。看过的人知道坑壁的旧线台一直连到对面、被崩土压掉的那半截底下还搭得住，于是 `DMD-nucleargap-cross` 里的「顺着旧线台摸过去」是一次确定消耗 `satiety -4`；没看过的人根本不知道那条台子通到哪，硬走只会走到被崩土压掉的半截就过不去（「走到压掉的半截」→ 结束，不没收已有的东西），剩下的办法是碎石埂——带绳 `health -4`，不带绳就是 `w2/w1`。
- 第二个结构是**同条件两条出口的风险**，不引入随机数：走碎石埂（无绳）是「踩稳 `w2` / 埂塌 `w1`」，把车门抬正是「撑住 `w2` / 车身往下沉 `w1`」，两条出口条件完全一样。失败共用一个 `STL-nucleargap-slide`，只改 health / bodyTemp 的量，不为两种摔法各建结算。
- 第三个结构是**「深入还是退出」**：`DMD-nucleargap-cross` 的「退回坑缘」是在**已经看见对面**之后退出——什么也不拿，但也不赌；`DMD-nucleargap-cab` 的「退回坑缘」是在**守车东西已经到手**之后退出，退出不没收已有结算。两处退出让玩家自己判断「值不值得再往前一步」，退出不等于失败。
- 绳索和工具包都只在**可选槽 1**，不是过关条件：绳把碎石埂从赌变成一次确定的 `health -4`，工具包把守车门从赌变成一次确定的 `satiety -3`；撬门没带工具也能徒手掰开一条缝，只是 `health -8`。工具省的是代价，不是门槛。强制槽只收本模块 `tempCards`，全篇不存在「必带某物才能过」。
- `NOD-nucleargap-line` 故意**不给选择**：它是「顺着对面线路往里走」的落点，只负责把「这条线原来是有去处的」交出来（完整路基、没人踩过的雪、被风吹亮的铜牌），然后进结算。T3 的 DMD 上限是 3 个，这里再加一个口会把「深入还是退出」的节奏打散。
- 奖励只给现场真实存在的东西：坑缘是松动的道钉、弯掉的轨头、冻硬的破布；守车里是工具包、急救包、罐头；线箱里是铜线、线路检修单和路基边的道钉破布；里程标上是铜牌和两颗道钉。不给煤、燃料、御寒衣物、绳索——这是一处断线的工程车与线箱，不是补给点。
- **辐射仍是未模拟项**：地图记录的 `radiationStatus=NotSimulated` 不被剧情推翻。本故事不写剂量数字、不写风向扩散、不写水源或聚落失效，也不把 `EFT-poison` 借来冒充辐射；坑缘的 `health` / `bodyTemp` 只表达在焦土风口上站久、抓断轨下坡的体力与寒冷代价，`EFT-wound` 只结算滑落这一下机械伤害。
- **不下坑底**：活动范围只到坑壁上的旧线台和对面路肩，坑底始终「黑着，看不出深浅」，不写井下、地道或任何可进入的地下内容；也不解释这处坑是哪一天炸的、原本运什么。
- 与相邻故事的分工：核坑**军址地表**（围网、井口、检修箱）归 `EVS-nuclearruin`；落石与涵洞归 `EVS-rockfall`；崖口与绞盘棚归 `EVS-cliffline`。本故事只写「线断在坑边、对面还有线」这一段，不复述围网井口，也不写绞盘、涵洞、雪崩。
- 现场不出现人，也不解释里程标为什么歪、铜线为什么被松开没接回去；「物是人非」只由踩塌的坑沿雪、悬在坑沿的守车、松开的铜线和没踩过的对面路基暗示。
- 不写时间推进：整条线没有歇脚、过夜、干等或时间流逝的模块与结算；三个 demand 都不含时间字段，昼夜权重仍都是 1。
- 卡面状态：入口卡 `EVT-nucleargap` 是原提案已有的待做卡；内部节点卡 `EVT-nucleargap-cut`、`EVT-nucleargap-far`、`EVT-nucleargap-line` 是本次新增的 NOD 卡缺口，当前都不存在，不要当成已落库卡面。卡面标题取 NOD 中文名，卡面描述取节点正文原文；不复用入口卡给内部 NOD。

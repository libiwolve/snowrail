# EVS-rockfall 落石断线

> **复杂度** T3 纵深｜**入口** `NOD-rockfall-find`｜**基础** 1（未平衡提案值，原样保留）｜**时段** Day 1 / Night 1（未平衡）｜**天气** all 1（未平衡）｜**区域** all 1（未平衡）｜**地图依据** `hazard:Landslide`｜**Vars** `story.slopeRead = 0`
>
> 一句话：落石压断了山地支线，断口两侧仍留着旧轨；是撬一段轨就走，还是从涵洞钻到对面那间巡道棚？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-rockfall-find<br/>落石断线<br/>EVT-rockfall"]:::node
    D1{{"DMD-rockfall-assess<br/>先看坡还是先上石堆<br/>临时牌 ×3"}}:::demand
    N2["NOD-rockfall-cut<br/>断口<br/>卡面 EVT-rockfall-cut"]:::node
    D2{{"DMD-rockfall-cut<br/>撬轨还是挖洞<br/>槽 0 动作 + 槽 1 工具"}}:::demand
    N3["NOD-rockfall-culvert<br/>涵洞口<br/>卡面 EVT-rockfall-culvert"]:::node
    D3{{"DMD-rockfall-through<br/>钻进去还是翻过去<br/>槽 0 动作 + 槽 1 提灯"}}:::demand
    N4["NOD-rockfall-far<br/>断口另一侧<br/>卡面 EVT-rockfall-far"]:::node
    S1("STL-rockfall-rail<br/>从断口撬下来的<br/>奖励 0~2"):::settle
    S2("STL-rockfall-shed<br/>巡道棚里<br/>奖励 0~2"):::settle
    S3("STL-rockfall-slide<br/>石堆又滑了一次<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"沿坡脚看一遍 / slopeRead = 1, bodyTemp -2"| N2
    D1 -->|"直接翻上石堆 / health -4"| N2
    D1 -->|"离开"| E1
    N2 --> D2
    D2 -->|"认准吃劲的那块撬 / satiety -2"| S1
    D2 -->|"直接下手 · 成功 w2"| S1
    D2 -->|"直接下手 · 二次滑落 w1"| S3
    D2 -->|"用工具挖洞口 / satiety -4"| N3
    D2 -->|"徒手挖 · 清出洞口 w2"| N3
    D2 -->|"徒手挖 · 碎石又塌 w1"| S3
    D2 -->|"退回坡下"| E1
    N3 --> D3
    D3 -->|"打灯钻进去 / bodyTemp -2"| N4
    D3 -->|"摸黑钻进去 / health -6, bodyTemp -4"| N4
    D3 -->|"翻石堆 · 看过坡面 / health -4, bodyTemp -4"| N4
    D3 -->|"翻石堆 · 只知道大概 / health -10, bodyTemp -6"| N4
    D3 -->|"退回坡下"| E1
    N4 --> S2
    S1 --> E1
    S2 --> E1
    S3 --> E1
```

## 节点正文

- `NOD-rockfall-find`「落石断线」：落石压断了山地支线，断口两侧仍留着旧轨。石堆从坡上一直铺到轨面，最大的一块比车头还高，石头缝里露出半截砸断的枕木，斜坡上还挂着几道新刮出来的深色沟。
- `DMD-rockfall-assess`「先看坡还是先上石堆」：石堆上缘还在往下掉小石子，坡面被刮出一整片深色。你是沿坡脚先看一遍，还是直接翻上石堆？
- `NOD-rockfall-cut`「断口」：枕木被砸成两段，钢轨一头翘起、一头压进碎石里。断口下缘露出一圈石砌的旧涵洞边，坡上那几道沟正好对着它。
- `DMD-rockfall-cut`「撬轨还是挖洞」：翘起的那段钢轨还能当撬棍使，涵洞口的碎石用手也挖得开。石堆上缘的小石子还在滚。
- `NOD-rockfall-culvert`「涵洞口」：涵洞口半埋在碎石里，内壁是旧石砌的，往里能看见一点灰白的光。水已经冻住，冰面比洞口低一截，够一个人侧身过去。
- `DMD-rockfall-through`「钻进去还是翻过去」：洞里黑着，只看得见两三步远。石堆上也有能落脚的棱角，翻过去就是对面那段轨。
- `NOD-rockfall-far`「断口另一侧」：这边的轨还是直的，轨枕没被砸过。轨旁立着一间巡道工的小棚，半个屋顶被落石压塌，门斜挂在门框上，里面有一只工具柜和一圈盘好的绳。
- `STL-rockfall-rail`「从断口撬下来的」：你把翘起的那段钢轨撬松，道钉一颗颗起出来，锈得只能用布包着；碎石缝里还卡着两段断链和一根能用的铁条。
- `STL-rockfall-shed`「巡道棚里」：工具柜门一拉就掉，里面有一只提灯、一圈还完好的绳、一只急救包和几块裁好的布。墙上钉着巡道日期表，最后一行是铅笔写的，笔迹停在半空。
- `STL-rockfall-slide`「石堆又滑了一次」：你脚下先是一沉，然后整片碎石跟着往下错。冰凉的石头刮过小腿，你被冲到断口下缘，手里只剩半块碎木。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-rockfall-find` | node | 卡面 `EVT-rockfall`（落石断线） | → `DMD-rockfall-assess` |
| `DMD-rockfall-assess` | demand | 临时牌 `ACT-check` / `ACT-climb` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 沿坡脚看一遍（`slot0=="ACT-check"`）→ `NOD-rockfall-cut`（`story.slopeRead=1`、bodyTemp -2）；直接翻上石堆（`slot0=="ACT-climb"`）→ `NOD-rockfall-cut`（health -4）；离开 → 结束；兜底 → 结束 |
| `NOD-rockfall-cut` | node | 卡面 `EVT-rockfall-cut`（断口） | → `DMD-rockfall-cut` |
| `DMD-rockfall-cut` | demand | 临时牌 `ACT-pry` / `ACT-dig` / `ACT-back`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-toolkit` | 认准吃劲的那块撬（`slot0=="ACT-pry" && story.slopeRead==1`）→ `STL-rockfall-rail`（satiety -2）；直接下手 · 成功 `w2`（`slot0=="ACT-pry" && story.slopeRead!=1`）→ `STL-rockfall-rail`（health -5）；直接下手 · 二次滑落 `w1`（同条件）→ `STL-rockfall-slide`（health -18、bodyTemp -4）；用工具挖洞口（`slot0=="ACT-dig" && slot1=="ITM-toolkit"`）→ `NOD-rockfall-culvert`（satiety -4）；徒手挖 · 清出洞口 `w2`（`slot0=="ACT-dig" && slot1!="ITM-toolkit"`）→ `NOD-rockfall-culvert`（health -6）；徒手挖 · 碎石又塌 `w1`（同条件）→ `STL-rockfall-slide`（health -16、bodyTemp -4）；退回坡下（`slot0=="ACT-back"`）→ 结束；兜底 → 结束 |
| `NOD-rockfall-culvert` | node | 卡面 `EVT-rockfall-culvert`（涵洞口） | → `DMD-rockfall-through` |
| `DMD-rockfall-through` | demand | 临时牌 `ACT-enter` / `ACT-climb` / `ACT-back`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-lantern` | 打灯钻进去（`slot0=="ACT-enter" && slot1=="ITM-lantern"`）→ `NOD-rockfall-far`（bodyTemp -2）；摸黑钻进去（`slot0=="ACT-enter" && slot1!="ITM-lantern"`）→ `NOD-rockfall-far`（health -6、bodyTemp -4）；翻石堆 · 看过坡面（`slot0=="ACT-climb" && story.slopeRead==1`）→ `NOD-rockfall-far`（health -4、bodyTemp -4）；翻石堆 · 只知道大概（`slot0=="ACT-climb" && story.slopeRead!=1`）→ `NOD-rockfall-far`（health -10、bodyTemp -6）；退回坡下（`slot0=="ACT-back"`）→ 结束；兜底 → 结束 |
| `NOD-rockfall-far` | node | 卡面 `EVT-rockfall-far`（断口另一侧） | → `STL-rockfall-shed` |
| `STL-rockfall-rail` | settlement | 奖励 `ITM-spike`、`ITM-scrap`（0~2） | → 结束 |
| `STL-rockfall-shed` | settlement | 奖励 `ITM-lantern`、`ITM-rope`、`ITM-medkit`、`ITM-cloth`（0~2） | → 结束 |
| `STL-rockfall-slide` | settlement | 惩罚 `EFT-wound`（1~1） | → 结束 |

## 卡牌

事件 `EVT-rockfall`（落石断线）、`EVT-rockfall-cut`（断口）、`EVT-rockfall-culvert`（涵洞口）、`EVT-rockfall-far`（断口另一侧）｜动作 `ACT-check`（检查 / 观察 / 探路）、`ACT-climb`（攀爬）、`ACT-leave`（离开）、`ACT-pry`（撬）、`ACT-dig`（挖）、`ACT-back`（退回）、`ACT-enter`（进入 / 深入）｜物品 `ITM-toolkit`（工具包；手牌判定）、`ITM-lantern`（提灯；手牌判定 + 奖励）、`ITM-spike`（道钉）、`ITM-scrap`（废铁）、`ITM-rope`（绳索）、`ITM-medkit`（急救包）、`ITM-cloth`（破布）｜惩罚 `EFT-wound`（伤口）

## 设计备注

- 保留项：ID `EVS-rockfall`、中文名「落石断线」、入口 `NOD-rockfall-find`、地图依据 `hazard:Landslide`、提案描述「落石压断了山地支线，断口两侧仍留着旧轨。」（作为入口节点首句原样保留）、权重（基础 1、昼夜 1/1、天气 all 1、区域 all 1）全部不变，未重新平衡。原提案里的“没有 JSON / 卡面 / 回应 / 结算”状态由本文档取代，其余提案字段不作改判。
- T3 的第一个结构是**状态驱动的坡面读数**：`story.slopeRead` 只在“沿坡脚看一遍”这条线上置 1，代表你看清了坡上那几道沟对着涵洞、哪块石头吃劲。它同时供两处使用——断口撬轨时是稳定出口（`satiety -2`），翻石堆时是低成本出口（`health -4` 而不是 `-10`）。没看过的人不是不能过，只是每次都要多付一截。
- 第二个结构是**同一条件下的 w2/w1 风险**：不看坡就撬、徒手挖洞口，各有两条出口，条件完全相同，只差一个 `w`；没有随机数、没有新机制，也不用“过了/没过”的第二种动作牌。失败统一走 `STL-rockfall-slide`，只改 health / bodyTemp 的量，不为两种塌法各建一个结算。
- 第三个结构是**“深入还是退出”**：`NOD-rockfall-culvert` 之后只有三条路——打灯钻洞、摸黑钻洞、翻石堆过去，另加 `ACT-back` 直接退出。退出不没收已拿到的东西（撬过轨的人这时已经结算过），但也不给对面棚里的奖励；玩家要自己判断“洞里那点光值不值得”。
- 洞里的代价用**确定性强弱**而不是风险表达：有灯 `bodyTemp -2`，没灯 `health -6 / bodyTemp -4`。提灯在这里既可能是手牌（自带），也可能是对面的奖励——先钻过去的人才拿得到，形成一次“这次没带、下次记得”的记忆，不做循环回路。
- 强制槽只收本模块 `tempCards`：三个 demand 的槽 0 都只列本模块临时动作牌；槽 1 只做可选 `ITM-*`（工具包 / 提灯），不写“必须带工具才能过”——工具只是把赌注换成一次确定的 `satiety`。
- 奖励只给现场真实存在的东西：断口给撬下来的道钉、废铁、断链；巡道棚给提灯、绳、急救包和裁好的布。不给煤、燃料或罐头——这是山地支线的一处巡道点，不是补给站。
- 不写时间推进：整条线没有歇脚、过夜、干等或时间流逝的模块与结算；四个 demand 都不含时间字段，昼夜权重仍都是 1。
- 现场不出现人；“物是人非”只由砸断的枕木、坡上的新沟、停在一半的巡道日期表暗示。不解释这段支线原来运什么，也不解释落石是哪天塌的。
- 卡面状态：入口卡 `EVT-rockfall` 是原提案已有的待做卡；内部节点卡 `EVT-rockfall-cut`、`EVT-rockfall-culvert`、`EVT-rockfall-far` 是本次新增缺口，当前都不存在，不要当成已落库卡面。卡面标题取 NOD 中文名，卡面描述取节点正文原文。

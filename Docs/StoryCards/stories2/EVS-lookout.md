# EVS-lookout 林区旧瞭望塔

> **复杂度** T1 基础｜**入口** `NOD-lookout-find`｜**基础** 1（未平衡提案值）｜**时段** Day 1 / Night 1（未平衡）｜**天气** all 1（未平衡）｜**区域** all 1（未平衡）｜**地图依据** `trace:forest-lookout`｜**Vars** 无
>
> 一句话：缺顶的观察台立在林子上头，断梯只剩一边，塔下那块旧索引板还刻着年份——爬上去看一眼，还是先读板？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-lookout-find<br/>塔下<br/>EVT-lookout"]:::node
    D1{{"DMD-lookout-climb<br/>断梯<br/>槽 0 动作 + 槽 1 绳索"}}:::demand
    N2["NOD-lookout-top<br/>缺顶观察台<br/>卡面 EVT-lookout-top"]:::node
    S1("STL-lookout-plate<br/>索引板<br/>奖励 0~2"):::settle
    S2("STL-lookout-fall<br/>踏板断了<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"爬 · 有绳 / bodyTemp -2"| N2
    D1 -->|"爬 · 上去 w2 / health -3, bodyTemp -2"| N2
    D1 -->|"爬 · 踏板断 w1 / health -12, bodyTemp -4"| S2
    D1 -->|"读索引板 / bodyTemp -1"| S1
    D1 -->|"离开"| E1
    N2 -->|"看一眼林子 / spirit +3"| E1
    S1 --> E1
    S2 --> E1
```

## 节点正文

- `NOD-lookout-find`「塔下」：林地高处留着缺顶观察台和断梯，旧索引板立在塔下。板面糊了大半雪，只剩几行用刀刻出来的年份和缩写，字口已经发黑。
- `DMD-lookout-climb`「断梯」：梯子底下两级还在，再往上只剩一边的侧梁，踏板少了一小半。爬、读板，还是走？
- `NOD-lookout-top`「缺顶观察台」：台顶没有棚，四根立柱断了两根，底板还在。从这里能看见整片林子的树梢，以及一条被雪压平的旧小道。风比下面大得多。
- `STL-lookout-plate`「索引板」：你抹开板面的雪，从钉孔底下摸出几样压在板后的东西——一张卷起来的旧图、几块废铁、一块缠着线头的布。
- `STL-lookout-fall`「踏板断了」：你踩上去的那块踏板先是沉了一下，然后整块翻下去。你顺着侧梁滑了一段，最后落在塔下的雪堆上。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-lookout-find` | node | 卡面 `EVT-lookout` | → `DMD-lookout-climb` |
| `DMD-lookout-climb` | demand | 临时牌 `ACT-climb` / `ACT-read` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-rope` | 爬 · 有绳（`slot0=="ACT-climb" && slot1=="ITM-rope"`）→ `NOD-lookout-top`（bodyTemp -2）；爬 · 上去 `w2`（`slot0=="ACT-climb" && slot1!="ITM-rope"`）→ `NOD-lookout-top`（health -3、bodyTemp -2）；爬 · 踏板断 `w1`（同条件）→ `STL-lookout-fall`（health -12、bodyTemp -4）；读索引板（`slot0=="ACT-read"`）→ `STL-lookout-plate`（bodyTemp -1）；离开 → 结束；兜底 → 结束 |
| `NOD-lookout-top` | node | 卡面 `EVT-lookout-top` | 看一眼林子 → 结束（spirit +3） |
| `STL-lookout-plate` | settlement | 奖励 `ITM-map-fragment`、`ITM-scrap`、`ITM-cloth`（0~2） | → 结束 |
| `STL-lookout-fall` | settlement | 惩罚 `EFT-wound`（1~1） | → 结束 |

## 卡牌

事件 `EVT-lookout`（林区旧瞭望塔）、`EVT-lookout-top`（缺顶观察台）｜动作 `ACT-climb`（攀爬）、`ACT-read`（读）、`ACT-leave`（离开）｜物品 `ITM-rope`（绳索；手牌判定）、`ITM-map-fragment`（地图残页）、`ITM-scrap`（废铁）、`ITM-cloth`（破布）｜惩罚 `EFT-wound`（伤口）

## 设计备注

- 这是 T1 的“一小段垂直空间”：塔下、断梯、台顶三处，只有 5 个模块。入口一次性把观察台、断梯和索引板三样东西摆出来，玩家不用记路线，只需要决定“往上还是往下”。
- 风险只有一条，用同条件 `slot0=="ACT-climb"` 的 `w2/w1` 两条出口表示，不用随机数：`w2` 上去（health -3、bodyTemp -2），`w1` 踏板断（health -12、bodyTemp -4 并吃 `EFT-wound`）。带 `ITM-rope` 的人可以把梯子绑在侧梁上，完全绕过这条风险，但绳索不消耗，所以这是一次“带没带”的差别，不是运气。
- 索引板是塔下就能读的信息出口，不走风险：读板拿到 `ITM-map-fragment` 这一类东西，也顺便交代这块板是谁钉的。它和爬塔是两条平行的收益路线，不会互相锁死——没绳、血少的玩家读板就走，也拿得到东西。
- 台顶不设第二个 DMD，是因为 T1 需要一个明确的收束点：爬上去之后只剩“看一眼林子”（`spirit +3`）。塔顶没有战利品，奖励都压在塔下，避免“爬到顶才发现白爬”。
- 出发前血量低、又没带绳，是这条事件最难受的处境：`w1` 的 health -12 叠加 `EFT-wound` 足够把一次绕路变成事故。这是留给玩家判断的，不加额外的强制门槛。
- 权重照原提案保留（基础 1、昼夜 1/1、天气 all 1、区域 all 1），本轮只补设计不做平衡；地图依据仍是 `trace:forest-lookout`，不新增地点规则。
- `EVT-lookout-top` 是内部 NOD 卡，目前不存在，属于待补卡；入口卡 `EVT-lookout` 不复用给内部节点。本文件只有设计，没有 EventStory JSON、卡面和结算数据，也不在事件里推进时间。

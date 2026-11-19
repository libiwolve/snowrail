# EVS-emptycart 被搬空的弃车

> **复杂度** T1 基础｜**入口** `NOD-emptycart-find`｜**基础** 1（提案未平衡值，原样保留）｜**时段** Day 1 / Night 1｜**天气** all 1｜**区域** all 1｜**地图依据** `trace:abandoned-cart`｜**Vars** 无
>
> 一句话：一辆缺轮的货车斗歪在雪里，空箱码得整整齐齐——货是被人搬走的，不是被抢的。看、拆，还是走？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-emptycart-find<br/>被搬空的弃车<br/>EVT-emptycart"]:::node
    D1{{"DMD-emptycart-search<br/>先动哪里<br/>槽 0 动作 + 槽 1 工具"}}:::demand
    N2["NOD-emptycart-bed<br/>车斗底下<br/>卡面 EVT-emptycart-bed"]:::node
    S1("STL-emptycart-relic<br/>车斗底下的零碎<br/>奖励 0~2"):::settle
    S2("STL-emptycart-pinch<br/>冻铁粘手<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"检查车斗 / bodyTemp -2"| N2
    D1 -->|"拆车架 + 工具包 / satiety -4"| S1
    D1 -->|"拆车架 · 拆开 w2 / health -5"| S1
    D1 -->|"拆车架 · 粘手 w1"| S2
    D1 -->|"离开"| E1
    N2 --> S1
    S1 --> E1
    S2 --> E1
```

## 节点正文

- `NOD-emptycart-find`「被搬空的弃车」：一辆货车斗歪在雪里，一侧车轮不见了，车斗斜斜地压在车轴上。车板被人撬开过，几块木箱盖翻在一边，剩下的空箱码得整整齐齐。货物早就搬走了，雪把搬东西的痕盖住了一半。
- `DMD-emptycart-search`「先动哪里」：车斗斜着，车轴底下压着一截看不出松紧的麻绳；空木箱就在你脚边。你是先蹲下去看，还是直接拆车架？
- `NOD-emptycart-bed`「车斗底下」：你把车斗抬起一条缝，看清车轴是怎么断的。空箱不是砸开的，是被人一个个掀开、又照原样码回去的。雪里的拖痕从车尾一直接到坡下去，深浅很匀——他们把货分成好几趟背走了。车轴底下卡着一截麻绳，另一头还系在车斗的铁环上。
- `STL-emptycart-relic`「车斗底下的零碎」：一截还能用的麻绳、几块敲下来就能烧的车板、两根被打弯的铁钉，还有一块不知道包过什么的布。你把它们塞进背包，车斗又塌回去半寸。
- `STL-emptycart-pinch`「冻铁粘手」：你抓着车斗的铁边往上抬，手套和铁冻在了一块儿，一扯就撕开了。铁边落回去，车斗斜得更厉害，你的手指白了一片。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-emptycart-find` | node | 卡面 `EVT-emptycart`（被搬空的弃车） | → `DMD-emptycart-search` |
| `DMD-emptycart-search` | demand | 临时牌 `ACT-check` / `ACT-strip` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-toolkit` | 检查车斗（`slot0=="ACT-check"`）→ `NOD-emptycart-bed`（bodyTemp -2）；拆车架 + 工具包（`slot0=="ACT-strip" && slot1=="ITM-toolkit"`）→ `STL-emptycart-relic`（satiety -4）；拆车架 · 拆开 `w2`（`slot0=="ACT-strip" && slot1!="ITM-toolkit"`）→ `STL-emptycart-relic`（health -5）；拆车架 · 粘手 `w1`（同条件）→ `STL-emptycart-pinch`（health -10、bodyTemp -5）；离开 → 结束；兜底 → 结束 |
| `NOD-emptycart-bed` | node | 卡面 `EVT-emptycart-bed`（车斗底下） | → `STL-emptycart-relic` |
| `STL-emptycart-relic` | settlement | 奖励 `ITM-rope`、`ITM-firewood`、`ITM-scrap`、`ITM-cloth`（0~2） | → 结束 |
| `STL-emptycart-pinch` | settlement | 惩罚 `EFT-frostbite`（1~1） | → 结束 |

## 卡牌

事件 `EVT-emptycart`（被搬空的弃车）、`EVT-emptycart-bed`（车斗底下）｜动作 `ACT-check`（检查 / 观察 / 探路）、`ACT-strip`（拆零件）、`ACT-leave`（离开）｜物品 `ITM-toolkit`（工具包；手牌判定）、`ITM-rope`（绳索）、`ITM-firewood`（干柴捆）、`ITM-scrap`（废铁）、`ITM-cloth`（破布）｜惩罚 `EFT-frostbite`（冻伤）

## 设计备注

- 保留项：ID `EVS-emptycart`、中文名「被搬空的弃车」、入口 `NOD-emptycart-find`、地图依据 `trace:abandoned-cart`、提案描述「雪里留着损坏的货车架和空箱，货物早被搬走。」、权重（基础 1、昼夜 1/1、天气 all 1、区域 all 1）全部原样保留，未重新平衡。
- T1 只做一次决断：看、拆、走，用完 5 个模块的上限，不换地点、不加第二个口。
- 内部 NOD `NOD-emptycart-bed` 是「看」这条线的落点：它不给新选项，只把现场读明白——车轴怎么断的、箱子为什么码得整齐、拖痕往哪去。代价是体温而不是血；先看清再拿，和空手硬拆，是两张不同的账单。
- 空箱是这条故事的核心意象，所以奖励**故意做小**：翻不出东西不是漏设计，而是因为有人把货卸走了。不把「搬空」写成宝箱，也不给地图残页或路况线索——本事件不是情报点。
- 风险不用随机数，用同条件两条出口：`ACT-strip` 且槽 1 没有 `ITM-toolkit` 时，`w2` 拆开、`w1` 粘手。工具包不是唯一解（空手也能拆开），它只是把 2/3 的赌注换成一次确定的消耗，不存在「必带工具才能过」。
- 惩罚用 `EFT-frostbite` 而不是 `EFT-wound`：空手抓冻住的铁边，手套和铁会冻在一起，撕开的是皮不是肉。这与运材遗址里钢索抽手的伤口刻意区分开。
- 结算只给现场真实存在的东西：车轴下的麻绳、车板、弯铁钉、包过东西的布。没有凭空出现的补给。
- 不写时间推进：整条线没有过夜、歇脚、等待类动作，也没有时间流逝的结算。
- 不出现人，也不解释搬货的人去了哪、有没有回来；深浅很匀的拖痕是唯一线索，剩下交给玩家自己想。
- 入口卡 `EVT-emptycart` 是原提案已有的待做卡；内部节点卡 `EVT-emptycart-bed` 是新缺口，二者当前都不存在，不要当成已落库卡面。
- 昼夜权重都是 1：本遗址没有夜间专属内容，夜里看得见缺轮的车斗，但看不清拖痕的深浅，差异交给卡面文字而不是数值。

# 11 · EVS-mine 矿井口

> **复杂度** T3 复杂｜**入口** `NOD-mine`（原表 `mine01`）｜**基础** 0.4｜**时段** Day 1 / Night 1｜**天气** Clear 1.0 / Snow 1.0 / Blizzard 0.5｜**区域** Wilderness 1.0｜**Vars** `story.lit = 0`
>
> 一句话：黑洞洞的井口，提灯进还是摸黑进？再往里，还有一层被水淹掉的旧工作面。

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-mine<br/>发现井口<br/>EVT-mine"]:::node
    D1{{"DMD-mine-enter<br/>进不进<br/>槽 0 动作 + 槽 1 提灯"}}:::demand
    N2["NOD-mine-level1<br/>第一层巷道<br/>卡面 EVT-mine"]:::node
    D2{{"DMD-mine-level1<br/>挖浅层还是深入<br/>临时牌 ×3"}}:::demand
    N3["NOD-mine-level2<br/>旧工作面<br/>卡面 EVT-mine"]:::node
    D3{{"DMD-mine-level2<br/>矿脉还是支架后<br/>临时牌 ×3"}}:::demand
    N4["NOD-mine-flood<br/>积水层<br/>卡面 EVT-mine"]:::node
    D4{{"DMD-mine-flood<br/>怎么下积水层<br/>槽 0 动作 + 槽 1 绳索 / 工具"}}:::demand
    S1("STL-mine-surface<br/>洞口翻找<br/>奖励 0~2"):::settle
    S2("STL-mine-coal<br/>挖到煤<br/>奖励 0~2"):::settle
    S3("STL-mine-vein<br/>矿脉<br/>奖励 0~2"):::settle
    S4("STL-mine-collapse<br/>塌方<br/>惩罚 1"):::settle
    S5("STL-mine-flood-cache<br/>水下的密封箱<br/>奖励 0~2"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"提灯进入（有 ITM-lantern）"| N2
    D1 -->|"摸黑进入 / health -5, bodyTemp -2"| N2
    D1 -->|"洞口翻找"| S1
    D1 -->|"离开"| E1
    N2 --> D2
    D2 -->|"挖浅层 / satiety -6, bodyTemp -3"| S2
    D2 -->|"继续深入"| N3
    D2 -->|"退出去"| E1
    N3 --> D3
    D3 -->|"挖矿脉 · 有灯"| S3
    D3 -->|"挖矿脉 · 没灯 w1"| S2
    D3 -->|"挖矿脉 · 没灯 w1 塌方"| S4
    D3 -->|"检查支架 / bodyTemp -2"| N4
    D3 -->|"退出去"| E1
    N4 --> D4
    D4 -->|"架绳下去 / bodyTemp -4"| S5
    D4 -->|"用工具挖开 / satiety -8, bodyTemp -3"| S5
    D4 -->|"硬下 · 成功 w2 / health -10, bodyTemp -5"| S5
    D4 -->|"硬下 · 失败 w1"| S4
    D4 -->|"退出去"| E1
    S1 --> E1
    S2 --> E1
    S3 --> E1
    S4 --> E1
    S5 --> E1
```

## 节点正文

- `NOD-mine`「发现井口」：半塌的井架歪向一边，洞口黑得像一张嘴，风从里面出来带着铁锈味。
- `DMD-mine-enter`「进不进」：洞口有旧矿车轨，枕木已经烂了。提灯进去、摸黑进去，还是只在洞口翻翻？
- `NOD-mine-level1`「第一层巷道」：里面比外面安静，水滴声从很远的地方传来。灯照到的地方，岩壁上全是旧凿痕。
- `DMD-mine-level1`「挖浅层还是深入」：脚边有散落的煤块。蹲下来挖，还是顺着巷道再往里走一段？
- `NOD-mine-level2`「旧工作面」：巷道变窄，支架歪向一边。前面有一片发亮的煤线，左边支架后面透出一点水光。
- `DMD-mine-level2`「矿脉还是支架后」：煤线够得着，支架后面的水声更近。你是挖矿脉、检查支架，还是退回去？
- `NOD-mine-flood`「积水层」：支架后面是一道向下的裂口，底下是一层黑水。水面上漂着碎木板，靠墙的位置有一隻半沉的铁箱。
- `DMD-mine-flood`「怎么下积水层」：水不深，但冷得刺骨。你是架绳下去、用工具把水引开，还是直接踩下去？
- `STL-mine-surface`「洞口翻找」：你从塌下来的木架下面抽出几块废铁和碎煤，没有往里走。
- `STL-mine-coal`「挖到煤」：你用刀背敲下几块煤，手指冻得发木。巷道深处还有风，但你没再往里。
- `STL-mine-vein`「矿脉」：灯照到一片发亮的煤线，旁边的木箱里还有一把还能用的工具。
- `STL-mine-collapse`「塌方」：你听见头顶先是细碎的落土，然后整段支架一起压下来。
- `STL-mine-flood-cache`「水下的密封箱」：你把铁箱拖上来，里面是一套工具、一只急救包和几块被水泡黑的煤。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-mine` | node | 卡面 `EVT-mine` | → `DMD-mine-enter` |
| `DMD-mine-enter` | demand | 临时牌 `ACT-enter` / `ACT-search` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-lantern` | 提灯进入（`slot0=="ACT-enter" && slot1=="ITM-lantern"`）→ `NOD-mine-level1`（`story.lit=1`）；摸黑进入（`slot0=="ACT-enter" && slot1!="ITM-lantern"`）→ `NOD-mine-level1`（`story.lit=0`、health -5、bodyTemp -2）；洞口翻找 → `STL-mine-surface`；离开 → 结束；兜底 → 结束 |
| `NOD-mine-level1` | node | 卡面 EVT-mine | → `DMD-mine-level1` |
| `DMD-mine-level1` | demand | 临时牌 `ACT-dig` / `ACT-enter` / `ACT-back`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 挖浅层 → `STL-mine-coal`（satiety -6、bodyTemp -3）；继续深入 → `NOD-mine-level2`；退出去 → 结束；兜底 → 结束 |
| `NOD-mine-level2` | node | 卡面 EVT-mine | → `DMD-mine-level2` |
| `DMD-mine-level2` | demand | 临时牌 `ACT-dig` / `ACT-check` / `ACT-back`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 挖矿脉 · 有灯（`story.lit==1`）→ `STL-mine-vein`；挖矿脉 · 没灯 `w1`（`story.lit==0`）→ `STL-mine-coal`；挖矿脉 · 没灯 `w1`（同条件）→ `STL-mine-collapse`（health -25、bodyTemp -4）；检查支架 → `NOD-mine-flood`（bodyTemp -2）；退出去 → 结束；兜底 → 结束 |
| `NOD-mine-flood` | node | 卡面 EVT-mine | → `DMD-mine-flood` |
| `DMD-mine-flood` | demand | 临时牌 `ACT-descend` / `ACT-back`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-rope` / `ITM-toolkit` | 架绳下去（`slot0=="ACT-descend" && slot1=="ITM-rope"`）→ `STL-mine-flood-cache`（bodyTemp -4）；用工具挖开（`slot0=="ACT-descend" && slot1=="ITM-toolkit"`）→ `STL-mine-flood-cache`（satiety -8、bodyTemp -3）；硬下 · 成功 `w2`（`slot0=="ACT-descend" && slot1!="ITM-rope" && slot1!="ITM-toolkit"`）→ `STL-mine-flood-cache`（health -10、bodyTemp -5）；硬下 · 失败 `w1`（同条件）→ `STL-mine-collapse`（health -20、bodyTemp -5）；退出去 → 结束；兜底 → 结束 |
| `STL-mine-surface` | settlement | 奖励 `ITM-scrap`、`ITM-coal`（0~2） | → 结束 |
| `STL-mine-coal` | settlement | 奖励 `ITM-coal` ×2、`ITM-scrap`（0~2） | → 结束 |
| `STL-mine-vein` | settlement | 奖励 `ITM-coal` ×2、`ITM-toolkit`、`ITM-scrap`（0~2） | → 结束 |
| `STL-mine-collapse` | settlement | 惩罚 `EFT-wound`（1~1） | → 结束 |
| `STL-mine-flood-cache` | settlement | 奖励 `ITM-toolkit`、`ITM-medkit`、`ITM-coal` ×2（0~2） | → 结束 |

## 卡牌

事件 `EVT-mine`（矿井口）｜动作 `ACT-enter`（进入 / 深入）、`ACT-search`（翻找 / 搜索）、`ACT-leave`（离开）、`ACT-dig`（挖）、`ACT-back`（退回）、`ACT-check`（检查 / 观察 / 探路）、`ACT-descend`（下到）｜物品 `ITM-lantern`（提灯；手牌）、`ITM-rope`（绳索；手牌）、`ITM-toolkit`（工具包；手牌 + 奖励）、`ITM-medkit`（急救包）、`ITM-scrap`（废铁）、`ITM-coal`（煤）｜惩罚 `EFT-wound`（伤口）

## 设计备注

- T3 的核心是**三层纵深**：第一层浅煤、第二层矿脉 / 支架后、第三层积水密封箱。每一层都有“退出去”，所以玩家可以随时把已经拿到的收益带走，不必一次走到底。
- `story.lit` 只影响第二层的矿脉：有灯稳定拿矿脉 + 工具；没灯是 50/50 在煤堆和塌方之间。摸黑进入的 health -5 / bodyTemp -2 是预付款，不是“省了一盏灯”。
- 第三层三个选项共用一张 `ACT-descend`：槽 1 放绳索 = 架绳，放工具 = 引开水，空着 = 硬下（2/3 成功、1/3 再吃一次塌方）。这样“怎么下去”是物品条件，不是三张动作牌。
- T3 的结算比 T2 多，但不是每条路都通向大奖励：浅层煤和洞口翻找是保底，矿脉是中层，水下密封箱是深层。玩家要在“继续走”和“现在就拿走”之间反复选。

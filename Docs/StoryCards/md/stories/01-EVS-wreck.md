# 01 · EVS-wreck 废弃车厢

> **复杂度** T2 进阶｜**入口** `NOD-wreck`（原表 `wreck01`）｜**基础** 1｜**时段** Day 1 / Night 1｜**天气** Clear 1.0 / Snow 1.0 / Blizzard 0.6｜**区域** Wilderness 1.0｜**Vars** `story.forced = 0`、`story.box = 0`
>
> 一句话：翻倒的货车，撬门还是硬掰？门开了，先动箱子还是先搜货架？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-wreck<br/>发现车厢<br/>EVT-wreck"]:::node
    D1{{"DMD-wreck-approach<br/>怎么靠近<br/>临时牌 ×3"}}:::demand
    N2["NOD-wreck-inside<br/>车厢内部<br/>卡面 EVT-wreck"]:::node
    D2{{"DMD-wreck-box<br/>先动箱子吗<br/>临时牌 ×3"}}:::demand
    D3{{"DMD-wreck-search<br/>搜什么<br/>临时牌 ×3"}}:::demand
    S1("STL-wreck-good<br/>保存完好的物资<br/>奖励 0~2"):::settle
    S2("STL-wreck-damaged<br/>压坏的物资<br/>奖励 0~1"):::settle
    S3("STL-wreck-scrap<br/>拆零件<br/>奖励 0~2"):::settle
    S4("STL-wreck-box<br/>铁箱里的东西<br/>奖励 0~2"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"撬门"| N2
    D1 -->|"硬掰 / health -6"| N2
    D1 -->|"离开"| E1
    N2 --> D2
    D2 -->|"撬箱子 / health -4, bodyTemp -2"| D3
    D2 -->|"砸箱子 / health -8"| D3
    D2 -->|"先搜货架"| D3
    D3 -->|"搜物资 · 箱子完好"| S4
    D3 -->|"搜物资 · 箱子砸坏"| S2
    D3 -->|"搜物资 · 没动箱子 · 没硬掰"| S1
    D3 -->|"搜物资 · 没动箱子 · 硬掰过"| S2
    D3 -->|"拆零件 / bodyTemp -2"| S3
    D3 -->|"退出去"| E1
    S1 --> E1
    S2 --> E1
    S3 --> E1
    S4 --> E1
```

## 节点正文

- `NOD-wreck`「发现车厢」：一节货运车厢翻在雪地里，车门变形卡死，窗玻璃碎了一半，车厢编号被雪糊住看不出是谁家的。
- `DMD-wreck-approach`「怎么靠近」：门框和雪冻在一起。找缝隙撬，还是用肩膀硬顶？
- `NOD-wreck-inside`「车厢内部」：里面比外面更暗，座椅和货架翻成一团，雪从破窗吹进来，在地板上铺了薄薄一层。靠墙的地方有一只压变形的铁箱。
- `DMD-wreck-box`「先动箱子吗」：铁箱的锁扣冻住了，箱盖和货架之间只够伸进一只手。你是先撬箱子、砸开它，还是先搜货架？
- `DMD-wreck-search`「搜什么」：能带走的就那么多。翻物资、拆零件，还是趁手还没冻僵退出去？
- `STL-wreck-good`「保存完好的物资」：撬开的门没有压到货架，罐头、布和一小桶燃料还在，货架底下还有几块能用的铁皮。
- `STL-wreck-damaged`「压坏的物资」：硬顶或砸箱时塌了一截，不少东西被压在下面，只能捡到一点。
- `STL-wreck-scrap`「拆零件」：你卸下几块还能用的铁皮和支架，手指在风里很快没了知觉。
- `STL-wreck-box`「铁箱里的东西」：箱子里是一只急救包、一套还能用的工具、半罐燃料和几块干净的布。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-wreck` | node | 卡面 `EVT-wreck` | → `DMD-wreck-approach` |
| `DMD-wreck-approach` | demand | 临时牌 `ACT-pry` / `ACT-force` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 撬开 → `NOD-wreck-inside`（`story.forced=0`）；硬掰 → `NOD-wreck-inside`（health -6、`story.forced=1`）；离开 → 结束；兜底 → 结束 |
| `NOD-wreck-inside` | node | 卡面 EVT-wreck | → `DMD-wreck-box` |
| `DMD-wreck-box` | demand | 临时牌 `ACT-pry` / `ACT-force` / `ACT-skip`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 撬箱子 → `DMD-wreck-search`（`story.box=1`、health -4、bodyTemp -2）；砸箱子 → `DMD-wreck-search`（`story.box=2`、health -8）；先搜货架 → `DMD-wreck-search`（`story.box=0`）；兜底 → 结束 |
| `DMD-wreck-search` | demand | 临时牌 `ACT-take` / `ACT-strip` / `ACT-back`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 搜物资且 `story.box==1` → `STL-wreck-box`；搜物资且 `story.box==2` → `STL-wreck-damaged`；搜物资且 `story.box==0 && story.forced==0` → `STL-wreck-good`；搜物资且 `story.box==0 && story.forced==1` → `STL-wreck-damaged`；拆零件 → `STL-wreck-scrap`（bodyTemp -2）；退出去 → 结束；兜底 → 结束 |
| `STL-wreck-good` | settlement | 奖励 `ITM-canned-food`、`ITM-cloth`、`ITM-fuel`、`ITM-scrap`（0~2） | → 结束 |
| `STL-wreck-damaged` | settlement | 奖励 `ITM-cloth`、`ITM-scrap`（0~1） | → 结束 |
| `STL-wreck-scrap` | settlement | 奖励 `ITM-scrap` ×2、`ITM-cloth`（0~2） | → 结束 |
| `STL-wreck-box` | settlement | 奖励 `ITM-medkit`、`ITM-toolkit`、`ITM-fuel`、`ITM-cloth`（0~2） | → 结束 |

## 卡牌

事件 `EVT-wreck`（废弃车厢）｜动作 `ACT-pry`（撬）、`ACT-force`（硬掰 / 砸）、`ACT-leave`（离开）、`ACT-skip`（先不动）、`ACT-take`（拿走 / 收下）、`ACT-strip`（拆零件）、`ACT-back`（退回）｜物品 `ITM-canned-food`（罐头）、`ITM-cloth`（破布）、`ITM-fuel`（燃料）、`ITM-scrap`（废铁）、`ITM-medkit`（急救包）、`ITM-toolkit`（工具包）｜惩罚 —

## 设计备注

- T2 的复杂度来自**门怎么开 + 箱子怎么处理**两层状态：`story.forced` 决定货架有没有被压坏，`story.box` 决定铁箱里的东西是否完整。两个选择在第三个 demand 才汇合，玩家能看到自己前面的动作改变了结算。
- 撬箱子是“慢而稳”：health -4、bodyTemp -2，但箱子完好；砸箱子是“快而伤”：health -8，箱子里的东西跟着压坏。
- 不动箱子直接搜货架是原来的路线：没硬掰走 `STL-wreck-good`，硬掰过走 `STL-wreck-damaged`。现在玩家多了一个“先拿箱子”的选项，但不是无脑最优——撬箱子的代价是体温和生命。
- 铁箱给急救包 / 工具包，是这条故事里唯一的医疗与工具来源；如果玩家想要工具，就得在货架和箱子之间做取舍。

# EVS-freightend 停用装卸台

> **复杂度** T1 基础｜**入口** `NOD-freightend-find`｜**基础** 1（提案未平衡值，原样保留）｜**时段** Day 1 / Night 1｜**天气** all 1｜**区域** all 1｜**地图依据** `trace:freight-terminus`｜**Vars** 无
>
> 一句话：支线尽头的装卸台早就停用，缺顶棚下垂着旧吊链；看台面、撬货箱，还是回车上？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-freightend-find<br/>停用装卸台<br/>EVT-freightend"]:::node
    D1{{"DMD-freightend-load<br/>先动哪里<br/>槽 0 动作 + 槽 1 工具"}}:::demand
    N2["NOD-freightend-chain<br/>吊链底下<br/>卡面 EVT-freightend-chain"]:::node
    S1("STL-freightend-salvage<br/>台面与箱底<br/>奖励 0~2"):::settle
    S2("STL-freightend-collapse<br/>吊链甩回<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"查看台面 / bodyTemp -2"| N2
    D1 -->|"撬箱 + 工具包 / satiety -4"| S1
    D1 -->|"硬撬 · 成功 w2 / health -5"| S1
    D1 -->|"硬撬 · 吊链甩回 w1"| S2
    D1 -->|"离开"| E1
    N2 --> S1
    S1 --> E1
    S2 --> E1
```

## 节点正文

- `NOD-freightend-find`「停用装卸台」：支线尽头的装卸台已经停用，缺顶棚下垂着旧吊链。台面比轨面高出一截，股道到这里就断了，车挡还歪立在尽头；台角码着半排货箱，捆绳松了，盖货的帆布被风撕成一缕一缕。
- `DMD-freightend-load`「先动哪里」：吊链从顶棚缺口垂下来，链尾的挂钩正好吊在台沿外，一晃一晃。货箱的锁扣冻成了一整块铁疙瘩。你是先绕台子看一遍、直接把箱子撬开，还是回车上？
- `NOD-freightend-chain`「吊链底下」：你侧身绕过台柱，走到吊链正下方。钩子上还挂着一只没卸完的托盘，链环在风里轻轻磕着台柱；台板缝里塞满冻结的煤灰和木屑，能看出这里曾经一车一车地卸。
- `STL-freightend-salvage`「台面与箱底」：箱子总算开了一条缝。里面是几块垫木、一截断掉的吊链、一卷勉强还能盖东西的旧帆布，还有一双手套——只有一个。
- `STL-freightend-collapse`「吊链甩回」：你使力撬第二下的时候，冻住的锁扣整块崩开，箱子往台下一沉。垂着的旧吊链被箱子带着荡回来，铁钩扫过你的前臂，缺顶棚的碎冰跟着落了一肩。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-freightend-find` | node | 卡面 `EVT-freightend`（停用装卸台） | → `DMD-freightend-load` |
| `DMD-freightend-load` | demand | 临时牌 `ACT-check` / `ACT-pry` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-toolkit` | 查看台面（`slot0=="ACT-check"`）→ `NOD-freightend-chain`（bodyTemp -2）；撬箱 + 工具包（`slot0=="ACT-pry" && slot1=="ITM-toolkit"`）→ `STL-freightend-salvage`（satiety -4）；硬撬 · 成功 `w2`（`slot0=="ACT-pry" && slot1!="ITM-toolkit"`）→ `STL-freightend-salvage`（health -5）；硬撬 · 吊链甩回 `w1`（同条件）→ `STL-freightend-collapse`（health -15、bodyTemp -2）；离开 → 结束；兜底 → 结束 |
| `NOD-freightend-chain` | node | 卡面 `EVT-freightend-chain`（吊链底下） | → `STL-freightend-salvage` |
| `STL-freightend-salvage` | settlement | 奖励 `ITM-firewood`、`ITM-scrap`、`ITM-cloth`（0~2） | → 结束 |
| `STL-freightend-collapse` | settlement | 惩罚 `EFT-wound`（1~1） | → 结束 |

## 卡牌

事件 `EVT-freightend`（停用装卸台）、`EVT-freightend-chain`（吊链底下）｜动作 `ACT-check`（检查 / 观察 / 探路）、`ACT-pry`（撬）、`ACT-leave`（离开）｜物品 `ITM-firewood`（干柴捆）、`ITM-scrap`（废铁）、`ITM-cloth`（破布）、`ITM-toolkit`（工具包；手牌判定）｜惩罚 `EFT-wound`（伤口）

## 设计备注

- 保留项：ID `EVS-freightend`、中文名「停用装卸台」、入口 `NOD-freightend-find`、地图依据 `trace:freight-terminus`、提案描述「支线尽头的装卸台已经停用，缺顶棚下垂着旧吊链。」、权重（基础 1、昼夜 1/1、天气 all 1、区域 all 1）全部原样保留；权重仍是提案里未平衡的占位值，本文件没有重新配平。
- T1 只做一次决断：看、撬、走。三条路都在同一座台子上解决，不换地点、不追加第二个买卖口，5 个模块正好落在 T1 的 4–5 上限内。
- 内部 NOD `NOD-freightend-chain` 只服务「看」这一条线：它把台面、吊钩、托盘、台板缝里的煤灰和木屑读成一次现场辨认，代价是体温；它不提供新选项，只通向同一个结算。看清了再动手，和上去就撬，是两种不同的账单。
- 风险不用随机数：`ACT-pry` 且没带 `ITM-toolkit` 时，两条出口的判定条件字面完全相同，只有结算不同——`w2` 成了、箱里有东西，`w1` 吊链甩回。工具包不是唯一解，硬撬也能成，所以不存在「必带工具才能过」；它只是把一次赌注换成一份确定的消耗（饱食 -4）。
- 结算奖励只用现场真实存在的东西：垫木当干柴、断掉的吊链当废铁、撕碎的帆布当破布。没有凭空出现的补给，也不给地图、钥匙一类的线索。
- 惩罚选 `EFT-wound` 而不是 `EFT-frostbite`：这一下是铁钩扫过来的外伤，冰只是跟着落了一肩；出口仍附 `bodyTemp -2`，让体温损失有落点。
- 不写时间推进：整条线没有过夜、歇脚、等待类动作，`satiety` / `bodyTemp` / `health` 全是即时结算，事件本身不推时钟。
- 现场不出现人，也不解释这条支线为什么停用、最后一批货为什么没人来取；「物是人非」由歪掉的车挡、没卸完的托盘、只剩一只的手套暗示，不写成背景故事。这里也没有装卸、库存或可用吊机玩法，只是一座停掉的台子。
- 两张卡都待做，且不能合并：入口卡 `EVT-freightend`（卡面标题「停用装卸台」，描述用 `NOD-freightend-find` 正文原文）与内部节点卡 `EVT-freightend-chain`（标题「吊链底下」，描述用 `NOD-freightend-chain` 正文原文）是两张独立卡；内部 NOD 不要复用入口卡。
- 地图侧不改：`trace:freight-terminus` 的资格规则已存在，本设计没有新增或放宽任何选址条件，只补剧情、出口与结算。
- 昼夜权重都是 1：白天看得见台面码的货，夜里看得见吊链在缺口下反着一点光；差异交给卡面文字，不另做夜间专属分支。

# EVS-shoreboat 岸边废船

> **复杂度** T1 基础｜**入口** `NOD-shoreboat-find`｜**基础** 1（未平衡提案值，原样保留）｜**时段** Day 1 / Night 1（未平衡）｜**天气** all 1（未平衡）｜**区域** all 1（未平衡）｜**地图依据** `trace:stranded-boat`｜**Vars** 无
>
> 一句话：岸上搁着旧渔船，破网架与空鱼箱留在一旁；看船身、拆船板，还是走？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-shoreboat-find<br/>岸边废船<br/>EVT-shoreboat"]:::node
    D1{{"DMD-shoreboat-approach<br/>先看哪一处<br/>槽 0 动作 + 槽 1 工具"}}:::demand
    N2["NOD-shoreboat-hold<br/>船舱里<br/>卡面 EVT-shoreboat-hold"]:::node
    S1("STL-shoreboat-salvage<br/>能带走的东西<br/>奖励 0~2"):::settle
    S2("STL-shoreboat-slip<br/>船身打横<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"检查船身 / bodyTemp -2"| N2
    D1 -->|"拆船板 + 工具包 / satiety -4"| S1
    D1 -->|"拆船板 · 成功 w2"| S1
    D1 -->|"拆船板 · 打横 w1"| S2
    D1 -->|"离开"| E1
    N2 --> S1
    S1 --> E1
    S2 --> E1
```

## 节点正文

- `NOD-shoreboat-find`「岸边废船」：岸上搁着旧渔船，破网架与空鱼箱留在一旁。船底压着一道旧拖痕，从水线一直拉到坡上，船头的绳扣还系着，绳尾断在雪里。
- `DMD-shoreboat-approach`「先看哪一处」：破网架歪在船舷边，鱼箱的盖子敞着，被风推得一开一合。你是先看船身、先拆船板，还是走？
- `NOD-shoreboat-hold`「船舱里」：你从舱口探进去，船肋上钉着褪色的编号板，舱底积着一层冰，冰里冻着半张网和一支断桨。空鱼箱倒扣在旁边，箱底粘着几片干鳞。
- `STL-shoreboat-salvage`「能带走的东西」：一截还能用的绳、几块从船板上拆下的废铁、一片没烂透的帆布。你把这些摊在雪上，船还是那副样子，只是又空了一点。
- `STL-shoreboat-slip`「船身打横」：船身在你手下突然打横，锈穿的船底裂了。你半条腿陷进船底下的冰水，靴子当场灌透，船板又压回手背上。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-shoreboat-find` | node | 卡面 `EVT-shoreboat`（岸边废船） | → `DMD-shoreboat-approach` |
| `DMD-shoreboat-approach` | demand | 临时牌 `ACT-check` / `ACT-strip` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-toolkit` | 检查船身（`slot0=="ACT-check"`）→ `NOD-shoreboat-hold`（bodyTemp -2）；拆船板 + 工具包（`slot0=="ACT-strip" && slot1=="ITM-toolkit"`）→ `STL-shoreboat-salvage`（satiety -4）；拆船板 · 成功 `w2`（`slot0=="ACT-strip" && slot1!="ITM-toolkit"`）→ `STL-shoreboat-salvage`（health -5）；拆船板 · 打横 `w1`（同条件）→ `STL-shoreboat-slip`（health -15、bodyTemp -4）；离开 → 结束；兜底 → 结束 |
| `NOD-shoreboat-hold` | node | 卡面 `EVT-shoreboat-hold`（船舱里） | → `STL-shoreboat-salvage` |
| `STL-shoreboat-salvage` | settlement | 奖励 `ITM-rope`、`ITM-scrap`、`ITM-cloth`（0~2） | → 结束 |
| `STL-shoreboat-slip` | settlement | 惩罚 `EFT-frostbite`（1~1） | → 结束 |

## 卡牌

事件 `EVT-shoreboat`（岸边废船）、`EVT-shoreboat-hold`（船舱里）｜动作 `ACT-check`（检查 / 观察 / 探路）、`ACT-strip`（拆零件）、`ACT-leave`（离开）｜物品 `ITM-toolkit`（工具包；仅作槽 1 可选）、`ITM-rope`（绳索）、`ITM-scrap`（废铁）、`ITM-cloth`（破布）｜惩罚 `EFT-frostbite`（冻伤）

## 设计备注

- 保留项：ID `EVS-shoreboat`、中文名「岸边废船」、入口 `NOD-shoreboat-find`、地图依据 `trace:stranded-boat`、提案描述「岸上搁着旧渔船，破网架与空鱼箱留在一旁。」（原文放在入口节点正文第一句）、权重（基础 1、昼夜 1/1、天气 all 1、区域 all 1）全部原样保留，未重新平衡。
- 严格 T1：入口 NOD → 一个 DMD（3 张临时动作牌）→ 一个内部 NOD / 两个结算 → 结束，共 5 个模块，不换地点、不加第二段决断。
- 内部 NOD `NOD-shoreboat-hold` 只服务「看」这条线：编号板、冻在舱底的半张网、断桨、箱底的干鳞。它不给新选项，通向同一个结算，代价是体温而不是血——「看清了再拿」和「直接拆」是两种账单。
- 风险不用随机数：`ACT-strip` 且槽 1 不是 `ITM-toolkit` 时，同一条件两条出口 `w2` 成功、`w1` 船身打横；工具包不是唯一解（空手也能拆成），所以不存在「必带工具才能过」的强制槽，它只是把赌注换成一次确定的消耗。
- 强制槽 0 只接受本模块 `tempCards`（`ACT-check` / `ACT-strip` / `ACT-leave`），可选槽 1 只做 `ITM-toolkit`，不做物品强制判定。
- 奖励只给船上真实存在的东西：能用的绳、船板上的废铁、没烂透的帆布。鱼箱是空的，所以不给食物、不给地图或钥匙类线索，也不凭空补一件渔具。
- 惩罚用 `EFT-frostbite`：船底积水在岸边结不成整片冰，踩进去是湿冷而不是外伤，和「拆船板压手」相比更贴近这条水线场景。
- 不写时间推进：整条线没有过夜、歇脚、等待类动作，也没有时间流逝的结算。
- 现场不出现人、不解释船是谁拖上岸的；「物是人非」由拖痕、系着的绳扣、断掉的绳尾和编号板暗示，不写成背景故事。
- 入口卡 `EVT-shoreboat` 是原提案已有的待做卡；内部节点卡 `EVT-shoreboat-hold` 是新缺口，当前都不存在，不要当成已落库卡面。
- 昼夜权重都是 1：白天看得清船底的裂口，夜里只看得见鱼箱盖被风推响；本遗址没有夜间专属内容，差异交给卡面文字而不是数值。

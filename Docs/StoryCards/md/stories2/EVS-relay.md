# EVS-relay 失联中继站

> **复杂度** T1 基础｜**入口** `NOD-relay-find`｜**基础** 1｜**时段** Day 1 / Night 1｜**天气** Clear 1 / Snow 1 / Blizzard 1｜**区域** all 1｜**地图依据** `trace:silent-relay`｜**Vars** 无
>
> 一句话：折断的天线、空掉的电池柜，还有一扇冻死的门——顺着断线绕进去，还是硬撬？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-relay-find<br/>失联中继站<br/>EVT-relay"]:::node
    D1{{"DMD-relay-probe<br/>查线、撬门还是走<br/>槽 0 动作 + 槽 1 工具"}}:::demand
    N2["NOD-relay-shed<br/>站房里<br/>卡面 EVT-relay-shed"]:::node
    S1("STL-relay-shed<br/>发报台与货架<br/>奖励 0~2"):::settle
    S2("STL-relay-collapse<br/>檐口塌了<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"顺馈线查 / satiety -2, bodyTemp -3"| N2
    D1 -->|"撬门 + 工具包"| N2
    D1 -->|"撬门 · 开了 w2 / health -4"| N2
    D1 -->|"撬门 · 檐口塌 w1"| S2
    D1 -->|"离开"| E1
    N2 --> S1
    S1 --> E1
    S2 --> E1
```

## 节点正文

- `NOD-relay-find`「失联中继站」：高地上的旧天线折断，站旁留着空电池柜。碟面歪在雪里，断掉的馈线从天线座一路拖到坡下；站房的门被冰封住，门缝里没有灯。
- `DMD-relay-probe`「查线、撬门还是走」：柜子是空的，柜底只剩一层化过又冻住的雪水。馈线拖向坡下，门在你面前冻成一整块。你是顺着线走一趟、把门撬开，还是回车上？
- `NOD-relay-shed`「站房里」：站房比看上去小，一张发报台占了大半间。值班簿摊在台上，纸被雪水泡过又冻硬；靠墙的货架还挂着东西，地上有一只倒下的油桶。
- `STL-relay-shed`「发报台与货架」：你把还能用的东西从架子上取下来。发报台自己已经没救了，但它下面那格抽屉是干的。
- `STL-relay-collapse`「檐口塌了」：你撬门时，门楣上的冰檐整块落下来，正砸在肩和手上；等你从雪里挣出来，手套已经硬了。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-relay-find` | node | 卡面 `EVT-relay` | → `DMD-relay-probe` |
| `DMD-relay-probe` | demand | 临时牌 `ACT-check` / `ACT-pry` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-toolkit` | 顺馈线查（`slot0=="ACT-check"`）→ `NOD-relay-shed`（satiety -2、bodyTemp -3）；撬门 + 工具包（`slot0=="ACT-pry" && slot1=="ITM-toolkit"`）→ `NOD-relay-shed`；撬门 · 开了 `w2`（`slot0=="ACT-pry" && slot1!="ITM-toolkit"`）→ `NOD-relay-shed`（health -4）；撬门 · 檐口塌 `w1`（同条件）→ `STL-relay-collapse`（health -10、bodyTemp -3）；离开 → 结束；兜底 → 结束 |
| `NOD-relay-shed` | node | 卡面 `EVT-relay-shed` | → `STL-relay-shed` |
| `STL-relay-shed` | settlement | 奖励 `ITM-toolkit`、`ITM-fuel`、`ITM-cloth`（0~2） | → 结束 |
| `STL-relay-collapse` | settlement | 惩罚 `EFT-frostbite`（1~1） | → 结束 |

## 卡牌

事件 `EVT-relay`（失联中继站）、`EVT-relay-shed`（站房里）｜动作 `ACT-check`（检查 / 观察 / 探路）、`ACT-pry`（撬）、`ACT-leave`（离开）｜物品 `ITM-toolkit`（工具包；手牌判定）、`ITM-fuel`（燃料）、`ITM-cloth`（破布）｜惩罚 `EFT-frostbite`（冻伤）

## 设计备注

- **权重原样保留**：基础 1、白天 1 / 晚上 1、天气 all 1、区域 all 1，全部是提案里未平衡的占位值，本文件没有重新配平。等真实地点密度跑出来，再按“断线站点本来就稀”往低调。
- **T1 只放一个 demand**：站房是唯一目的地，阻力也只有那扇门，所以选项不是“往哪个方向走”，而是“用哪一份代价进去”。查线花饱食和体温、工具撬门不花什么、徒手撬门赌一次，三条路的代价类型各不相同。
- **没有“必带工具才能过”**：`ITM-toolkit` 只写在可选槽 1，缺工具的人只是要多赌一次 `w1`，不会卡死流程。工具包不消耗，和样例里的绳索同一种用法。
- **风险不用随机数**：`w2` / `w1` 两条出口的判定条件字面完全相同（`slot0=="ACT-pry" && slot1!="ITM-toolkit"`），只有结算不同，方便后面直接翻译成 JSON 的同条件双出口。
- **电池柜是空诱饵**：入口卡面强调“空电池柜”，玩家第一反应是去找电池，但柜子确实空了——真正的收获在站房里，前提是愿意付进门的代价。这也解释了为什么站里没有电，天线为什么会倒。
- **惩罚选 `EFT-frostbite` 而不是 `EFT-wound`**：塌下来的是冰檐和积雪，伤是冻出来的；出口同时给 `bodyTemp -3`，和冻伤牌同向。若只用 `EFT-wound`，体温损失就没有卡面承载。
- **两张卡都待做，且不能合并**：入口卡 `EVT-relay`（卡面标题「失联中继站」，描述用 `NOD-relay-find` 正文原文）与内部卡 `EVT-relay-shed`（标题「站房里」，描述用 `NOD-relay-shed` 正文原文）是两张独立卡；站房节点不要复用入口卡。
- **不推进时间**：`satiety`、`bodyTemp`、`health` 都是即时结算，事件本身不推时钟，符合本轮不做时间推进的约定。
- **地图侧不改**：`trace:silent-relay` 的资格规则已存在，本设计没有新增或放宽任何选址条件，只补剧情与结算。

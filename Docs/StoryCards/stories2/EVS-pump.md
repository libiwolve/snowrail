# EVS-pump 停摆取水泵房

> **复杂度** T1 基础｜**入口** `NOD-pump-find`（原提案入口）｜**地图依据** `trace:water-intake`｜**基础** 1（未平衡提案值）｜**时段** Day 1 / Night 1（未平衡）｜**天气** Clear 1 / Snow 1 / Blizzard 1（未平衡）｜**区域** all 1（未平衡）｜**Vars** 无
>
> 一句话：接水槽冻死了，铁门也锈死了；撬门快但可能崩管，绕下去稳但费体温。

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-pump-find<br/>发现泵房<br/>EVT-pump"]:::node
    D1{{"DMD-pump-respond<br/>撬门还是下去<br/>临时牌 ×3"}}:::demand
    N2["NOD-pump-hut<br/>泵房里<br/>EVT-pump-hut"]:::node
    S1("STL-pump-locker<br/>检修柜<br/>奖励 0~2"):::settle
    S2("STL-pump-burst<br/>锈管崩开<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"撬门 · 撬开 w2 / bodyTemp -1"| N2
    D1 -->|"从缺顶处下去 / bodyTemp -2"| N2
    D1 -->|"撬门 · 锈管崩开 w1 / bodyTemp -4"| S2
    D1 -->|"离开"| E1
    N2 --> S1
    S1 --> E1
    S2 --> E1
```

## 节点正文

- `NOD-pump-find`「发现泵房」：缺顶泵房旁露出锈管，接水槽已经冻结。
- `DMD-pump-respond`「撬门还是下去」：接水槽冻成一整块冰，撬不动。铁门锈死在门框里，门边那截管子还在往下滴水珠；缺顶处的墙头结着硬冰，下面是两米多深的集水井。你是撬门、顺着泵体溜下去，还是走？
- `NOD-pump-hut`「泵房里」：里面比外面暖一点，也只是一点。泵体立在集水井边上，井口的冰面上落着一层灰。检修柜的门虚掩着，墙上钉着一块记录板，粉笔字停在很久以前。
- `STL-pump-locker`「检修柜」：柜子里有一只工具包、半桶没冻透的水、几块废铁和一点燃料。你把能带走的塞进背包，剩下的放回原处，门重新掩上。
- `STL-pump-burst`「锈管崩开」：撬棍刚吃上力，门框边那截锈死的接头就崩了。管里积的冰水顺着手臂灌进袖口，门缝前又冻上一层，你退开半步，抖了抖袖子里的水。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-pump-find` | node | 卡面 `EVT-pump` | → `DMD-pump-respond` |
| `DMD-pump-respond` | demand | 临时牌 `ACT-pry` / `ACT-enter` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 撬门 · 撬开 `w2`（`slot0=="ACT-pry"`）→ `NOD-pump-hut`（bodyTemp -1）；撬门 · 锈管崩开 `w1`（`slot0=="ACT-pry"`）→ `STL-pump-burst`（bodyTemp -4）；从缺顶处下去（`slot0=="ACT-enter"`）→ `NOD-pump-hut`（bodyTemp -2）；离开 → 结束；兜底 → 结束 |
| `NOD-pump-hut` | node | 卡面 `EVT-pump-hut` | → `STL-pump-locker` |
| `STL-pump-locker` | settlement | 奖励 `ITM-toolkit`、`ITM-water`、`ITM-fuel`、`ITM-scrap`（0~2） | → 结束 |
| `STL-pump-burst` | settlement | 惩罚 `EFT-frostbite`（1~1） | → 结束 |

## 卡牌

事件 `EVT-pump`（停摆取水泵房）、`EVT-pump-hut`（泵房里）｜动作 `ACT-pry`（撬）、`ACT-enter`（进入 / 深入）、`ACT-leave`（离开）｜物品 `ITM-toolkit`（工具包）、`ITM-water`（净水）、`ITM-fuel`（燃料）、`ITM-scrap`（废铁）｜惩罚 `EFT-frostbite`（冻伤）

## 设计备注

- 现场事实全部来自原提案描述：“缺顶泵房旁露出锈管，接水槽已经冻结。”入口节点正文就是这一句，卡面 `EVT-pump` 的标题与描述都不用另写；其余节点只在这句之上加可核对的东西（铁门、集水井、检修柜、记录板）。
- 地图依据保留 `trace:water-intake`：本事件只挂在取水泵房痕迹上，不新增地点、不改别的故事。当前种子 water-intake 落点为 0，事件能不能出现取决于重生成后的落点，所以权重仍是提案的 1，不在这份设计里重平衡。
- T1 只做一次决定：三张临时动作牌、两个终局，没有第二个 demand。撬门和绕下去都进 `NOD-pump-hut`，差别只在代价——撬门快（bodyTemp -1）但可能崩管，绕下去稳（bodyTemp -2）但没有风险。
- 风险是同一条件的两条出口：`slot0=="ACT-pry"` 下 `w2` 撬开、`w1` 崩管，不用随机数、不写概率文本，权重在导出时落到 w2/w1。
- 失败出口写成“被冰水逼退”，不是“门后什么都没有”：玩家付了 `EFT-frostbite` 的代价，不是被吞了奖励，所以 `STL-pump-burst` 的正文要写明门缝又冻上、人退开了。
- 内部 NOD 用独立卡 `EVT-pump-hut`（待做），不复用入口 `EVT-pump`；卡面标题「泵房里」，描述就是节点正文原文。
- 强制槽 0 只收本模块三张临时牌；这个事件没有物品槽，也没有“必须带工具才能过”的门槛。撬门不需要 `ITM-toolkit`，工具是奖励不是钥匙。
- 集水井、锈死的阀、停在很久以前的记录板都只是现场描写：不给 `story.*`、不推进时间、不做“修好泵房恢复供水”的后续玩法，也不写 NPC。
- 奖励 0~2 抽取，四样都取自泵房本身（工具包、净水、燃料、废铁）；不给食物，泵房不是住人的地方。

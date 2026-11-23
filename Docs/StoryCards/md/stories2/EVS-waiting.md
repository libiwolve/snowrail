# EVS-waiting 风雪候车亭

> **复杂度** T1 基础｜**入口** `NOD-waiting-find`｜**基础** 1（未平衡提案值）｜**时段** Day 1 / Night 1（未平衡）｜**天气** Clear 1 / Snow 1 / Blizzard 1（未平衡）｜**区域** all 1（未平衡）｜**Vars** 无
>
> **地图依据** `trace:rail-shelter`｜**入口卡** `EVT-waiting`｜**内部 NOD 卡** `EVT-waiting-bench`（待补卡）
>
> 一句话：无人候车亭里长凳和旧行李都还在，你是坐下来等，还是解开别人的箱子？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-waiting-find<br/>风雪候车亭<br/>EVT-waiting"]:::node
    D1{{"DMD-waiting-respond<br/>等，还是解箱子<br/>临时牌 ×3"}}:::demand
    N2["NOD-waiting-bench<br/>长凳上的名字<br/>卡面 EVT-waiting-bench"]:::node
    S1("STL-waiting-keepsake<br/>凳脚的铁罐<br/>奖励 0~1"):::settle
    S2("STL-waiting-suitcase<br/>旧行李<br/>奖励 0~2"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"坐下等 / spirit +4, bodyTemp -2"| N2
    D1 -->|"翻旧行李 / spirit -6"| S2
    D1 -->|"离开"| E1
    N2 --> S1
    S1 --> E1
    S2 --> E1
```

## 节点正文

- `NOD-waiting-find`「风雪候车亭」：铁路旁留着无人候车亭，长凳和旧行李仍在。檐口的时刻表被雪糊了一半，长凳腿上用麻绳捆着一只旧箱子，绳子另一头系在柱子上。
- `DMD-waiting-respond`「等，还是解箱子」：风从板缝里钻进来，长凳上的雪化了又冻。桌板上刻着几个名字和日期，最后一行被划掉了。你是坐下来等，还是去解那只箱子？
- `NOD-waiting-bench`「长凳上的名字」：你坐下来，长凳咯吱了一声。板墙上刻的名字里，有一个的字迹和箱子上的很像。雪从檐口一块一块落下来，没有车来，也没有人来。
- `STL-waiting-keepsake`「凳脚的铁罐」：你弯下腰，在长凳最里面摸到一只铁罐：半截炭、一小把引火的碎布。像是有人留给下一个等车的人。
- `STL-waiting-suitcase`「旧行李」：绳子冻硬了，解了半天。箱子里是几件叠得很整齐的旧衣服、一块布和一只没开的罐头；箱盖内侧用铅笔写着一个名字和一个地址，字迹被水泡开了一点。箱子轻得不像装过东西。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-waiting-find` | node | 卡面 `EVT-waiting` | → `DMD-waiting-respond` |
| `DMD-waiting-respond` | demand | 临时牌 `ACT-wait` / `ACT-search` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 坐下等（`slot0=="ACT-wait"`）→ `NOD-waiting-bench`（spirit +4、bodyTemp -2）；翻旧行李（`slot0=="ACT-search"`）→ `STL-waiting-suitcase`（spirit -6）；离开 → 结束；兜底 → 结束 |
| `NOD-waiting-bench` | node | 卡面 `EVT-waiting-bench`（待补卡） | → `STL-waiting-keepsake` |
| `STL-waiting-keepsake` | settlement | 奖励 `ITM-charcoal`、`ITM-cloth`（0~1） | → 结束 |
| `STL-waiting-suitcase` | settlement | 奖励 `ITM-warmcoat`、`ITM-cloth`、`ITM-canned-food`（0~2）；出手时已 `spirit -6` | → 结束 |

## 卡牌

事件 `EVT-waiting`（风雪候车亭）、`EVT-waiting-bench`（长凳上的名字；待补卡）｜动作 `ACT-wait`（干等）、`ACT-search`（翻找 / 搜索）、`ACT-leave`（离开）｜物品 `ITM-charcoal`（炭）、`ITM-cloth`（破布）、`ITM-warmcoat`（御寒衣物）、`ITM-canned-food`（罐头）｜惩罚 —

## 设计备注

- **T1 结构**：入口 NOD → 一个 `DMD-waiting-respond`（等 / 翻 / 走 三个动作）→ 两条结算；内部 NOD 只有一个 `NOD-waiting-bench`，它后面直接接结算，不再开第二个 demand。共 5 个模块，正好落在 T1 的 4–5。
- **两条线各自付什么**：等 = 接受亭子的规矩，拿的是「留给下一个等车的人」的东西（炭 + 布，少），spirit +4，但坐着不动比走路冷，bodyTemp -2；翻 = 打开别人的箱子，能拿到 `ITM-warmcoat` 这种实打实的物资，代价是 spirit -6。资源与良心二选一，两边都一定成功。
- **不设 w2/w1 风险出口**：T1 不做风险分支，两个选择都是确定的代价，不是概率。0~2 / 0~1 是掉落数量，不是成败判定——箱子打开后里面有多少，与玩家选了什么无关。
- **等的体温代价写在出口 `onTake`**：进入 `NOD-waiting-bench` 时玩家已经付过身体温，节点本身只负责读「板墙上的名字」。这样内部 NOD 的卡面不用再挂机制。
- **名字与地址只活在文案里**：不做 `story.*` 变量，也不接后续故事。这里是「物是人非」，不是一段可以追踪的线索；箱子上的名字和墙上的刻字对得上就够了，玩家自己会补完那个人为什么没回来。
- **不推进时间**：文案只写风和雪落下来，不写过了多久，也没有任何时钟或时段效果。等车亭的名字叫「等」，但本轮不把等待做成时间系统。
- **权重照原提案保留**：基础 1、时段与天气、区域全 1，均未平衡。铁路旁候车亭本身常见，但「长凳和旧行李都还在」的才够格成为事件；将来要压低，只动基础权重，不必改结构。
- **地图依据**：`trace:rail-shelter` 与探险 v1 中的 `rail-shelter` 占地同源；本事件只读现场，不新增模型、不改占地，也不改 `AtlasEventRules`。
- **卡面状态**：`EVT-waiting` 仍是待做卡；`EVT-waiting-bench` 是内部 NOD 的待补卡，两者都还没有 JSON，本文件只做设计，不代表已接线。

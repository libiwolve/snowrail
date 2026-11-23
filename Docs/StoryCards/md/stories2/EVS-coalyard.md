# EVS-coalyard 煤镇采装场

> **复杂度** T2 进阶｜**入口** `NOD-coalyard-find`｜**基础** 1（未平衡提案值，原样保留）｜**时段** Day 1 / Night 1（未平衡）｜**天气** all 1（未平衡）｜**区域** all 1（未平衡）｜**地图依据** `trace:coal-town-yard`｜**Vars** `story.chuteSeen = 0`
>
> 一句话：镇外装车线的煤仓还立着，卸料闸冻死了；是先看清闸门，还是直接拉？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-coalyard-find<br/>煤镇采装场<br/>EVT-coalyard"]:::node
    D1{{"DMD-coalyard-approach<br/>先看还是先爬<br/>槽 0 动作"}}:::demand
    N2["NOD-coalyard-tipple<br/>装车架下<br/>卡面 EVT-coalyard-tipple"]:::node
    D2{{"DMD-coalyard-chute<br/>开不开闸<br/>槽 0 动作 + 槽 1 工具"}}:::demand
    N3["NOD-coalyard-weigh<br/>磅房<br/>卡面 EVT-coalyard-weigh"]:::node
    S1("STL-coalyard-load<br/>闸下的煤<br/>奖励 0~2"):::settle
    S2("STL-coalyard-ledger<br/>磅房里的东西<br/>奖励 0~1"):::settle
    S3("STL-coalyard-collapse<br/>闸板砸下来<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"检查输送架 / chuteSeen = 1, bodyTemp -2"| N2
    D1 -->|"直接爬装车架 / health -5"| N2
    D1 -->|"离开"| E1
    N2 --> D2
    D2 -->|"看清后拉闸柄（chuteSeen = 1）"| S1
    D2 -->|"盲拉 · 成功 w2"| S1
    D2 -->|"盲拉 · 闸板砸下 w1"| S3
    D2 -->|"用工具撬闸板 / satiety -4"| S1
    D2 -->|"硬撬 · 成功 w2"| S1
    D2 -->|"硬撬 · 翻闸 w1"| S3
    D2 -->|"退回磅房"| N3
    N3 --> S2
    S1 --> E1
    S2 --> E1
    S3 --> E1
```

## 节点正文

- `NOD-coalyard-find`「煤镇采装场」：矿口、输送架和煤仓连着镇外装车线，设施尚在，库存不明。装车架下的车皮空着一半，卸料闸挂着霜，输送带上的煤块和皮带冻成了一整条。
- `DMD-coalyard-approach`「先看还是先爬」：输送架从煤仓斜着伸到车皮上方，梯脚埋在雪里。你是沿架下先看一遍，还是直接爬上去？
- `NOD-coalyard-tipple`「装车架下」：你贴着车皮往架下走。卸料闸的闸板缝里结着冰，两侧的连杆一根绷着一根松着；车皮里只有薄薄一层碎煤，看不出是漏下来的还是本来就装过。
- `DMD-coalyard-chute`「开不开闸」：闸柄在架侧，能拉；闸板冻在轨道里，也能撬。你手上只有自己带的工具，身后是磅房的门。
- `NOD-coalyard-weigh`「磅房」：装车线尽头是一间小磅房，门没锁，秤台上压着一张车号登记表，窗玻璃上还留着铅笔写的日期。墙角立着几块敲下来的煤样。
- `STL-coalyard-load`「闸下的煤」：闸板抬起一点，煤顺着溜槽砸进车皮，扬起一阵黑灰。你等它流完，蹲下去挑能带走的：成块的煤、敲碎的炭、还有卡在溜槽口的一块废铁。
- `STL-coalyard-ledger`「磅房里的东西」：登记表背面是半张手画的配线图，抽屉里剩着几块裁好的布和一只没有印泥的旧印台。你把纸折好收进内袋。
- `STL-coalyard-collapse`「闸板砸下来」：闸板抬到一半就翻了下来，冻煤跟着整片塌落。你退得慢了半步，腿被闸板边缘扫过，煤灰灌进袖口。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-coalyard-find` | node | 卡面 `EVT-coalyard`（煤镇采装场） | → `DMD-coalyard-approach` |
| `DMD-coalyard-approach` | demand | 临时牌 `ACT-check` / `ACT-climb` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 检查输送架（`slot0=="ACT-check"`）→ `NOD-coalyard-tipple`（`story.chuteSeen=1`、bodyTemp -2）；直接爬装车架（`slot0=="ACT-climb"`）→ `NOD-coalyard-tipple`（health -5）；离开 → 结束；兜底 → 结束 |
| `NOD-coalyard-tipple` | node | 卡面 `EVT-coalyard-tipple`（装车架下） | → `DMD-coalyard-chute` |
| `DMD-coalyard-chute` | demand | 临时牌 `ACT-open` / `ACT-pry` / `ACT-back`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-toolkit` | 看清后拉闸柄（`slot0=="ACT-open" && story.chuteSeen==1`）→ `STL-coalyard-load`（satiety -2）；盲拉 · 成功 `w2`（`slot0=="ACT-open" && story.chuteSeen!=1`）→ `STL-coalyard-load`（health -5）；盲拉 · 闸板砸下 `w1`（同条件）→ `STL-coalyard-collapse`（health -20、bodyTemp -4）；用工具撬闸板（`slot0=="ACT-pry" && slot1=="ITM-toolkit"`）→ `STL-coalyard-load`（satiety -4）；硬撬 · 成功 `w2`（`slot0=="ACT-pry" && slot1!="ITM-toolkit"`）→ `STL-coalyard-load`（health -8）；硬撬 · 翻闸 `w1`（同条件）→ `STL-coalyard-collapse`（health -22、bodyTemp -4）；退回磅房（`slot0=="ACT-back"`）→ `NOD-coalyard-weigh`；兜底 → 结束 |
| `NOD-coalyard-weigh` | node | 卡面 `EVT-coalyard-weigh`（磅房） | → `STL-coalyard-ledger` |
| `STL-coalyard-load` | settlement | 奖励 `ITM-coal`、`ITM-charcoal`、`ITM-scrap`（0~2） | → 结束 |
| `STL-coalyard-ledger` | settlement | 奖励 `ITM-map-fragment`、`ITM-cloth`（0~1） | → 结束 |
| `STL-coalyard-collapse` | settlement | 惩罚 `EFT-wound`（1~1） | → 结束 |

## 卡牌

事件 `EVT-coalyard`（煤镇采装场）、`EVT-coalyard-tipple`（装车架下）、`EVT-coalyard-weigh`（磅房）｜动作 `ACT-check`（检查 / 观察 / 探路）、`ACT-climb`（攀爬）、`ACT-open`（打开）、`ACT-pry`（撬）、`ACT-back`（退回）、`ACT-leave`（离开）｜物品 `ITM-toolkit`（工具包；手牌判定）、`ITM-coal`（煤）、`ITM-charcoal`（炭）、`ITM-scrap`（废铁）、`ITM-map-fragment`（地图残页）、`ITM-cloth`（破布）｜惩罚 `EFT-wound`（伤口）

## 设计备注

- 保留项：ID `EVS-coalyard`、中文名「煤镇采装场」、入口 `NOD-coalyard-find`、地图依据 `trace:coal-town-yard`、提案描述「矿口、输送架和煤仓连着镇外装车线，设施尚在，库存不明。」（作为入口节点首句原样保留）、权重（基础 1、昼夜 1/1、天气 all 1、区域 all 1）全部不变，未重新平衡。
- T2 的第一个新结构是**状态门槛**：`story.chuteSeen` 只在“检查输送架”这条线上置 1，代表你看清了闸板怎么冻住、连杆哪根绷着。看过的人拉闸柄是稳定出口，没看过的人拉闸只能赌。
- 第二个结构是**风险分支**：盲拉和硬撬都走 `w2` 成功 / `w1` 翻闸，两条出口条件完全相同，不引入随机数；“用工具撬”不是唯一解，只是把 2/3 的赌注换成一次确定的 `satiety -4`，因此不存在“必带工具才能过”的强制槽。
- `ACT-back` 是“先不碰闸”的退路：不拿煤，但能进磅房。它让玩家在“现在开闸还是先看账”之间做一次真正的取舍，而不是只有开或走。
- 结算奖励只给现场真实存在的东西：成块的煤、敲碎的炭、卡在溜槽的废铁；磅房给的是配线图和裁好的布。不给食物、药品或燃料——采装场不是补给点，提案里“库存不明”由 0~2 的结算数量表达，不写成满仓。
- 强制槽只收本模块 `tempCards`：两个 demand 的槽 0 都只列本模块临时动作牌；槽 1 只做可选 `ITM-*`，不写“必须带撬棍/工具包”。
- 不写时间推进：整条线没有歇脚、过夜、干等、时间流逝的模块或结算；昼夜权重仍都是 1。
- 现场不出现人，也不解释煤镇为什么停摆；“物是人非”只由冻死的输送带、铅笔日期、没有印泥的印台暗示。
- 卡面状态：入口卡 `EVT-coalyard` 是原提案已有的待做卡；内部节点卡 `EVT-coalyard-tipple`、`EVT-coalyard-weigh` 是本次新增缺口，当前都不存在，不要当成已落库卡面。卡面标题取 NOD 中文名，卡面描述取节点正文原文。

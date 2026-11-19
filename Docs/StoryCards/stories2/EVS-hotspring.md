# EVS-hotspring 未冻的温泉

> **复杂度** T2 进阶｜**入口** `NOD-hotspring-find`｜**地图依据** `spring:`｜**基础** 1｜**时段** Day 1 / Night 1｜**天气** all 1｜**区域** all 1｜**Vars** `story.soaked = 0`
>
> 一句话：冰原上那片没冻的水，泡进去还是先探？泉眼那侧的碱壳台子里，压着上一个人的铁盒。

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-hotspring-find<br/>未冻的温泉<br/>EVT-hotspring"]:::node
    D1{{"DMD-hotspring-approach<br/>怎么下水<br/>临时牌 ×3"}}:::demand
    N2["NOD-hotspring-bank<br/>泉眼那侧的碱台<br/>卡面 EVT-hotspring-bank"]:::node
    D2{{"DMD-hotspring-crust<br/>碱壳下面<br/>槽 0 动作 + 槽 1 工具"}}:::demand
    S1("STL-hotspring-shelf<br/>铁盒<br/>奖励 0~2"):::settle
    S2("STL-hotspring-water<br/>灌满的水<br/>奖励 0~2"):::settle
    S3("STL-hotspring-warm<br/>焐干的衣服<br/>奖励 0~1"):::settle
    S4("STL-hotspring-scald<br/>塌进热水<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"试水温 / bodyTemp +2, satiety -3"| N2
    D1 -->|"泡进去 / soaked=1, bodyTemp +10, spirit +8, health -4"| N2
    D1 -->|"离开"| E1
    N2 --> D2
    D2 -->|"带工具撬 / health -3"| S1
    D2 -->|"空手撬 · 揭开 w2 / health -6"| S1
    D2 -->|"空手撬 · 塌进热水 w1"| S4
    D2 -->|"灌一瓶 / bodyTemp +2"| S2
    D2 -->|"焐干衣服（soaked）/ bodyTemp +6, spirit +4"| S3
    D2 -->|"离开"| E1
    S1 --> E1
    S2 --> E1
    S3 --> E1
    S4 --> E1
```

## 节点正文

- `NOD-hotspring-find`「未冻的温泉」：大片冰雪间露出一片未冻的泉水，水面升着薄汽。
- `DMD-hotspring-approach`「怎么下水」：水边一圈雪是黑的，冰在离水一臂远的地方就化成了壳。你没听见水声，只看见汽一直往上走。是先伸手试、直接脱衣服下去，还是绕开？
- `NOD-hotspring-bank`「泉眼那侧的碱台」：泉眼在靠里的一侧，水在那儿翻着泡。多年的泉华在边上堆出一圈白黄色的台子，台面上压着东西，一半冻在碱壳里。汽从台子的缝里往外冒。
- `DMD-hotspring-crust`「碱壳下面」：碱壳看着结实，其实一敲就掉渣，底下是烫手的石头和更深的水。台子上那块东西露出一个铁角，离你的手不到一臂。是撬开它、灌一壶水、把身上的衣服焐干，还是就走？
- `STL-hotspring-shelf`「铁盒」：碱壳裂开一条缝，铁角后面是一只旧铁盒，盒盖上的漆泡花了，锁扣早锈断。盒里卷着一包工具、一卷还结实的绳，还有半张地图残页，只剩两条线和一个被水泡圆的圈。
- `STL-hotspring-water`「灌满的水」：你把水壶按进水里，热水一直灌到壶口。水面浮着一层很薄的白色沉淀，你撇开它才灌第二壶。水里有股很淡的石头味，不呛。
- `STL-hotspring-warm`「焐干的衣服」：你背对风口站在汽里，把湿透的衣服一层层摊开。布被汽焐得发烫，等它半干，你的手指才重新能弯。泉边的石头上结着一层新析出的硫华，你顺手抠下一小块。
- `STL-hotspring-scald`「塌进热水」：碱壳塌下去的那一下，水从裂缝里翻上来。你抽手时已经晚了，半边袖子湿透，手腕到指根一片红。你退到雪里，手套再也戴不进去。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-hotspring-find` | node | 卡面 `EVT-hotspring` | → `DMD-hotspring-approach` |
| `DMD-hotspring-approach` | demand | 临时牌 `ACT-check` / `ACT-soak` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 试水温（`slot0=="ACT-check"`）→ `NOD-hotspring-bank`（bodyTemp +2、satiety -3）；泡进去（`slot0=="ACT-soak"`）→ `NOD-hotspring-bank`（`story.soaked=1`、bodyTemp +10、spirit +8、health -4）；离开（`slot0=="ACT-leave"`）→ 结束；兜底 → 结束 |
| `NOD-hotspring-bank` | node | 卡面 `EVT-hotspring-bank` | → `DMD-hotspring-crust` |
| `DMD-hotspring-crust` | demand | 临时牌 `ACT-pry` / `ACT-fill` / `ACT-warm` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-toolkit` | 带工具撬（`slot0=="ACT-pry" && slot1=="ITM-toolkit"`）→ `STL-hotspring-shelf`（health -3）；空手撬 · 揭开 `w2`（`slot0=="ACT-pry" && slot1!="ITM-toolkit"`）→ `STL-hotspring-shelf`（health -6）；空手撬 · 塌进热水 `w1`（同条件）→ `STL-hotspring-scald`（health -15、spirit -4）；灌一瓶（`slot0=="ACT-fill"`）→ `STL-hotspring-water`（bodyTemp +2）；焐干衣服（`slot0=="ACT-warm" && story.soaked==1`）→ `STL-hotspring-warm`（bodyTemp +6、spirit +4）；离开（`slot0=="ACT-leave"`）→ 结束；兜底 → 结束 |
| `STL-hotspring-shelf` | settlement | 奖励 `ITM-toolkit`、`ITM-rope`、`ITM-map-fragment`（0~2） | → 结束 |
| `STL-hotspring-water` | settlement | 奖励 `ITM-water` ×2（0~2） | → 结束 |
| `STL-hotspring-warm` | settlement | 奖励 `ITM-sulfur`（0~1） | → 结束 |
| `STL-hotspring-scald` | settlement | 惩罚 `EFT-wound`（1~1） | → 结束 |

## 卡牌

事件 `EVT-hotspring`（未冻的温泉）、`EVT-hotspring-bank`（泉眼那侧的碱台）｜动作 `ACT-check`（检查 / 观察 / 探路）、`ACT-soak`（泡）、`ACT-leave`（离开）、`ACT-pry`（撬）、`ACT-fill`（灌水）、`ACT-warm`（取暖）｜物品 `ITM-toolkit`（工具包；手牌判定）、`ITM-rope`（绳索）、`ITM-map-fragment`（地图残页）、`ITM-water`（净水）、`ITM-sulfur`（硫磺）｜惩罚 `EFT-wound`（伤口）

## 设计备注

- 结构是 T2 标准的两段 demand：入口只决定「怎么下水」，下水之后才看见泉眼那侧的碱台；真正拿东西的地方是第二段。四个结算各收一条不同的路，玩家一次只能选一个收尾。
- `story.soaked` 是这条故事的状态线：泡过的人衣服湿透，只有湿的人能在泉边把衣服焐干（`STL-hotspring-warm`）。只试了水温的人站在汽里也只是暖手，拿不到那小块硫华——温泉对两种人给两种收尾。
- 泡的代价是确定的，不是掷骰：bodyTemp +10、spirit +8、health -4。近沸水加极寒让人血管一下张开、眼前发白，所以「泡」不是无脑最优，但也不惩罚得让人不敢泡。
- 全事件只有一处风险，且是同条件 `w2/w1`：空手撬碱壳 2/3 揭开（health -6）、1/3 塌进热水（`STL-hotspring-scald`，health -15、spirit -4）。带 `ITM-toolkit` 可以不赌（health -3）；工具包不消耗，所以带一次能一直用。
- 碱壳下的东西不是随机宝箱：工具、绳、地图残页都能解释成上一个在这里停留的人留下的，和「多年泉华把东西压住」对得上。铁盒本身不给卡，只给这三样。
- 与既有温泉故事的分工：13-EVS-springcamp 是火塘营地（有挡风、能过夜），20-EVS-geocave 是洞（有洞壁、有洞底池）。这里是露天冰原，风从四面来，所以没有「歇脚 / 过夜」出口，只有焐干；也没有毒气——毒气留给洞里。
- 不写时间推进：试水、泡、撬、焐干都在同一次下车停留里完成，不出现「第二天」或钟点变化。
- 权重全部沿用提案的未平衡值（基础 1、昼夜 1/1、天气 all 1、区域 all 1），本轮不自行重平衡；地图依据仍是 `spring:`。真要限制出现区域，按 13 的写法把默认区域压到 0、只留 Geothermal，那是后续平衡的事。
- 卡面：标题 = NOD 中文名，描述 = 节点正文原文。内部 NOD 卡 `EVT-hotspring-bank` 目前不存在，是待补卡；入口卡 `EVT-hotspring` 同样待做，不假装已有。

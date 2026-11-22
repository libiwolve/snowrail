# EVS-railrecord 旧路况记录

> **复杂度** T1 基础｜**入口** `NOD-railrecord-find`｜**基础** 1（提案未平衡值，原样保留）｜**时段** Day 1 / Night 1｜**天气** all 1｜**区域** all 1｜**地图依据** `report:`｜**Vars** 无
>
> 一句话：路旁记录亭里的登记纸两张说法相反，铁盒还冻着；读纸、撬盒，还是回车上？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-railrecord-find<br/>旧路况记录<br/>EVT-railrecord"]:::node
    D1{{"DMD-railrecord-check<br/>先看哪一块<br/>槽 0 动作 + 槽 1 工具"}}:::demand
    N2["NOD-railrecord-board<br/>记录板下<br/>卡面 EVT-railrecord-board"]:::node
    S1("STL-railrecord-sheet<br/>铁盒里的纸<br/>奖励 0~2"):::settle
    S2("STL-railrecord-frost<br/>铁皮咬手<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"读记录 / bodyTemp -2"| N2
    D1 -->|"撬铁盒 + 工具包 / satiety -4"| S1
    D1 -->|"硬撬 · 成功 w2 / health -5"| S1
    D1 -->|"硬撬 · 铁皮咬手 w1"| S2
    D1 -->|"离开"| E1
    N2 --> S1
    S1 --> E1
    S2 --> E1
```

## 节点正文

- `NOD-railrecord-find`「旧路况记录」：路旁立着一座矮记录亭，斜面朝着来车方向，玻璃早碎了，木板上钉着一排铁夹。夹子里的登记纸边角被风磨得起毛，日期一栏排得很齐，只是最后几行被雪水泡开了。
- `DMD-railrecord-check`「先看哪一块」：铁夹上的纸还在，亭子底下压着一只扁铁盒，盒盖结着一层薄冰。你是把夹子上的纸读完、把铁盒撬开，还是回车上？
- `NOD-railrecord-board`「记录板下」：你把铁夹一张张翻过去，日期从去年冬天一路往前排。写前面那个方向的有两张：一张写“可通，慢行”，一张写“路基塌，勿入”，笔迹不是同一个人的。最后一张只画了一道竖线，没有落款。
- `STL-railrecord-sheet`「铁盒里的纸」：盒盖总算开了。里面是一叠没来得及发出去的登记卡、一小截还能写的炭条、一块包卡用的旧布；盒底垫着的铁片已经锈穿。
- `STL-railrecord-frost`「铁皮咬手」：薄冰先在盒盖边上裂了一下，接着整片铁皮连着冰一起翻起来，正好压在指节上。你把手抽回来的时候，指腹已经白了。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-railrecord-find` | node | 卡面 `EVT-railrecord`（旧路况记录） | → `DMD-railrecord-check` |
| `DMD-railrecord-check` | demand | 临时牌 `ACT-read` / `ACT-pry` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-toolkit` | 读记录（`slot0=="ACT-read"`）→ `NOD-railrecord-board`（bodyTemp -2）；撬铁盒 + 工具包（`slot0=="ACT-pry" && slot1=="ITM-toolkit"`）→ `STL-railrecord-sheet`（satiety -4）；硬撬 · 成功 `w2`（`slot0=="ACT-pry" && slot1!="ITM-toolkit"`）→ `STL-railrecord-sheet`（health -5）；硬撬 · 铁皮咬手 `w1`（同条件）→ `STL-railrecord-frost`（health -12、bodyTemp -3）；离开 → 结束；兜底 → 结束 |
| `NOD-railrecord-board` | node | 卡面 `EVT-railrecord-board`（记录板下） | → `STL-railrecord-sheet` |
| `STL-railrecord-sheet` | settlement | 奖励 `ITM-charcoal`、`ITM-cloth`、`ITM-scrap`（0~2） | → 结束 |
| `STL-railrecord-frost` | settlement | 惩罚 `EFT-frostbite`（1~1） | → 结束 |

## 卡牌

事件 `EVT-railrecord`（旧路况记录）、`EVT-railrecord-board`（记录板下）｜动作 `ACT-read`（读）、`ACT-pry`（撬）、`ACT-leave`（离开）｜物品 `ITM-charcoal`（炭）、`ITM-cloth`（破布）、`ITM-scrap`（废铁）、`ITM-toolkit`（工具包；手牌判定）｜惩罚 `EFT-frostbite`（冻伤）

## 设计备注

- 保留项：ID `EVS-railrecord`、中文名「旧路况记录」、入口 `NOD-railrecord-find`、地图依据 `report:`、提案描述「路旁留下铁路记录设施，里面的信息尚待核实。」、权重（基础 1、昼夜 1/1、天气 all 1、区域 all 1）全部原样保留；权重仍是提案里未平衡的占位值，本文件没有重新配平。
- T1 只做一次决断：读、撬、走。三条路都在同一座记录亭上解决，不换地点、不追加第二个买卖口，5 个模块正好落在 T1 的 4–5 上限内。
- 「尚待核实」落成两张**互相矛盾**的登记纸：一张写可通、一张写路基塌，笔迹还不是同一个人。事件不给玩家一条真路况，也不写入地图侧的路况知识（`KnownRoute` / `AtlasRouteIntel` 那一层不改），所以读完不等于知道前面通不通；这是本故事和“提前打听路况”之间的边界。
- 内部 NOD `NOD-railrecord-board` 只服务「读」这一条线：把铁夹、日期栏、泡开的字迹、没有落款的那道竖线读成一次现场辨认。它不提供新选项，只通向同一个结算，代价是体温而不是血——看清楚了再动手，和上去就撬，是两种不同的账单。
- 风险不用随机数：`ACT-pry` 且没带 `ITM-toolkit` 时，两条出口的判定条件字面完全相同，只有结算不同——`w2` 盒开了、里面有东西，`w1` 铁皮连冰翻起来压手。工具包不是唯一解，硬撬也能成，所以不存在「必带工具才能过」；它只是把一次赌注换成一份确定的消耗（饱食 -4）。
- 结算奖励只用现场真实存在的东西：登记卡与炭条、包卡用的旧布、锈穿的垫铁片和铁夹。没有凭空出现的补给，也不给地图残页一类的线索——记录亭里的纸是别人的旧记录，不是可用的地图。
- 惩罚选 `EFT-frostbite` 而不是 `EFT-wound`：铁皮本身不算利，真正伤人的是隔着薄冰抓住零下的铁；出口另附 `bodyTemp -3`，让寒气的落点也在体温上。health -12 比“被铁钩扫过”轻，符合这一点只是手指受冻。
- 不写时间推进：整条线没有过夜、歇脚、等待类动作，`satiety` / `bodyTemp` / `health` 全是即时结算，事件本身不推时钟。
- 现场不出现人，也不解释这座亭子为什么没人再来、最后一班巡道工去了哪里；「物是人非」由没发出去的登记卡、泡开的字迹、没人落款的那道竖线暗示，不写成背景故事。也没有查阅终端、无线电或路况系统玩法，只有一座停掉的记录亭。
- 两张卡都待做，且不能合并：入口卡 `EVT-railrecord`（卡面标题「旧路况记录」，描述用 `NOD-railrecord-find` 正文原文）是提案里已有的待做卡；内部节点卡 `EVT-railrecord-board`（标题「记录板下」，描述用 `NOD-railrecord-board` 正文原文）是本轮新补的缺口。内部 NOD 不要复用入口卡。
- 地图侧不改：`report:` 的记录设施资格规则已存在，本设计没有新增或放宽任何选址条件，只补剧情、出口与结算；也没有把“记录亭在场”当成“已核实的路况”。
- 昼夜权重都是 1：白天能一眼看清铁夹上排了几张纸，夜里得把纸凑近才读得出字；差异交给卡面文字，不另做夜间专属分支。

# 08 · EVS-crevasse 冰裂

> **复杂度** T2 进阶｜**入口** `NOD-crevasse`（原表 `crevasse01`）｜**基础** 1｜**时段** Day 1 / Night 1.6｜**天气** Clear 0.8 / Snow 0.8 / Blizzard 0.6｜**区域** Wilderness 1.0｜**Vars** 无
>
> 一句话：薄雪下的冰裂，探、跳，还是架绳？到了对面，还要不要下那道岩 ledge？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-crevasse<br/>发现冰裂<br/>EVT-crevasse"]:::node
    D1{{"DMD-crevasse-cross<br/>怎么过去<br/>槽 0 动作 + 槽 1 绳索"}}:::demand
    N2["NOD-crevasse-far<br/>到了对面<br/>卡面 EVT-crevasse"]:::node
    D2{{"DMD-crevasse-ledge<br/>下不下岩台<br/>槽 0 动作 + 槽 1 绳索"}}:::demand
    S1("STL-crevasse-cache<br/>对面的背风处<br/>奖励 0~2"):::settle
    S2("STL-crevasse-ledge-loot<br/>岩台上的包<br/>奖励 0~2"):::settle
    S3("STL-crevasse-fall<br/>掉进裂口<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"跳过去 + 绳索 · 架绳"| N2
    D1 -->|"探路 / satiety -4, bodyTemp -2"| N2
    D1 -->|"跳 · 成功 w2（health ≥ 40）"| N2
    D1 -->|"跳 · 失足 w1"| S3
    D1 -->|"带伤硬跳 w1（health < 40）"| S3
    D1 -->|"绕开"| E1
    N2 --> D2
    D2 -->|"爬下去 · 成功 w2 / health -10, bodyTemp -4"| S2
    D2 -->|"爬下去 · 失足 w1"| S3
    D2 -->|"用绳拽上来 / satiety -4"| S2
    D2 -->|"只拿手边的"| S1
    D2 -->|"离开"| E1
    S1 --> E1
    S2 --> E1
    S3 --> E1
```

## 节点正文

- `NOD-crevasse`「发现冰裂」：是冰川裂隙，上面盖着一层薄雪，不仔细看跟平地没区别，踩上去才知道下面是空的。
- `DMD-crevasse-cross`「怎么过去」：裂口不宽，但看不到底。探着走、直接跳，还是把绳子架在两侧？
- `NOD-crevasse-far`「到了对面」：你落到对面的雪上，膝盖一软，回头才看见自己刚才踩的那块雪整片塌了下去。岩壁下方有一小片平台，上面挂着一只旧背包。
- `DMD-crevasse-ledge`「下不下岩台」：背包挂在岩台边缘，离你大约两人高。爬下去、用绳拽，还是只拿手边够得着的？
- `STL-crevasse-cache`「对面的背风处」：雪堆后面有一小捆废铁和几块没冻透的布，像是有人也在这里歇过。
- `STL-crevasse-ledge-loot`「岩台上的包」：包里有一只急救包、一卷还完好的绳和几块废铁；包带已经冻脆了。
- `STL-crevasse-fall`「掉进裂口」：你踩空的那一下，世界整个翻了过来。冰壁刮过外套，最后是背包带把你挂在半腰。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-crevasse` | node | 卡面 `EVT-crevasse` | → `DMD-crevasse-cross` |
| `DMD-crevasse-cross` | demand | 临时牌 `ACT-check` / `ACT-jump` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-rope` | 跳 + 绳（`slot0=="ACT-jump" && slot1=="ITM-rope"`）→ `NOD-crevasse-far`；探路 → `NOD-crevasse-far`（satiety -4、bodyTemp -2）；跳 · 成功 `w2`（`slot0=="ACT-jump" && slot1!="ITM-rope" && char.health>=40`）→ `NOD-crevasse-far`；跳 · 失足 `w1`（同条件）→ `STL-crevasse-fall`（health -20、bodyTemp -6）；带伤硬跳 `w1`（`slot0=="ACT-jump" && slot1!="ITM-rope" && char.health<40`）→ `STL-crevasse-fall`（health -25、bodyTemp -6）；绕开 → 结束；兜底 → 结束 |
| `NOD-crevasse-far` | node | 卡面 EVT-crevasse | → `DMD-crevasse-ledge` |
| `DMD-crevasse-ledge` | demand | 临时牌 `ACT-climb` / `ACT-haul` / `ACT-take` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-rope` | 爬下去 · 成功 `w2` → `STL-crevasse-ledge-loot`（health -10、bodyTemp -4）；爬下去 · 失足 `w1` → `STL-crevasse-fall`（health -15、bodyTemp -4）；用绳拽上来（`slot0=="ACT-haul" && slot1=="ITM-rope"`）→ `STL-crevasse-ledge-loot`（satiety -4）；只拿手边的 → `STL-crevasse-cache`；离开 → 结束；兜底 → 结束 |
| `STL-crevasse-cache` | settlement | 奖励 `ITM-scrap`、`ITM-cloth`（0~2） | → 结束 |
| `STL-crevasse-ledge-loot` | settlement | 奖励 `ITM-medkit`、`ITM-rope`、`ITM-scrap`（0~2） | → 结束 |
| `STL-crevasse-fall` | settlement | 惩罚 `EFT-frostbite`（1~1） | → 结束 |

## 卡牌

事件 `EVT-crevasse`（冰裂）｜动作 `ACT-check`（检查 / 观察 / 探路）、`ACT-jump`（跳过去）、`ACT-leave`（离开）、`ACT-climb`（攀爬）、`ACT-haul`（用绳拽）、`ACT-take`（拿走 / 收下）｜物品 `ITM-rope`（绳索；手牌 + 奖励）、`ITM-medkit`（急救包）、`ITM-scrap`（废铁）、`ITM-cloth`（破布）｜惩罚 `EFT-frostbite`（冻伤）

## 设计备注

- T2 的第一个新结构是**状态门槛**：`char.health >= 40` 才能正常跳；低于 40 时“跳过去”不再是 2/3 成功，而是只有一条“带伤硬跳”，必定失足。玩家如果在上一段路掉血太多，这条捷径就变成了陷阱。
- 第二个新结构是**第二段 demand**：过了裂口不等于事件结束，岩台上还有一只包；爬下去有 2/3 成功、1/3 摔，带绳可以安全拽上来。
- 绳索在两个 demand 里都能用：过裂口时是安全线，下岩台时是回收工具。它不消耗，所以带一根绳能同时解决两段；没带的人只能赌。
- 失足统一走 `STL-crevasse-fall`，只是 health / bodyTemp 不同；不为两种摔法各建一个结算，避免结算表膨胀。

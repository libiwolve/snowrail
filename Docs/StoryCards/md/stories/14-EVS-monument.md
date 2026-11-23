# 14 · EVS-monument 信号塔石碑

> **复杂度** T1 基础｜**入口** `NOD-monument`（原表 `monument01`）｜**基础** 0.3｜**时段** Day 1 / Night 0.8｜**天气** Clear 1.2 / Snow 0.8 / Blizzard 0.3｜**区域** Wilderness 1.0｜**Vars** 无
>
> 一句话：刻满名字的石碑，读、拓，还是登塔？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-monument<br/>发现石碑<br/>EVT-monument"]:::node
    D1{{"DMD-monument-respond<br/>读、拓还是登塔<br/>临时牌 ×4"}}:::demand
    N2["NOD-monument-names<br/>读名字<br/>卡面 EVT-monument"]:::node
    S1("STL-monument-rubbing<br/>拓片<br/>奖励 1"):::settle
    S2("STL-monument-signal<br/>塔顶的视野<br/>奖励 0~1"):::settle
    S3("STL-monument-fall<br/>摔下塔架<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"读碑 / spirit +5"| N2
    D1 -->|"拓印 / spirit +5"| S1
    D1 -->|"登塔 · 成功 w2 / health -5, bodyTemp -4"| S2
    D1 -->|"登塔 · 失足 w1"| S3
    D1 -->|"离开"| E1
    N2 --> E1
    S1 --> E1
    S2 --> E1
    S3 --> E1
```

## 节点正文

- `NOD-monument`「发现石碑」：铁塔下面立着一块石碑，刻满了名字，最上面一行是「我们到此为止」。
- `DMD-monument-respond`「读、拓还是登塔」：塔架还有半截梯子，石碑上的字被风磨得很浅。你是读一遍、把字拓下来，还是爬上去看看？
- `NOD-monument-names`「读名字」：你从上往下读，读到一半发现最下面还有一行小字：「别学我们」。
- `STL-monument-rubbing`「拓片」：你用炭灰和一块布把最上面那行字拓了下来。布上的字是反的，但「我们到此为止」很清楚。
- `STL-monument-signal`「塔顶的视野」：塔顶的风很大，但你能看见远处一条被雪埋了一半的公路，和公路尽头一点像车站的轮廓。
- `STL-monument-fall`「摔下塔架」：梯子中段锈断了，你抓住一根横杆，最后还是摔在雪里。雪很软，但铁架不软。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-monument` | node | 卡面 `EVT-monument` | → `DMD-monument-respond` |
| `DMD-monument-respond` | demand | 临时牌 `ACT-read` / `ACT-rub` / `ACT-climb` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 读碑 → `NOD-monument-names`（spirit +5）；拓印 → `STL-monument-rubbing`（spirit +5）；登塔 · 成功 `w2` → `STL-monument-signal`（health -5、bodyTemp -4、spirit +10）；登塔 · 失足 `w1` → `STL-monument-fall`（health -20、bodyTemp -4）；离开 → 结束；兜底 → 结束 |
| `NOD-monument-names` | node | 卡面 EVT-monument | → 结束 |
| `STL-monument-rubbing` | settlement | 奖励 `ITM-rubbing`（1~1） | → 结束 |
| `STL-monument-signal` | settlement | 奖励 `ITM-map-fragment`、`ITM-scrap`（0~1） | → 结束 |
| `STL-monument-fall` | settlement | 惩罚 `EFT-wound`（1~1） | → 结束 |

## 卡牌

事件 `EVT-monument`（信号塔石碑）｜动作 `ACT-read`（读）、`ACT-rub`（拓印）、`ACT-climb`（攀爬）、`ACT-leave`（离开）｜物品 `ITM-rubbing`（拓片）、`ITM-map-fragment`（地图残页）、`ITM-scrap`（废铁）｜惩罚 `EFT-wound`（伤口）

## 设计备注

- 读碑 / 拓印是精神线：+5 精神，拓印还给一张 `ITM-rubbing` 作为纪念物。它们不解决生存问题，但让这条故事有「人」的重量。
- 登塔是风险线：2/3 成功，能看到公路并拿到地图残页 + 10 精神；1/3 摔下来，health -20 + 伤口。
- 石碑最上面一行「我们到此为止」和塔顶看到的公路形成对照：留下的人停在这里，看见的人知道还能往哪走。
- 基础权重 0.3：稀有。它不是每段路都该出现的地标。

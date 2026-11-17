# 20 · EVS-geocave 地热洞

> **复杂度** T2 进阶｜**入口** `NOD-geocave`（原表 `geo01`）｜**基础** 0.6｜**时段** Day 1 / Night 1.3｜**天气** Clear 1.0 / Snow 1.0 / Blizzard 1.4｜**区域** Geothermal 1.0｜**Vars** 无
>
> 一句话：冒白汽的地热洞，取暖、采硫，还是深入？洞底那汪热水旁边，还有一小块干地。

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-geocave<br/>发现地热洞<br/>EVT-geocave"]:::node
    D1{{"DMD-geocave-respond<br/>取暖、采硫还是深入<br/>临时牌 ×4"}}:::demand
    N2["NOD-geocave-warm<br/>洞口取暖<br/>卡面 EVT-geocave"]:::node
    N3["NOD-geocave-pool<br/>洞底的温泉池<br/>卡面 EVT-geocave"]:::node
    D2{{"DMD-geocave-pool<br/>泡、采还是灌水<br/>临时牌 ×4"}}:::demand
    S1("STL-geocave-sulfur<br/>硫磺<br/>奖励 0~2"):::settle
    S2("STL-geocave-spring<br/>温泉池边<br/>奖励 0~1"):::settle
    S3("STL-geocave-water<br/>灌满的水<br/>奖励 0~2"):::settle
    S4("STL-geocave-gas<br/>毒气<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"洞口取暖 / health -2"| N2
    D1 -->|"采硫磺 / health -6, bodyTemp +2"| S1
    D1 -->|"深入 · 成功 w2 / health -4, bodyTemp +6"| N3
    D1 -->|"深入 · 毒气 w1"| S4
    D1 -->|"离开"| E1
    N2 --> E1
    N3 --> D2
    D2 -->|"泡池子 / bodyTemp +8, spirit +6, health -4"| S2
    D2 -->|"再采硫磺 / health -6, bodyTemp +2"| S1
    D2 -->|"灌水 / bodyTemp +2"| S3
    D2 -->|"退出去"| E1
    S1 --> E1
    S2 --> E1
    S3 --> E1
    S4 --> E1
```

## 节点正文

- `NOD-geocave`「发现地热洞」：石缝里冒白汽，走近能闻到硫磺味，洞口的雪化了一圈。
- `DMD-geocave-respond`「取暖、采硫还是深入」：热气从石缝里往外顶，洞里的光是暗红色的。你是站在洞口取暖、刮一点硫磺，还是往里走？
- `NOD-geocave-warm`「洞口取暖」：你把手伸进蒸汽里，指尖先是刺痛，然后慢慢有了知觉。硫磺味呛得喉咙发紧。
- `NOD-geocave-pool`「洞底的温泉池」：洞底有一汪热水，水面上浮着白汽。旁边有一小块干地，像是有人在这里躺过；干地边还放着一个没拆开的急救包。
- `DMD-geocave-pool`「泡、采还是灌水」：水边的石壁上有硫磺结晶，水是干净的。你是脱衣服泡一会儿、再刮一点硫磺，还是先把水灌满？
- `STL-geocave-sulfur`「硫磺」：你用刀背从石壁上刮下几块黄色结晶，包在布里。热气把手指熏得发黄。
- `STL-geocave-spring`「温泉池边」：你泡到手指不再发麻，又刮了一小包硫磺。干地上的急救包还在。
- `STL-geocave-water`「灌满的水」：你把水壶和铁盒都灌满，水还是温的。硫磺味很淡，至少能喝。
- `STL-geocave-gas`「毒气」：洞越往里越热，空气却越来越薄。你开始头晕，等意识到不对时，膝盖已经跪在石头上。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-geocave` | node | 卡面 `EVT-geocave` | → `DMD-geocave-respond` |
| `DMD-geocave-respond` | demand | 临时牌 `ACT-warm` / `ACT-gather` / `ACT-enter` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 洞口取暖 → `NOD-geocave-warm`（health -2）；采硫磺 → `STL-geocave-sulfur`（health -6、bodyTemp +2）；深入 · 成功 `w2` → `NOD-geocave-pool`（health -4、bodyTemp +6）；深入 · 毒气 `w1` → `STL-geocave-gas`（health -15、spirit -4）；离开 → 结束；兜底 → 结束 |
| `NOD-geocave-warm` | node | 卡面 EVT-geocave；进入时 bodyTemp +8、spirit +4 | → 结束 |
| `NOD-geocave-pool` | node | 卡面 EVT-geocave | → `DMD-geocave-pool` |
| `DMD-geocave-pool` | demand | 临时牌 `ACT-soak` / `ACT-gather` / `ACT-fill` / `ACT-back`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 泡池子 → `STL-geocave-spring`（bodyTemp +8、spirit +6、health -4）；再采硫磺 → `STL-geocave-sulfur`（health -6、bodyTemp +2）；灌水 → `STL-geocave-water`（bodyTemp +2）；退出去 → 结束；兜底 → 结束 |
| `STL-geocave-sulfur` | settlement | 奖励 `ITM-sulfur` ×2（0~2） | → 结束 |
| `STL-geocave-spring` | settlement | 奖励 `ITM-sulfur`、`ITM-medkit`（0~1） | → 结束 |
| `STL-geocave-water` | settlement | 奖励 `ITM-water` ×2（0~2） | → 结束 |
| `STL-geocave-gas` | settlement | 惩罚 `EFT-poison`（1~1） | → 结束 |

## 卡牌

事件 `EVT-geocave`（地热洞）｜动作 `ACT-warm`（取暖）、`ACT-gather`（采集）、`ACT-enter`（进入 / 深入）、`ACT-leave`（离开）、`ACT-soak`（泡）、`ACT-fill`（灌水）、`ACT-back`（退回）｜物品 `ITM-sulfur`（硫磺）、`ITM-medkit`（急救包）、`ITM-water`（净水）｜惩罚 `EFT-poison`（毒气）

## 设计备注

- T2 的新结构是**洞底第二段**：深入成功后才看到温泉池，池边有三个不同的“拿法”——泡（回体温 / 精神，但 health -4）、再采硫磺（重复第一段的资源）、灌水（安全但只给水）。
- `ITM-water` 是这组故事里第一次出现的“纯生存资源”；它不解决温度，只解决水分。把它放在地热洞，是因为这里的水是现成、干净、热的。
- 毒气仍然只在第一段的“深入”失败时出现；第二段的水池是安全区，不再掷毒气。这样玩家不会因为“多看一眼”连续吃两次惩罚。
- 洞口取暖仍是纯恢复：+8 体温 / +4 精神，health -2（硫磺气）。它不产出卡牌，适合在长途中间当喘息点。

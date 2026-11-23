# 03 · EVS-ember 篝火余烬

> **复杂度** T1 基础｜**入口** `NOD-ember`（原表 `ember01`）｜**基础** 1.2｜**时段** Day 0.6 / Night 1.6｜**天气** Clear 1.2 / Snow 0.8 / Blizzard 0.3｜**区域** Wilderness 1.0｜**Vars** 无
>
> 一句话：还有余温的灰，烤火还是扒炭？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-ember<br/>发现余烬<br/>EVT-ember"]:::node
    D1{{"DMD-ember-respond<br/>烤火还是扒炭<br/>临时牌 ×3"}}:::demand
    N2["NOD-ember-warm<br/>烤一会儿<br/>卡面 EVT-ember"]:::node
    S1("STL-ember-charcoal<br/>带走炭火<br/>奖励 0~2"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"烤火 / satiety -3"| N2
    D1 -->|"扒炭 / bodyTemp -2"| S1
    D1 -->|"离开"| E1
    N2 --> E1
    S1 --> E1
```

## 节点正文

- `NOD-ember`「发现余烬」：一堆灰，扒开底下还有暗红，手放上去是温的——昨天这里还有人坐着。
- `DMD-ember-respond`「烤火还是扒炭」：这点热气撑不了多久。你是坐下来把手烤开，还是把红炭挖出来带走？
- `NOD-ember-warm`「烤一会儿」：你背对着风坐下，把雪化在铁盒里喝了两口。指尖从刺痛变成发麻，人缓过来了。
- `STL-ember-charcoal`「带走炭火」：你用小刀把还红着的炭块拨进铁罐，手心被烫了一下，罐子很快又凉了。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-ember` | node | 卡面 `EVT-ember` | → `DMD-ember-respond` |
| `DMD-ember-respond` | demand | 临时牌 `ACT-warm` / `ACT-dig` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 烤火 → `NOD-ember-warm`（satiety -3）；扒炭 → `STL-ember-charcoal`（bodyTemp -2）；离开 → 结束；兜底 → 结束 |
| `NOD-ember-warm` | node | 卡面 EVT-ember；进入时 bodyTemp +6、spirit +4 | → 结束 |
| `STL-ember-charcoal` | settlement | 奖励 `ITM-charcoal` ×2（0~2） | → 结束 |

## 卡牌

事件 `EVT-ember`（篝火余烬）｜动作 `ACT-warm`（取暖）、`ACT-dig`（挖）、`ACT-leave`（离开）｜物品 `ITM-charcoal`（炭）｜惩罚 —

## 设计备注

- 「烤火」是少见的纯恢复选项：体温 +6、精神 +4，代价是 3 点饱食度（你坐下来吃了点东西）。它不产出卡牌，适合放在长线旅途中间当喘息点。
- 「扒炭」产出两张炭，但固定掉 2 点体温；手在雪里挖炭的代价是立刻的，不是随机的。
- 权重明显偏夜晚（1.6）：夜里看见一点暗红，比白天看见一堆灰更有诱惑。

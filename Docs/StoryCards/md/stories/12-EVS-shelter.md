# 12 · EVS-shelter 避难所铁门

> **复杂度** T1 基础｜**入口** `NOD-shelter`（原表 `shelter01`）｜**基础** 0.3｜**时段** Day 1 / Night 1.2｜**天气** Clear 1.0 / Snow 1.0 / Blizzard 0.5｜**区域** Wilderness 1.0｜**Vars** 无
>
> 一句话：新锁的铁门，敲还是撬？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-shelter<br/>发现铁门<br/>EVT-shelter"]:::node
    D1{{"DMD-shelter-respond<br/>敲还是撬<br/>临时牌 ×3"}}:::demand
    S1("STL-shelter-gift<br/>门下的东西<br/>奖励 0~1"):::settle
    S2("STL-shelter-breach<br/>撬门进去<br/>奖励 0~2 + 惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"敲门 / spirit +4"| S1
    D1 -->|"撬锁 / health -10, spirit -6"| S2
    D1 -->|"离开"| E1
    S1 --> E1
    S2 --> E1
```

## 节点正文

- `NOD-shelter`「发现铁门」：半埋在雪里的水泥墙，一扇铁门，锁是新的——有人还在用。
- `DMD-shelter-respond`「敲还是撬」：门缝里有热气，门框上的霜比别处薄。你抬手敲，还是把撬棍插进锁舌？
- `STL-shelter-gift`「门下的东西」：门后有人咳嗽了一声，脚步走近又停住。过了很久，门底下滑出一只罐头和一小卷绷带。
- `STL-shelter-breach`「撬门进去」：锁舌弹开的声音在雪地里很响。里面的人缩在角落，你看见桌上还有半锅没喝完的汤。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-shelter` | node | 卡面 `EVT-shelter` | → `DMD-shelter-respond` |
| `DMD-shelter-respond` | demand | 临时牌 `ACT-knock` / `ACT-pry` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 敲门 → `STL-shelter-gift`（spirit +4）；撬锁 → `STL-shelter-breach`（health -10、spirit -6）；离开 → 结束；兜底 → 结束 |
| `STL-shelter-gift` | settlement | 奖励 `ITM-canned-food`、`ITM-medkit`（0~1） | → 结束 |
| `STL-shelter-breach` | settlement | 奖励 `ITM-canned-food`、`ITM-cloth`、`ITM-fuel`（0~2）；惩罚 `EFT-wound`（1~1） | → 结束 |

## 卡牌

事件 `EVT-shelter`（避难所铁门）｜动作 `ACT-knock`（敲门）、`ACT-pry`（撬）、`ACT-leave`（离开）｜物品 `ITM-canned-food`（罐头）、`ITM-medkit`（急救包）、`ITM-cloth`（破布）、`ITM-fuel`（燃料）｜惩罚 `EFT-wound`（伤口）

## 设计备注

- 敲门是「尊重」线：拿得少（0~1），但 spirit +4，没有惩罚。门后的人没有开门，只从门底递了东西——这个距离感是有意的。
- 撬门是「掠夺」线：拿得多（0~2），但 health -10、spirit -6，还强制吃一张伤口。锁是新换的，撬它就要承担「里面是人」的后果。
- 两条线都有结算，但一条是礼物，一条是赃物；牌面上不写道德判断，让玩家自己读。
- 基础权重 0.3：这是稀有事件。新锁说明这里还有人活着，不该随处都是。

# 10 · EVS-thinice 薄冰

> **复杂度** T2 进阶｜**入口** `NOD-thinice`（原表 `thinice01`）｜**基础** 0.8｜**时段** Day 1 / Night 1.5｜**天气** Clear 1.0 / Snow 1.0 / Blizzard 0.5｜**区域** Wilderness 1.0｜**Vars** 无
>
> 一句话：颜色偏深的水面，爬、跑，还是架绳？上了对岸，木屋和冰洞都开着。

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-thinice<br/>发现薄冰<br/>EVT-thinice"]:::node
    D1{{"DMD-thinice-cross<br/>怎么过水面<br/>槽 0 动作 + 槽 1 绳索"}}:::demand
    N2["NOD-thinice-far<br/>到了对岸<br/>卡面 EVT-thinice"]:::node
    D2{{"DMD-thinice-hut<br/>木屋还是冰洞<br/>临时牌 ×4"}}:::demand
    S1("STL-thinice-cache<br/>岸边的旧渔具<br/>奖励 0~2"):::settle
    S2("STL-thinice-hole<br/>冰洞里的鱼<br/>奖励 0~2"):::settle
    S3("STL-thinice-hut<br/>木屋里的东西<br/>奖励 0~2"):::settle
    S4("STL-thinice-soaked<br/>落水<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"匍匐 + 绳索 · 架绳"| N2
    D1 -->|"匍匐 / bodyTemp -3, satiety -4"| N2
    D1 -->|"快跑 · 成功 w2"| N2
    D1 -->|"快跑 · 落水 w1"| S4
    D1 -->|"绕岸"| E1
    N2 --> D2
    D2 -->|"凿冰洞 · 成功 w2 / health -10, bodyTemp -6"| S2
    D2 -->|"凿冰洞 · 落水 w1"| S4
    D2 -->|"搜木屋 / bodyTemp -1"| S3
    D2 -->|"只拿岸边的"| S1
    D2 -->|"离开"| E1
    S1 --> E1
    S2 --> E1
    S3 --> E1
    S4 --> E1
```

## 节点正文

- `NOD-thinice`「发现薄冰」：前面的水面看着冻实了，但中间那块颜色偏深，可能还很薄。
- `DMD-thinice-cross`「怎么过水面」：冰面有旧裂纹，中间那块还在渗水。爬过去、跑过去，还是沿着岸绕？
- `NOD-thinice-far`「到了对岸」：你上了岸，裤脚冻成硬壳。岸边有一间歪斜的渔屋，屋顶压着雪；再往前，冰面上有一个被雪盖住的旧冰洞。
- `DMD-thinice-hut`「木屋还是冰洞」：渔屋的门没锁，冰洞的雪面上有新鲜的爪印。你是砸开冰洞、搜木屋，还是只拿岸边够得着的？
- `STL-thinice-cache`「岸边的旧渔具」：你从雪里抽出几根旧鱼竿，旁边有一只罐头、一卷绳和半桶燃料。
- `STL-thinice-hole`「冰洞里的鱼」：你砸开冰洞，水下的鱼被震得翻上来；旁边还卡着一只旧绳圈和半桶没冻的燃料。
- `STL-thinice-hut`「木屋里的东西」：屋里有一堆干柴、几块布和一只罐头；炉子冷了很久，但墙还能挡风。
- `STL-thinice-soaked`「落水」：冰面在你脚下碎开，水冷得像刀。你抓住背包带爬回冰沿，衣服已经湿透。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-thinice` | node | 卡面 `EVT-thinice` | → `DMD-thinice-cross` |
| `DMD-thinice-cross` | demand | 临时牌 `ACT-sneak` / `ACT-run` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-rope` | 匍匐 + 绳（`slot0=="ACT-sneak" && slot1=="ITM-rope"`）→ `NOD-thinice-far`；匍匐（`slot0=="ACT-sneak" && slot1!="ITM-rope"`）→ `NOD-thinice-far`（bodyTemp -3、satiety -4）；快跑 · 成功 `w2`（`slot0=="ACT-run"`）→ `NOD-thinice-far`；快跑 · 落水 `w1`（同条件）→ `STL-thinice-soaked`（health -15、bodyTemp -10）；绕岸 → 结束；兜底 → 结束 |
| `NOD-thinice-far` | node | 卡面 EVT-thinice | → `DMD-thinice-hut` |
| `DMD-thinice-hut` | demand | 临时牌 `ACT-chip` / `ACT-search` / `ACT-take` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 凿冰洞 · 成功 `w2` → `STL-thinice-hole`（health -10、bodyTemp -6）；凿冰洞 · 落水 `w1` → `STL-thinice-soaked`（health -15、bodyTemp -10）；搜木屋 → `STL-thinice-hut`（bodyTemp -1）；只拿岸边的 → `STL-thinice-cache`；离开 → 结束；兜底 → 结束 |
| `STL-thinice-cache` | settlement | 奖励 `ITM-canned-food`、`ITM-rope`、`ITM-fuel`（0~2） | → 结束 |
| `STL-thinice-hole` | settlement | 奖励 `ITM-canned-food` ×2、`ITM-rope`、`ITM-fuel`（0~2） | → 结束 |
| `STL-thinice-hut` | settlement | 奖励 `ITM-cloth`、`ITM-firewood`、`ITM-canned-food`（0~2） | → 结束 |
| `STL-thinice-soaked` | settlement | 惩罚 `EFT-frostbite`（1~1） | → 结束 |

## 卡牌

事件 `EVT-thinice`（薄冰）｜动作 `ACT-sneak`（轻手轻脚）、`ACT-run`（快跑 / 冲刺）、`ACT-leave`（离开）、`ACT-chip`（凿冰）、`ACT-search`（翻找 / 搜索）、`ACT-take`（拿走 / 收下）｜物品 `ITM-rope`（绳索；手牌 + 奖励）、`ITM-canned-food`（罐头）、`ITM-fuel`（燃料）、`ITM-cloth`（破布）、`ITM-firewood`（干柴捆）｜惩罚 `EFT-frostbite`（冻伤）

## 设计备注

- T2 的新结构是**过冰之后的分岔**：木屋是稳的（bodyTemp -1，拿布 / 柴 / 罐头），冰洞是赚的（2/3 成功拿双份罐头 + 绳 + 燃料，1/3 再落一次水）。
- 冰洞的落水复用同一个 `STL-thinice-soaked`：玩家可能在同一事件里掉两次水，第二次会更疼——这是有意的“贪心惩罚”。
- 绳索在第一段是安全线；没带绳的人也能匍匐，只是掉 3 体温 / 4 饱食。第二段不需要绳，冰洞靠手和运气。
- 木屋和冰洞都不是“必须去”：只拿岸边的、直接离开都能结束。T2 的复杂度来自“多一个可去的地方”，不是强制更长。

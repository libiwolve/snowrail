# 19 · EVS-icecave 天然冰洞

> **复杂度** T3 复杂｜**入口** `NOD-icecave`（原表 `ice01`）｜**基础** 0.7｜**时段** Day 1 / Night 1｜**天气** Clear 1.1 / Snow 1.0 / Blizzard 0.5｜**区域** Wilderness 1.0｜**Vars** `story.chipped = 0`
>
> 一句话：蓝光的冰洞，凿冰还是深入？冰壁里冻着一只背包，后面还有一道更蓝的缝。

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-icecave<br/>发现冰洞<br/>EVT-icecave"]:::node
    D1{{"DMD-icecave-enter<br/>凿冰还是进去<br/>临时牌 ×3"}}:::demand
    N2["NOD-icecave-hall<br/>冰洞大厅<br/>卡面 EVT-icecave"]:::node
    D2{{"DMD-icecave-hall<br/>凿墙、深入还是退<br/>临时牌 ×4"}}:::demand
    N3["NOD-icecave-frozen<br/>冻住的背包<br/>卡面 EVT-icecave"]:::node
    D3{{"DMD-icecave-frozen<br/>凿开还是只拿表面<br/>临时牌 ×4"}}:::demand
    S1("STL-icecave-ice<br/>冰块<br/>奖励 0~2"):::settle
    S2("STL-icecave-cache<br/>冻住的行李表面<br/>奖励 0~2"):::settle
    S3("STL-icecave-frozen-loot<br/>冰里的背包<br/>奖励 0~2"):::settle
    S4("STL-icecave-blue<br/>蓝光缝后面<br/>奖励 0~2"):::settle
    S5("STL-icecave-fall<br/>冰面裂开<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"凿冰 / bodyTemp -2"| S1
    D1 -->|"进去"| N2
    D1 -->|"离开"| E1
    N2 --> D2
    D2 -->|"凿墙上的蓝冰 / bodyTemp -3"| N3
    D2 -->|"继续深入 · 成功 w2"| N3
    D2 -->|"继续深入 · 冰面裂开 w1"| S5
    D2 -->|"凿冰块 / bodyTemp -2"| S1
    D2 -->|"退出去"| E1
    N3 --> D3
    D3 -->|"凿开背包 · 成功 w2 / health -6, bodyTemp -4"| S3
    D3 -->|"凿开背包 · 裂开 w1"| S5
    D3 -->|"只拿露出来的"| S2
    D3 -->|"钻进蓝光缝（chipped = 1）"| S4
    D3 -->|"退出去"| E1
    S1 --> E1
    S2 --> E1
    S3 --> E1
    S4 --> E1
    S5 --> E1
```

## 节点正文

- `NOD-icecave`「发现冰洞」：冰崖上裂着一道口子，里面泛着蓝光，地面是镜面一样的冰。
- `DMD-icecave-enter`「凿冰还是进去」：洞口不高，得弯着腰。你是先在洞口凿几块冰，还是直接进去看看蓝光从哪来？
- `NOD-icecave-hall`「冰洞大厅」：里面比洞口大得多，冰壁把光折成一层一层的蓝。脚下是镜面，能看见自己的影子。大厅尽头有一面更亮的蓝冰墙，墙里冻着一只背包。
- `DMD-icecave-hall`「凿墙、深入还是退」：蓝冰墙后面像是空的，背包离你只有一臂远。你是凿墙、从旁边绕进去，还是先在墙边凿几块冰？
- `NOD-icecave-frozen`「冻住的背包」：背包被冻在冰壁里，只露出背带和一半帆布。冰层后面还有一道更窄的蓝缝，光从里面透出来。
- `DMD-icecave-frozen`「凿开还是只拿表面」：冰很硬，背包的带子一碰就碎。你是凿开冰层、只拿露出来的东西，还是钻进那道蓝缝？
- `STL-icecave-ice`「冰块」：你凿下几块干净的冰，装进锅里。冰在背包里化得很慢，但至少是水。
- `STL-icecave-cache`「冻住的行李表面」：你从冰面上抠出几块废铁、布和一只没开的罐头，背包主体还在冰里。
- `STL-icecave-frozen-loot`「冰里的背包」：包里有一只急救包、一张地图残页、几块废铁和几块冻硬的布。
- `STL-icecave-blue`「蓝光缝后面」：缝后面是一个更小的冰室，地上散着几块干净的冰、一只急救包和一张被冰封住的地图残页。
- `STL-icecave-fall`「冰面裂开」：镜面在你脚下裂成几块，你整个人滑进冰缝，肩膀撞在冰壁上。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-icecave` | node | 卡面 `EVT-icecave` | → `DMD-icecave-enter` |
| `DMD-icecave-enter` | demand | 临时牌 `ACT-chip` / `ACT-enter` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 凿冰 → `STL-icecave-ice`（bodyTemp -2）；进去 → `NOD-icecave-hall`；离开 → 结束；兜底 → 结束 |
| `NOD-icecave-hall` | node | 卡面 EVT-icecave | → `DMD-icecave-hall` |
| `DMD-icecave-hall` | demand | 临时牌 `ACT-chip` / `ACT-enter` / `ACT-carve` / `ACT-back`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 凿墙上的蓝冰 → `NOD-icecave-frozen`（`story.chipped=1`、bodyTemp -3）；继续深入 · 成功 `w2` → `NOD-icecave-frozen`；继续深入 · 冰面裂开 `w1` → `STL-icecave-fall`（health -15、bodyTemp -6）；凿冰块 → `STL-icecave-ice`（bodyTemp -2）；退出去 → 结束；兜底 → 结束 |
| `NOD-icecave-frozen` | node | 卡面 EVT-icecave | → `DMD-icecave-frozen` |
| `DMD-icecave-frozen` | demand | 临时牌 `ACT-chip` / `ACT-take` / `ACT-enter` / `ACT-back`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 凿开背包 · 成功 `w2` → `STL-icecave-frozen-loot`（health -6、bodyTemp -4）；凿开背包 · 裂开 `w1` → `STL-icecave-fall`（health -10、bodyTemp -4）；只拿露出来的 → `STL-icecave-cache`；钻进蓝光缝（`slot0=="ACT-enter" && story.chipped==1`）→ `STL-icecave-blue`（health -5、bodyTemp -2）；退出去 → 结束；兜底 → 结束 |
| `STL-icecave-ice` | settlement | 奖励 `ITM-ice` ×2（0~2） | → 结束 |
| `STL-icecave-cache` | settlement | 奖励 `ITM-scrap`、`ITM-cloth`、`ITM-canned-food`（0~2） | → 结束 |
| `STL-icecave-frozen-loot` | settlement | 奖励 `ITM-medkit`、`ITM-map-fragment`、`ITM-scrap`、`ITM-cloth`（0~2） | → 结束 |
| `STL-icecave-blue` | settlement | 奖励 `ITM-ice` ×2、`ITM-medkit`、`ITM-map-fragment`（0~2） | → 结束 |
| `STL-icecave-fall` | settlement | 惩罚 `EFT-frostbite`（1~1） | → 结束 |

## 卡牌

事件 `EVT-icecave`（天然冰洞）｜动作 `ACT-chip`（凿冰）、`ACT-enter`（进入 / 深入）、`ACT-leave`（离开）、`ACT-carve`（凿冰块）、`ACT-back`（退回）、`ACT-take`（拿走 / 收下）｜物品 `ITM-ice`（冰块）、`ITM-medkit`（急救包）、`ITM-map-fragment`（地图残页）、`ITM-scrap`（废铁）、`ITM-cloth`（破布）、`ITM-canned-food`（罐头）｜惩罚 `EFT-frostbite`（冻伤）

## 设计备注

- T3 的核心是**隐藏房间**：大厅的蓝冰墙不是单纯的“凿冰”，凿开它会把 `story.chipped` 置 1；只有置 1 之后，冻背包那间的“蓝光缝”才会成为可选项。玩家如果只是“继续深入”走到冻背包，没有凿墙，就看不到蓝光缝。
- 三个房间对应三种收益：洞口 / 大厅的冰是水；冻背包表面是废铁 / 布 / 罐头；凿开背包是急救包 / 地图残页；蓝光缝是冰 + 急救包 + 地图残页的隐藏组合。
- 两次“冰面裂开”都走同一个 `STL-icecave-fall`，但凿背包失败的 health -10 比继续深入的 -15 轻一点——越靠近目标，摔得越没那么深。
- T3 不是“每走一步都掷骰子”：凿墙、凿冰、拿表面都是确定性的；只有“继续深入”和“凿开背包”是 2/3。这样玩家能控制风险，而不是被连续随机惩罚。

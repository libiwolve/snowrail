# EVS-household 荒野住户

> **复杂度** T2 进阶｜**入口** `NOD-household-find`｜**地图依据** `household:`｜**基础** 1｜**时段** Day 1 / Night 1｜**天气** Clear 1 / Snow 1 / Blizzard 1｜**区域** all 1｜**Vars** `story.trust = 0`
>
> 地图依据 `household:`（`AtlasEventRules` 既有地点资格，沿用原提案，不新增规则）｜权重为原提案占位值，本文件不重平衡
>
> 一句话：荒野中的小屋仍有人居住。是否愿意接待、是否有物资，需要另行了解。

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-household-find<br/>荒野住户<br/>EVT-household"]:::node
    D1{{"DMD-household-approach<br/>怎么过去<br/>临时牌 ×3"}}:::demand
    N2["NOD-household-door<br/>门口<br/>卡面 EVT-household-door"]:::node
    D2{{"DMD-household-door<br/>怎么开口<br/>槽 0 动作 + 槽 1 罐头"}}:::demand
    N3["NOD-household-hearth<br/>炉边<br/>卡面 EVT-household-hearth"]:::node
    D3{{"DMD-household-shed<br/>后院的棚屋<br/>槽 0 动作 + 槽 1 工具包"}}:::demand
    S1("STL-household-provision<br/>他们分给你的<br/>奖励 0~2"):::settle
    S2("STL-household-turnedout<br/>被赶出门<br/>惩罚 1"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"敲门"| N2
    D1 -->|"干等 / bodyTemp -2, satiety -2"| N2
    D1 -->|"离开"| E1
    N2 --> D2
    D2 -->|"说明来意 / trust = 1"| N3
    D2 -->|"分食物 + 罐头 / trust = 1, spirit +8"| N3
    D2 -->|"硬闯 · 门没顶住 w2 / trust = 0, spirit -6"| N3
    D2 -->|"硬闯 · 被推出门 w1"| S2
    D2 -->|"离开"| E1
    N3 --> D3
    D3 -->|"开口问（trust = 1）/ spirit +4"| S1
    D3 -->|"用工具撬 / spirit -8, bodyTemp -2"| S1
    D3 -->|"自己翻 · 摸到东西 w2 / spirit -8, bodyTemp -2"| S1
    D3 -->|"自己翻 · 被听见 w1"| S2
    D3 -->|"离开"| E1
    S1 --> E1
    S2 --> E1
```

## 节点正文

- `NOD-household-find`「荒野住户」：雪坡背风处有一间小屋，铁皮烟囱里的烟直着往上冒，门口扫出一小块干地，绳上晾着几件小孩子的衣服。荒野中的小屋仍有人居住。是否愿意接待、是否有物资，需要另行了解。
- `DMD-household-approach`「怎么过去」：门是几块木板拼的，缝里透出一点黄光；烟囱的烟说明人就在里面。敲门、在门外干等，还是走开？
- `NOD-household-door`「门口」：门开了一条缝，一个中年女人挡在缝里，身后有小孩的脚在往后退。她先看你的手，再看你身后的雪。
- `DMD-household-door`「怎么开口」：她没有关门，也没有让开。说明来意、把吃的先递过去、硬挤进去，还是离开？
- `NOD-household-hearth`「炉边」：屋子只有一间，炉子里烧着碎木头，床边坐着一位老人和一个孩子。她把黑锅从火上挪开半寸，算是给炉边腾了个位置。屋后还有一间搭出来的棚屋，门上挂着锁。
- `DMD-household-shed`「后院的棚屋」：棚屋门口堆着几只木箱，锁是新的，钥匙挂在她腰上。开口问一句、用工具撬开、自己伸手去翻，还是走？
- `STL-household-provision`「他们分给你的」：她从箱底翻出两样东西，用布包好递到你手上，又往你口袋里塞了一把炭。老人朝门口抬了抬下巴，意思是趁天还没黑。
- `STL-household-turnedout`「被赶出门」：门在你面前关上，插销落下的声音比风还响。你在雪里站了一会儿，手指先白了。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-household-find` | node | 卡面 `EVT-household` | → `DMD-household-approach` |
| `DMD-household-approach` | demand | 临时牌 `ACT-knock` / `ACT-wait` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 敲门 → `NOD-household-door`；在门外干等 → `NOD-household-door`（bodyTemp -2、satiety -2）；离开 → 结束；兜底 → 结束 |
| `NOD-household-door` | node | 卡面 `EVT-household-door` | → `DMD-household-door` |
| `DMD-household-door` | demand | 临时牌 `ACT-talk` / `ACT-share` / `ACT-force` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-canned-food` | 说明来意 → `NOD-household-hearth`（`story.trust=1`）；分他一点食物（`slot0=="ACT-share" && slot1=="ITM-canned-food"`）→ `NOD-household-hearth`（`story.trust=1`、spirit +8）；硬闯 · 门没顶住 `w2`（`slot0=="ACT-force"`）→ `NOD-household-hearth`（`story.trust=0`、spirit -6）；硬闯 · 被推出门 `w1`（同条件）→ `STL-household-turnedout`（spirit -4）；离开 → 结束；兜底 → 结束 |
| `NOD-household-hearth` | node | 卡面 `EVT-household-hearth` | → `DMD-household-shed` |
| `DMD-household-shed` | demand | 临时牌 `ACT-talk` / `ACT-pry` / `ACT-search` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-toolkit` | 开口问一句（`slot0=="ACT-talk" && story.trust==1`）→ `STL-household-provision`（spirit +4）；用工具撬开（`slot0=="ACT-pry" && slot1=="ITM-toolkit"`）→ `STL-household-provision`（spirit -8、bodyTemp -2）；自己翻 · 摸到东西 `w2`（`slot0=="ACT-search"`）→ `STL-household-provision`（spirit -8、bodyTemp -2）；自己翻 · 被听见 `w1`（同条件）→ `STL-household-turnedout`（spirit -4）；离开 → 结束；兜底 → 结束 |
| `STL-household-provision` | settlement | 奖励 `ITM-canned-food`、`ITM-charcoal`、`ITM-cloth`（0~2） | → 结束 |
| `STL-household-turnedout` | settlement | 惩罚 `EFT-frostbite`（1~1） | → 结束 |

## 卡牌

事件 `EVT-household`（荒野住户）、`EVT-household-door`（门口；内部 NOD 待补卡）、`EVT-household-hearth`（炉边；内部 NOD 待补卡）｜动作 `ACT-knock`（敲门）、`ACT-wait`（干等）、`ACT-leave`（离开）、`ACT-talk`（交谈）、`ACT-share`（分食物）、`ACT-force`（硬掰 / 砸）、`ACT-pry`（撬）、`ACT-search`（翻找 / 搜索）｜物品 `ITM-canned-food`（罐头；槽 1 手牌判定 + 奖励）、`ITM-toolkit`（工具包；槽 1 手牌判定）、`ITM-charcoal`（炭）、`ITM-cloth`（破布）｜惩罚 `EFT-frostbite`（冻伤）

## 设计备注

- 原提案的 ID、入口 `NOD-household-find`、地图依据 `household:`、描述与权重（基础 1、昼夜 1/1、天气 all 1、区域 all 1）全部保留，权重仍是未平衡占位值，本文件不重平衡。
- T2 结构是**状态门槛 + 一次回头**：门口那段决定 `story.trust`（说明来意或分食物为 1，硬闯为 0），炉边之后才用到它；`trust==0` 的人进得来屋，但后院只剩撬和翻两条路。
- 两处风险都用同条件双出口，没有随机数：硬闯是 `slot0=="ACT-force"` 的 `w2/w1`，翻棚屋是 `slot0=="ACT-search"` 的 `w2/w1`。成功 2/3 拿东西，失败 1/3 被推回雪里。
- 分食物用槽 1 的可选罐头，不做“必带工具才能过”的强制槽；工具包同理，只影响“撬开更稳”，不带也能翻。
- 结算只有两个：拿到东西走 `STL-household-provision`，被赶出门走 `STL-household-turnedout`（`EFT-frostbite`）。摔打、挨骂、被推出门归到同一个惩罚，避免结算表膨胀；硬闯和翻棚屋的失手因此共用终点，只差 spirit。
- 三个 NOD 各有一张卡：入口 `EVT-household` 命名仍是「荒野住户」，卡面描述用 `NOD-household-find` 正文原文；`EVT-household-door`、`EVT-household-hearth` 目前不存在，是待补卡，不复用入口卡。
- 刻意没写“要不要留宿”：本轮事件不推进时间，所以这一家人只给东西、不提供过夜；老人那句“趁天还没黑”只是场景语气，不是时钟。
- 卡牌只取现有 47 张动作中的 8 张、21 张物品中的 4 张、3 张效果中的 `EFT-frostbite`；没有新增任何 id。

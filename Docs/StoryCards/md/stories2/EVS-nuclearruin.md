# EVS-nuclearruin 核坑军址

> **复杂度** T2 进阶｜**入口** `NOD-nuclearruin-find`｜**基础** 1（未平衡提案值，原样保留）｜**时段** Day 1 / Night 1（未平衡）｜**天气** all 1（未平衡）｜**区域** all 1（未平衡）｜**地图依据** `impact:`｜**Vars** `story.plateRead = 0`
>
> 一句话：弹坑边的围网断了，井盖错着位；先读那块警戒牌，还是直接过去撬检修箱？

## 节点图

```mermaid
flowchart TD
    classDef node fill:#e8f0fe,stroke:#4a6fa5,color:#1b2a41
    classDef demand fill:#fff4e5,stroke:#b7791f,color:#4a2c00
    classDef settle fill:#e9f7ef,stroke:#2f855a,color:#1c4532
    classDef terminal fill:#f2f2f2,stroke:#888,color:#333,stroke-dasharray:4

    N1["NOD-nuclearruin-find<br/>核坑军址<br/>EVT-nuclearruin"]:::node
    D1{{"DMD-nuclearruin-approach<br/>先读牌还是先进去<br/>临时牌 ×3"}}:::demand
    N2["NOD-nuclearruin-fence<br/>断网缺口<br/>卡面 EVT-nuclearruin-fence"]:::node
    D2{{"DMD-nuclearruin-hatch<br/>开不开盖<br/>槽 0 动作 + 槽 1 工具"}}:::demand
    S1("STL-nuclearruin-box<br/>井圈侧的检修箱<br/>奖励 0~2"):::settle
    S2("STL-nuclearruin-collapse<br/>检修架滑下来<br/>惩罚 1"):::settle
    S3("STL-nuclearruin-edge<br/>坑缘的残件<br/>奖励 0~2"):::settle
    E1((结束)):::terminal

    N1 --> D1
    D1 -->|"读完警戒牌 / plateRead = 1, bodyTemp -2"| N2
    D1 -->|"检查围网缺口 / bodyTemp -1"| N2
    D1 -->|"直接进去 / health -4"| N2
    D1 -->|"离开"| E1
    N2 --> D2
    D2 -->|"按牌上的顺序平推 · plateRead = 1 / health -6, bodyTemp -2"| S1
    D2 -->|"直接抬盖 · 推开 w2"| S1
    D2 -->|"直接抬盖 · 检修架滑落 w1"| S2
    D2 -->|"用工具撬箱 / satiety -3"| S1
    D2 -->|"徒手抠扣位 · 成功 w2"| S1
    D2 -->|"徒手抠扣位 · 扣位崩开 w1"| S2
    D2 -->|"只捡坑缘"| S3
    D2 -->|"退回"| E1
    S1 --> E1
    S2 --> E1
    S3 --> E1
```

## 节点正文

- `NOD-nuclearruin-find`「核坑军址」：旧军事设施与围网的残迹散在弹坑周围。坑缘的雪被掀开过一圈，露出下面灰白的碎混凝土；围网从坡上斜着断进坑里，杆子朝外倒。坑底是深色的，看不出深浅。坑对面立着一处六边形井圈，盖板错着位，塌下来的检修架横在上面，断缆垂在风里。
- `DMD-nuclearruin-approach`「先读牌还是先进去」：围网缺口外半埋着一块警戒牌，字被雪盖了一半；缺口里的铁丝断口朝外翻，脚下的地台是碎的。你是蹲下把牌子上的字读完，还是直接从缺口进去？
- `NOD-nuclearruin-fence`「断网缺口」：缺口里是一段碎裂的混凝土地台，踩上去会响。井圈就立在地台中央，六条边往下收，盖面暗黄色的警戒漆断断续续；滑轨里塞满冰，盖板向一侧错了半掌宽。检修箱嵌在井圈侧面，箱盖半开，扣位上挂着一层白霜。
- `DMD-nuclearruin-hatch`「开不开盖」：盖板只能沿滑轨平推，抬是抬不动的；检修箱就在手边，扣位是死的。塌下来的检修架压着半边盖面，你站的位置正好在它下面。推开盖看一眼、撬开检修箱，还是只捡坑缘的东西？
- `STL-nuclearruin-box`「井圈侧的检修箱」：箱里是一只还扣得上的工具包、一只急救包，和一张折成四折的配线图残页；箱底有干掉的油泥，图上的字洇开了一半。你把东西塞进内袋，箱盖扣回去。
- `STL-nuclearruin-collapse`「检修架滑下来」：你使的那一下让压着盖面的检修架动了，它顺着井圈滑下来，断缆带着碎混凝土一起抽在你肩上。你退到地台边缘才站住，耳朵里全是响。
- `STL-nuclearruin-edge`「坑缘的残件」：你没靠近井圈，只在坑缘的碎混凝土里翻：几块废铁、一卷没烂透的布、一只被石头压瘪的罐头。坑底的风从下往上灌，带一点铁锈味。

## 模块表

| 模块 | 类型 | 内容 | 出口 / 效果 |
|---|---|---|---|
| `NOD-nuclearruin-find` | node | 卡面 `EVT-nuclearruin`（核坑军址） | → `DMD-nuclearruin-approach` |
| `DMD-nuclearruin-approach` | demand | 临时牌 `ACT-read` / `ACT-check` / `ACT-enter` / `ACT-leave`；槽 0 临时动作牌（必填，只接受本模块临时牌） | 读完警戒牌（`slot0=="ACT-read"`）→ `NOD-nuclearruin-fence`（`story.plateRead=1`、bodyTemp -2）；检查围网缺口（`slot0=="ACT-check"`）→ `NOD-nuclearruin-fence`（bodyTemp -1）；直接进去（`slot0=="ACT-enter"`）→ `NOD-nuclearruin-fence`（health -4）；离开 → 结束；兜底 → 结束 |
| `NOD-nuclearruin-fence` | node | 卡面 `EVT-nuclearruin-fence`（断网缺口） | → `DMD-nuclearruin-hatch` |
| `DMD-nuclearruin-hatch` | demand | 临时牌 `ACT-open` / `ACT-pry` / `ACT-take` / `ACT-back`；槽 0 临时动作牌（必填，只接受本模块临时牌）；槽 1 可选物品 `ITM-toolkit` | 按牌上的顺序平推（`slot0=="ACT-open" && story.plateRead==1`）→ `STL-nuclearruin-box`（health -6、bodyTemp -2）；直接抬盖 · 推开 `w2`（`slot0=="ACT-open" && story.plateRead!=1`）→ `STL-nuclearruin-box`（health -10）；直接抬盖 · 检修架滑落 `w1`（同条件）→ `STL-nuclearruin-collapse`（health -20、bodyTemp -4）；用工具撬箱（`slot0=="ACT-pry" && slot1=="ITM-toolkit"`）→ `STL-nuclearruin-box`（satiety -3）；徒手抠扣位 · 成功 `w2`（`slot0=="ACT-pry" && slot1!="ITM-toolkit"`）→ `STL-nuclearruin-box`（health -6）；徒手抠扣位 · 扣位崩开 `w1`（同条件）→ `STL-nuclearruin-collapse`（health -18、bodyTemp -4）；只捡坑缘的东西（`slot0=="ACT-take"`）→ `STL-nuclearruin-edge`；退回（`slot0=="ACT-back"`）→ 结束；兜底 → 结束 |
| `STL-nuclearruin-box` | settlement | 奖励 `ITM-toolkit`、`ITM-medkit`、`ITM-map-fragment`（0~2） | → 结束 |
| `STL-nuclearruin-collapse` | settlement | 惩罚 `EFT-wound`（1~1） | → 结束 |
| `STL-nuclearruin-edge` | settlement | 奖励 `ITM-scrap`、`ITM-cloth`、`ITM-canned-food`（0~2） | → 结束 |

## 卡牌

事件 `EVT-nuclearruin`（核坑军址）、`EVT-nuclearruin-fence`（断网缺口）｜动作 `ACT-read`（读）、`ACT-check`（检查 / 观察 / 探路）、`ACT-enter`（进入 / 深入）、`ACT-leave`（离开）、`ACT-open`（打开）、`ACT-pry`（撬）、`ACT-take`（拿走 / 收下）、`ACT-back`（退回）｜物品 `ITM-toolkit`（工具包；手牌判定）、`ITM-medkit`（急救包）、`ITM-map-fragment`（地图残页）、`ITM-scrap`（废铁）、`ITM-cloth`（破布）、`ITM-canned-food`（罐头）｜惩罚 `EFT-wound`（伤口）

## 设计备注

- 保留项：ID `EVS-nuclearruin`、中文名「核坑军址」、入口 `NOD-nuclearruin-find`、地图依据 `impact:`、提案描述「旧军事设施与围网的残迹散在弹坑周围。」（作为入口节点首句原样保留）、权重（基础 1、昼夜 1/1、天气 all 1、区域 all 1）全部不变，未重新平衡。
- 现场只写地图上真实存在的东西：坑缘覆雪的碎混凝土、倒向外侧的围网杆、深色坑底、六边井圈、错位厚盖与塞冰的滑轨、暗黄警戒漆、塌下来的检修架、垂着的断缆、嵌在井圈侧面的检修箱。不放大建筑，不加塔台、岗楼、警报或任何可运行的军用系统。
- **不写地下内部**：盖板推开只到「井筒是空的、看不到底」，玩家不下井；坑只到坑缘。地图只有地表井口，没有地下内容，剧情不假装有。
- T2 的第一个结构是**状态门槛**：`story.plateRead` 只能靠「读完警戒牌」得到，检查围网缺口不给。读懂的人知道厚盖是滑轨式、必须整片平推，也知道自己该站在哪一侧，于是 `ACT-open` 变成稳定出口；没读的人抬盖只能赌。
- 第二个结构是**风险分支**：抬盖与徒手抠扣位都走 `w2` 成功 / `w1` 检修架滑落，两条出口条件完全相同，不引入随机数。`ITM-toolkit` 不是唯一解，只是把赌注换成一次确定的 `satiety -3`；槽 1 始终是可选项，强制槽只收本模块临时牌，不存在「必带工具才能过」。
- 读牌要蹲在风口里，代价是 `bodyTemp -2`；直接闯缺口省下这一步，代价是 `health -4`（碎地台边缘塌了一下）。三条路都能进缺口，差别在于进去时你知道多少，而不是能不能进。
- `ACT-take` 是「不靠近井口」的低风险出口：只拿坑缘的废铁、布和罐头，拿不到工具与图纸。`ACT-back` 是「已经到井圈了但不碰」的退路，什么都不给。两者让玩家在「已经走到这里」之后还有真正的收手选择。
- 结算只给现场能解释的东西：检修箱里是工具包、急救包和配线图残页；坑缘只有废铁、破布、一只压瘪的罐头。不给御寒衣物、绳索、燃料——这不是补给点。
- **辐射仍是未模拟项**：地图记录的 `radiationStatus=NotSimulated` 不被剧情推翻。本故事不写剂量数字、不写风向扩散、不写水源或聚落失效，也不把 `EFT-poison` 借来冒充辐射；坑缘的 `health` / `bodyTemp` 扣减只表达「在风口和碎混凝土上站久了」的体力与寒冷代价。`EFT-wound` 只结算检修架砸落这一下机械伤害。
- 与 `EVS-nucleargap` 分工：断轨、线路中断与「坑那边还有路」归核坑断线那条故事；本故事只写军址地表（围网、井口、检修箱），不复述铁路断口，避免两条故事讲同一件事。
- 强制槽只收本模块 `tempCards`：两个 demand 的槽 0 都只列本模块临时动作牌；槽 1 只做可选 `ITM-*`。
- 不写时间推进：没有歇脚、过夜、等待、时间流逝的模块或结算；昼夜权重仍都是 1，不在本轮调整。
- 现场没有人，也不解释这处设施当年做什么；「物是人非」只由断缆、错位井盖、半开的检修箱和读不完的警戒牌暗示。
- 卡面状态：入口卡 `EVT-nuclearruin` 是原提案已有的待做卡；内部节点卡 `EVT-nuclearruin-fence` 是本次新增缺口，当前都不存在，不要当成已落库卡面。卡面标题取 NOD 中文名，卡面描述取节点正文原文。

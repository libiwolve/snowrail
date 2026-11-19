# 通用事件节点设计 · 总览

> 2026-11-18 ｜ 状态：**22 条通用事件已落 EventStory JSON + NOD 卡**。
> 范围：`Docs/CleverXiaobai/stories/` 下 22 条野外发现事件。
> 分区：**本目录 = 通用事件（Common）**；`stories2/` = 沙盘事件（Sandbox）。
> 每条故事一份文件：**Mermaid 节点图 + 节点正文 + 模块表 + 卡牌清单 + 设计备注**。
> 运行时文件在 `Project/snowrail/Assets/Resources/EventData/Common/EVS-*.json`。

---

## 一、怎么看

- VS Code 装 `Markdown Preview Mermaid Support`，或 GitHub / Typora 直接预览。
- 图例：

| 形状 | 含义 |
|---|---|
| 蓝色矩形 | `node` 事件节点：出示一张牌，玩家点「继续」 |
| 橙色六边形 | `demand` 回应需求：给槽位，玩家拖牌回应 |
| 绿色圆角 | `settlement` 结算：摊开候选牌，玩家选奖励 / 惩罚 |
| 灰色圆 | 事件结束（`to: null` 或没有出口） |

- 每份故事开头有 **复杂度 T1–T4**；同层结构相近，跨层才是不同的结构（见 §四）。
- 每份故事末尾的「卡牌」行写成 `id`（名称）：括号里是当前卡牌定义名，id 与 `卡牌总表` 一致。
- 边上的 `w2 / w1` 是**出口相对权重**（不是百分比）；`?条件` 是出口条件。
- 每条 `demand` 都有一条**无条件兜底出口 → 结束**，为了图面干净不在图中画，表里会写。
- 表里的 `health -6` 是简写，等于 JSON：

```json
{ "set": "char.health", "op": "add", "value": "-6" }
```

| 表里的简写 | JSON 字段 |
|---|---|
| `health -6` | `char.health`，`op: "add"`，`value: "-6"` |
| `satiety -6` | `char.satiety` |
| `hydration -6` | `char.hydration` |
| `bodyTemp -2` | `char.bodyTemperature` |
| `spirit +4` | `char.spirit` |

> 全部是**整数**；体温字段本身是 float，但事件层只写整数（`-2` 可以，`-0.5` 载入报错）。

---

## 二、命名规范

沿用 `2026-11-06-故事事件-理解确认.md` 已定的前缀：

| 对象 | 前缀 | 本目录例子 |
|---|---|---|
| 故事 EventStory | `EVS-` | `EVS-wreck` |
| 事件节点 node | `NOD-` | `NOD-wreck`、`NOD-wreck-inside` |
| 回应 demand | `DMD-` | `DMD-wreck-approach` |
| 结算 settlement | `STL-` | `STL-wreck-good`、`STL-wreck-damaged` |
| 事件卡 Event | `EVT-` | `EVT-wreck` |
| 动作卡 Action | `ACT-` | `ACT-pry`、`ACT-take`、`ACT-leave` |
| 物品卡 Item | `ITM-` | `ITM-scrap` |
| 惩罚卡 Effect | `EFT-` | `EFT-frostbite` |

### 原表入口 id 的处理

原表写的是 `wreck01` / `corpse01` / `ember01`……这是临时入口名，不是项目里的模块命名方式。
本设计统一改成：

```
wreck01   → NOD-wreck
corpse01  → NOD-corpse
ember01   → NOD-ember
...
```

故事 id 不变（`EVS-wreck` 等）。如果一定要保留 `wreck01`，只改入口模块这一个 id，图里其余 id 不受影响。

<details>
<summary>完整对照（22 条，点开）</summary>

| 原表入口 | 本设计入口 | 原表入口 | 本设计入口 |
|---|---|---|---|
| `wreck01` | `NOD-wreck` | `shelter01` | `NOD-shelter` |
| `corpse01` | `NOD-corpse` | `springcamp01` | `NOD-springcamp` |
| `ember01` | `NOD-ember` | `monument01` | `NOD-monument` |
| `tracks01` | `NOD-tracks` | `brg01` | `NOD-bridge` |
| `grave01` | `NOD-grave` | `trk01` | `NOD-trackbreak` |
| `sign01` | `NOD-sign` | `tnc01` | `NOD-tunnelcave` |
| `camp01` | `NOD-camp` | `tnf01` | `NOD-tunnelfind` |
| `crevasse01` | `NOD-crevasse` | `ice01` | `NOD-icecave` |
| `avalanche01` | `NOD-avalanche` | `geo01` | `NOD-geocave` |
| `thinice01` | `NOD-thinice` | `ber01` | `NOD-bearcave` |
| `mine01` | `NOD-mine` | `bnk01` | `NOD-bunkerdoor` |

</details>

---

## 三、设计原则

1. **骨架是「发现 → 回应 → 结果」**，但不强制每条都有奖励。
   有值得拿的东西才建 `settlement`；纯气氛 / 纯抉择的故事可以直接 `to: null` 结束。
2. **每个 demand 至少有一张临时动作牌**，保证玩家不依赖既有手牌也能推进。
   物品槽 / `g.hand` 只用来给「有备而来」的人多一个更安全或更赚的选项，不能成为唯一出路。
3. **选择必须有代价**。安全选项花体力（体温 / 饱食度），贪心选项花更多，风险选项用出口权重掷。
   没有「点一下白拿」的选项。
4. **风险不用条件里的随机数**。引擎没有随机函数，风险一律写成两条同条件、不同权重的出口
   （例：成功 `w2` / 失足 `w1`）。
5. **天气不在 `when` 里读**。`g.weather` 还没接入条件系统；天气只通过 `rollingWeight`
   决定这条故事多容易被摇到。能在条件里读的只有 `g.hour` / `g.region` / `g.terrain` / `g.hand`。
6. **结算只发牌**。奖励和惩罚都是「给玩家一张牌」；掉血、掉体温走 `char.*` 效果，
   不靠惩罚牌本身结算。表里的 `ITM-x ×2` = `offers`].cards` 里把 `ITM-x` 写两次，
   `maxPick` 至少 2；不是 `StackCount`。
7. **单条故事长度按层级递进**：T1 3–6、T2 7–9、T3 9–13、T4 14–16 个模块。
   不是每条都加长；大多数旅途事件应该留在 T1，只有稀有地标才做 T3 / T4。
8. **状态变量能少则少**。只有「后面的模块要记得前面怎么选的」才加 `story.*`。
   本目录用到内部标记的只有：`EVS-wreck`（`forced` / `box`）、`EVS-mine`（`lit`）、
   `EVS-bridge`（`helped`）、`EVS-icecave`（`chipped`）、`EVS-bearcave`（`trap`）、
   `EVS-tunnelfind`（`key` / `trust`）、`EVS-bunkerdoor`（`power` / `trust`）。
9. **所有 demand 都带一条无条件兜底出口 → 结束**。玩家放了不认识的牌、或者条件全不成立时，
   事件干净收尾，不报 Warning 卡死。
10. **模块正文目前只是设计文本**。引擎的模块还没有 `text` 字段，正文先写在文档里；
    接入后直接搬进 JSON，不动结构。
11. **本轮不处理节点推进时间的架构**。故事的代价仍然只写成 `char.*` 数值、出口权重和
    固定 effects；不写“过了几小时”“第二天早上”这类需要时间系统结算的机制。

### 表里的出口怎么写回 JSON

模块表里的出口标签是给人读的，不是最终条件文本。落 JSON 时按这条规则补全：

| 表里的写法 | JSON 里的 `when` |
|---|---|
| 「撬开」+ 临时牌 `ACT-pry` | `slot0 == "ACT-pry"` |
| 「跳 + 绳」+ `ITM-rope` | `slot0 == "ACT-jump" && slot1 == "ITM-rope"` |
| 「没带绳」分支 | `slot0 == "ACT-jump" && slot1 != "ITM-rope"` |
| 「有灯 / 没灯」 | `story.lit == 1` / `story.lit == 0` |
| 「没硬掰 / 硬掰过」 | `story.forced == 0` / `story.forced == 1` |
| 「箱子完好 / 砸坏」 | `story.box == 1` / `story.box == 2` |
| 「有钥匙 / 有电 / 有信任」 | `story.key == 1` / `story.power == 1` / `story.trust == 1` |
| 「健康够 / 不够」 | `char.health >= 40` / `char.health < 40` |
| 「手上有罐头」 | `"ITM-canned-food" in g.hand` |
| 「离开」 | 对应离开动作卡，例如 `slot0 == "ACT-leave"` |
| 「兜底」 | `fallback: true`，不写 `when` |

> 带物品槽的出口在表里已经把 `slot1` 条件写出来了；带 `g.hand` 的出口也把 `slot0` 动作写出来了。
> 其它动作出口默认都带 `slot0 == "<该动作卡 id>"`。这样写是为了让图面只显示一个动作名，
> 不把表达式铺满连线。
>
> ★ **动作条件不是可省的。** 表里只写 `story.*` / `char.*` / `slot1` 的行，落 JSON 时也要在
> `when` 最前面补上对应动作的 `slot0`。例：`搜物资且 story.box==1` 实际是
> `slot0 == "ACT-take" && story.box == 1`；`凿冰洞 · 成功 w2` 实际是
> `slot0 == "ACT-chip"`。不补的话，玩家放别的动作牌也能选到这条出口。

---

## 四、复杂度阶梯与 22 条故事总表

### 4.1 复杂度阶梯

不是所有故事都值得做成“多房间”。这一轮把 22 条分成四层，越往上数量越少：

| 层级 | 故事数 | 单条模块 | 这一层新增的结构 | 故事 |
|---|---|---|---|---|
| **T1 基础** | 10 | 4–6 | 单 demand；一个选择 → 一个结算 / 结束 | 冻死的旅人、篝火余烬、雪地脚印、墓地、旧世界路牌、废弃营地、避难所铁门、温泉营地、信号塔石碑、断轨 |
| **T2 进阶** | 6 | 7–9 | 第二段 demand；`char.*` / `story.*` 状态门槛；道德 / 风险分支 | 废弃车厢、冰裂、雪崩坡、薄冰、隧道塌方、地热洞 |
| **T3 复杂** | 4 | 9–13 | 三层纵深 / 多路线；延迟后果；隐藏房间；多工具解法 | 矿井口、断桥、天然冰洞、熊的冬眠洞 |
| **T4 纵深** | 2 | 14–16 | 多房间；多个 `story.*` 标记；多个提前退出 / 结局；NPC 关系只做叙事 | 隧道深处、避难所入口 |

设计意图：

- **T1 是大多数旅途事件的基准**：3–5 分钟能走完，单点选择，不把玩家按在牌桌上。
- **T2 挑 6 条**，加“前面的选择改变后面的结算”或“当前状态改变可选项”。它们仍然是一条主线，不是迷宫。
- **T3 挑 4 条**，加“退不退 / 救不救 / 拿不拿”的多次决策；每条都有 2–3 个可以提前收手的点。
- **T4 只留 2 条**，做真正的多房间探索。它们是稀有地标（base 0.3 / 0.5），不该在每段路上出现。

### 4.2 22 条故事总表

> 权重记法：`D/N` = 白天 / 晚上；`C/S/B` = Clear / Snow / Blizzard；`W/G` = Wilderness / Geothermal。
> `Snow` 不是 `WeatherType` 的合法枚举名，落 JSON 时映射为 `Snowstorm`（见 §七）。

| # | 故事 | 层级 | 入口 | base | D/N | C/S/B | 区域 | 模块 | 一句话 |
|---|---|---|---|---|---|---|---|---|---|
| 01 | `废弃车厢](01-EVS-wreck.md) | T2 | `NOD-wreck` | 1 | 1/1 | 1.0/1.0/0.6 | W 1.0 | 9 | 翻倒的货车，撬门还是硬掰？门开了，先动箱子吗？ |
| 02 | `冻死的旅人](02-EVS-corpse.md) | T1 | `NOD-corpse` | 0.7 | 0.5/1.4 | 1.2/0.9/0.4 | W 1.0 | 4 | 冻成冰雕的一家人，拿走还是掩埋？ |
| 03 | `篝火余烬](03-EVS-ember.md) | T1 | `NOD-ember` | 1.2 | 0.6/1.6 | 1.2/0.8/0.3 | W 1.0 | 4 | 还有余温的灰，烤火还是扒炭？ |
| 04 | `雪地脚印](04-EVS-tracks.md) | T1 | `NOD-tracks` | 1.5 | 1.2/0.4 | 1.6/0.5/0.1 | W 1.0 | 4 | 半填平的脚印，快追还是慢跟？ |
| 05 | `墓地](05-EVS-grave.md) | T1 | `NOD-grave` | 0.5 | 1/1 | 1.0/0.8/0.4 | W 1.0 | 5 | 七块木牌，读、修，还是挖？ |
| 06 | `旧世界路牌](06-EVS-sign.md) | T1 | `NOD-sign` | 0.8 | 1/0.7 | 1.3/0.7/0.2 | W 1.0 | 4 | 只剩一半的路牌，读它还是拆它？ |
| 07 | `废弃营地](07-EVS-camp.md) | T1 | `NOD-camp` | 1 | 1/0.9 | 1.0/0.9/0.4 | W 1.0 | 4 | 塌帐篷和冻锅，搜刮还是歇脚？ |
| 08 | `冰裂](08-EVS-crevasse.md) | T2 | `NOD-crevasse` | 1 | 1/1.6 | 0.8/0.8/0.6 | W 1.0 | 7 | 薄雪下的冰裂，探、跳，还是架绳？过了还要下岩台。 |
| 09 | `雪崩坡](09-EVS-avalanche.md) | T2 | `NOD-avalanche` | 0.9 | 1/1.2 | 0.7/1.0/1.4 | W 1.0 | 8 | 三十度的雪坡，慢过、冲过，还是绕？坡那边有只手。 |
| 10 | `薄冰](10-EVS-thinice.md) | T2 | `NOD-thinice` | 0.8 | 1/1.5 | 1.0/1.0/0.5 | W 1.0 | 8 | 颜色偏深的水面，爬、跑，还是架绳？对岸有木屋和冰洞。 |
| 11 | `矿井口](11-EVS-mine.md) | T3 | `NOD-mine` | 0.4 | 1/1 | 1.0/1.0/0.5 | W 1.0 | 13 | 黑洞洞的井口，提灯进还是摸黑进？再往里是积水层。 |
| 12 | `避难所铁门](12-EVS-shelter.md) | T1 | `NOD-shelter` | 0.3 | 1/1.2 | 1.0/1.0/0.5 | W 1.0 | 4 | 新锁的铁门，敲还是撬？ |
| 13 | `温泉营地](13-EVS-springcamp.md) | T1 | `NOD-springcamp` | 0.6 | 1/1.3 | 1.0/1.0/0.3 | G 1.0 | 5 | 温泉边的火塘，泡、过夜，还是搜？ |
| 14 | `信号塔石碑](14-EVS-monument.md) | T1 | `NOD-monument` | 0.3 | 1/0.8 | 1.2/0.8/0.3 | W 1.0 | 6 | 刻满名字的石碑，读、拓，还是登塔？ |
| 15 | `断桥](15-EVS-bridge.md) | T3 | `NOD-bridge` | 1 | 1/1 | 1.0/1.0/1.5 | W 1.0 | 11 | 塌了半边的桥，扶索、下桥底，还是绕？桥底有人。 |
| 16 | `断轨](16-EVS-trackbreak.md) | T1 | `NOD-trackbreak` | 1.2 | 1/1.6 | 0.9/1.4/1.7 | W 1.0 | 4 | 被整段拆走的轨道，查还是追？ |
| 17 | `隧道塌方](17-EVS-tunnelcave.md) | T2 | `NOD-tunnelcave` | 0.9 | 1/1.1 | 1.0/0.9/1.2 | W 1.0 | 7 | 碎石堵住的洞口，挖、钻，还是绕？维护间还有只锁柜。 |
| 18 | `隧道深处](18-EVS-tunnelfind.md) | T4 | `NOD-tunnelfind` | 0.5 | 1/1 | 1.0/0.8/0.6 | W 1.0 | 15 | 侧壁被凿开的洞，看一眼还是钻进去？里面有三间屋和一扇铁门。 |
| 19 | `天然冰洞](19-EVS-icecave.md) | T3 | `NOD-icecave` | 0.7 | 1/1 | 1.1/1.0/0.5 | W 1.0 | 11 | 蓝光的冰洞，凿冰还是深入？冰壁里有只背包。 |
| 20 | `地热洞](20-EVS-geocave.md) | T2 | `NOD-geocave` | 0.6 | 1/1.3 | 1.0/1.0/1.4 | G 1.0 | 9 | 冒白汽的地热洞，取暖、采硫，还是深入？洞底有温泉池。 |
| 21 | `熊的冬眠洞](21-EVS-bearcave.md) | T3 | `NOD-bearcave` | 0.5 | 0.7/1.2 | 1.0/0.9/0.4 | W 1.0 | 9 | 熊在睡觉，退、偷，还是设陷阱？侧面还有一条旧道。 |
| 22 | `避难所入口](22-EVS-bunkerdoor.md) | T4 | `NOD-bunkerdoor` | 0.3 | 1/0.9 | 1.0/0.9/0.5 | W 1.0 | 16 | 结霜的转盘门，转、撬，还是走？门后有发电机和密码。 |

> 合计 **167 个模块**：56 个 `node`（22 个入口 + 34 个内部节点）、46 个 `demand`、65 个 `settlement`。
> 22 条故事平均 7.6 个模块；T1 平均 4.4、T2 平均 8.0、T3 平均 11.0、T4 平均 15.5。

### 权重怎么落 JSON

以 01 废弃车厢为例（`Snow` → `Snowstorm` 的映射也在这里体现）：

```json
"rollingWeight": {
  "base": 1,
  "regions":  { "Wilderness": 1.0 },
  "times":    { "Day": 1, "Night": 1 },
  "weathers": { "Clear": 1.0, "Snowstorm": 1.0, "Blizzard": 0.6 }
}
```

区域 / 时段 / 天气没写的键用该维默认值 1；写 0 才是「绝不出现」。
温泉营地、地热洞只写了 `Geothermal`，其它区域仍会用默认 1——要硬限制就把默认值写成 0。

---

## 五、主题分组

| 组 | 故事 | 共同点 |
|---|---|---|
| **人居痕迹** | 废弃车厢、冻死的旅人、篝火余烬、雪地脚印、墓地、旧世界路牌、废弃营地 | 先看见「有人来过」，再决定拿、埋、读还是走 |
| **地形风险** | 冰裂、雪崩坡、薄冰、断桥、断轨 | 过一次地形或路线障碍；有绳索 / 工具的人多一条安全线，没带的人拿命换时间 |
| **地下空间** | 矿井口、隧道塌方、隧道深处、天然冰洞、地热洞、熊的冬眠洞、避难所入口 | 多段式：进去 → 每层都能决定深入还是退出来；光源 / 工具 / `story.*` 状态改变深处结果 |
| **庇护与纪念** | 避难所铁门、温泉营地、信号塔石碑 | 不全是资源；恢复体温 / 精神，或者留下一个记号 |

---

## 六、卡牌与资产

- 第一轮已落 **100 张 CardData / Prefab**：93 张本轮卡 + 旧 7 张；卡面 100 张。
- 本设计共 **93 张**：22 张 `EVT-`、47 张 `ACT-`、21 张 `ITM-`（20 新增 + 1 现有 `ITM-firewood`；现有 `ITM-stone` 暂未使用）、3 张 `EFT-`。
  全部列在 ``卡牌总表.md`](卡牌总表.md)；动作牌已按 47 张通用词表回写到故事文件。
- **动作牌已经合并完**：150 张“一故事一套”压到 **47 张跨故事共享牌**。
  合并原则：同一个 demand 内不同选择必须用不同动作 id；跨故事 / 跨 demand 才共用；
  绳索、工具、提灯、燃料、罐头仍然走槽 1 或 `g.hand`，不单独做“带工具挖”这类组合牌。
- **动作卡的美术前提**：合并后的动作卡不能再用“一场景一插画”的画法；建议改成扁平、抽象、去场景的动词图标，
  场景信息留给事件卡和节点正文。理由、边界和试点方案见 ``动作牌美术方向-2026-11-14.md`](动作牌美术方向-2026-11-14.md)。
- **22 张 `EVT-` 事件卡已产出**；节点 `card` 直接指向对应 `EVT-<slug>`。
  17 条新提案（stories2）尚未实施，不在本轮卡牌/JSON 内。

---

## 七、待确认 / 已知缺口

| # | 事项 | 现状 / 本设计的处理 |
|---|---|---|
| 1 | `Snow` 不是合法 `WeatherType` | 枚举里只有 `LightSnow` / `Snowstorm`。本设计按 `Snowstorm` 理解；若原意是 `LightSnow`，只改 `weathers` 的键名，权重值不动 |
| 2 | `g.weather` 不能读 | 所有天气差异只走 `rollingWeight`；故事内部不写「如果在下雪」的分支 |
| 3 | 物品消耗 / 耐久未接 | 绳索、工具、提灯、燃料、罐头放进槽位或 `g.hand` 判定后**不会消失**；本设计只表达「有就能用」，不表达「用掉」 |
| 4 | 模块正文没有 `text` 字段 | 正文写在文档里，暂不进 JSON；接入后直接搬 |
| 5 | 事件不能改世界状态 | 「修轨」「开门」「标记地点」只写在叙事里，不改变沙盘；真要改世界，另开效果通道 |
| 6 | `char.*` 只有 5 个字段 | 生命 / 饱食 / 水分 / 体温 / 精神；没有「疲劳」「寒冷抗性」「负重」。其中 `spirit` 目前没有剖面 HUD 图标，只能从 Console 验证 |
| 7 | 事件卡美术 | 22 张 `EVT-` 已产出并接入 CardCatalog；stories2 的 17 条仍未实施 |
| 8 | 内部 node 卡面 | 已统一：所有 `NOD-` 都有 `card`，内部节点复用同故事 `EVT-<slug>`，不再报纯文字 Warning |
| 9 | 槽 0 强制槽只收临时牌 | 已收紧：`acceptsCardIds = 本模块 tempCards`，不再用宽泛的 `acceptsKinds:`"Action"]`；玩家不会因为放别的行动牌而无出口可走。bush/stones 旧样例仍用 `acceptsKinds`，不在本轮 22 条内 |
| 10 | T4 的多房间不能回头 | 引擎没有循环，`NOD-*` 只能向前。T4 的“多房间”是**一条带多个退出口的走廊**，不是可以来回走的迷宫；玩家不能回上一间再拿另一样 |
| 11 | `story.*` 只在本条事件内有效 | `key` / `trust` / `power` 这些标记不会带到下一条事件；`EVS-tunnelfind` 的信任不等于全局 NPC 关系 |
| 12 | 时间推进不在本轮设计内 | 用户已说明节点以后可以推进时间，但架构和逻辑未定；本设计不写“过了几个小时 / 到第二天”的结算，所有代价仍用 `char.*` / 权重 / effects 表达 |
| 13 | 事件中途捡到的东西不立刻进手牌 | 事件只在 `settlement` 发牌。`EVS-tunnelfind` 的“拿走工具”是叙事准备，不代表当场拿到 `ITM-toolkit`；真正给牌仍在铁门后 / 礼物出口。其它 T3 / T4 同理 |

---

## 八、文件索引

| 文件 | 内容 |
|---|---|
| ``卡牌总表.md`](卡牌总表.md) | 去重版：93 张卡一行一 id，含出现故事与物品用途；现有 7 张非本轮卡单列 |
| [`stories-NOD卡牌缺口-2026-11-17.md`](stories-NOD卡牌缺口-2026-11-17.md) | 56 个 NOD 的卡面审计：22 入口已有，34 个内部 NOD 需独立卡 |
| `Assets/Resources/EventData/EVS-*.json` | 22 条故事的运行时 EventStory JSON（本目录 md 是设计源） |
| ``动作牌美术方向-2026-11-14.md`](动作牌美术方向-2026-11-14.md) | 动作卡为什么不能再用场景插画、抽象图标规范与试点 |
| ``卡牌美术交付-2026-11-14.md`](../卡牌美术交付-2026-11-14.md) | 第一轮 93 张卡面的规格、7 张试点、批量顺序与自检（已完成） |
| ``卡牌美术交付-第二轮-NOD卡-2026-11-17.md`](../卡牌美术交付-第二轮-NOD卡-2026-11-17.md) | 第二轮 76 张 NOD 卡：5 张试点、批次、自检 |
| ``01-EVS-wreck.md`](01-EVS-wreck.md) | 废弃车厢 |
| ``02-EVS-corpse.md`](02-EVS-corpse.md) | 冻死的旅人 |
| ``03-EVS-ember.md`](03-EVS-ember.md) | 篝火余烬 |
| ``04-EVS-tracks.md`](04-EVS-tracks.md) | 雪地脚印 |
| ``05-EVS-grave.md`](05-EVS-grave.md) | 墓地 |
| ``06-EVS-sign.md`](06-EVS-sign.md) | 旧世界路牌 |
| ``07-EVS-camp.md`](07-EVS-camp.md) | 废弃营地 |
| ``08-EVS-crevasse.md`](08-EVS-crevasse.md) | 冰裂 |
| ``09-EVS-avalanche.md`](09-EVS-avalanche.md) | 雪崩坡 |
| ``10-EVS-thinice.md`](10-EVS-thinice.md) | 薄冰 |
| ``11-EVS-mine.md`](11-EVS-mine.md) | 矿井口 |
| ``12-EVS-shelter.md`](12-EVS-shelter.md) | 避难所铁门 |
| ``13-EVS-springcamp.md`](13-EVS-springcamp.md) | 温泉营地 |
| ``14-EVS-monument.md`](14-EVS-monument.md) | 信号塔石碑 |
| ``15-EVS-bridge.md`](15-EVS-bridge.md) | 断桥 |
| ``16-EVS-trackbreak.md`](16-EVS-trackbreak.md) | 断轨 |
| ``17-EVS-tunnelcave.md`](17-EVS-tunnelcave.md) | 隧道塌方 |
| ``18-EVS-tunnelfind.md`](18-EVS-tunnelfind.md) | 隧道深处 |
| ``19-EVS-icecave.md`](19-EVS-icecave.md) | 天然冰洞 |
| ``20-EVS-geocave.md`](20-EVS-geocave.md) | 地热洞 |
| ``21-EVS-bearcave.md`](21-EVS-bearcave.md) | 熊的冬眠洞 |
| ``22-EVS-bunkerdoor.md`](22-EVS-bunkerdoor.md) | 避难所入口 |

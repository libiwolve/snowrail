# NOD 卡牌缺口（2026-11-17）

> 2026-11-18：76 张 NOD 卡面已收到并落地；本文保留逐卡文字清单，不再代表“缺口”。

> 结论：22 条故事共有 **56 个 NOD**；22 个入口 NOD 已有 `EVT-<slug>`，
> 其余 **34 个内部 NOD 没有自己的卡面**，当前都借用入口事件的 `EVT-<slug>`。
> 这不成立：NOD 的正文只在卡面下方给玩家读，复用入口卡会让玩家读到错误的段落。

## 总量

| 项 | 数量 |
|---|---:|
| NOD 总数 | 56 |
| 入口 NOD（已有 `EVT-`） | 22 |
| 内部 NOD（缺少独立卡） | 34 |
| 现有事件卡 | 22 |
| 仍需要的事件卡 | 34 |
| 动作 / 物品 / 效果卡缺口 | 0（沿用现有 47 / 21 / 3） |

## 命名规则

内部 NOD 的卡 id 建议直接去掉 `NOD-` 前缀：

```text
NOD-wreck-inside      -> EVT-wreck-inside
NOD-bunkerdoor-foyer  -> EVT-bunkerdoor-foyer
```

- 类型仍为 `Kind = Event`，只用于出示/阅读，不进入手牌。
- 标题用 NOD 的中文名；描述用 NOD 正文原文。
- 卡面是 512×715 的 face；不需要新 FBX / Prefab 模型。

## 入口 NOD 已有卡（22）

| # | 故事 | 入口 NOD | 现有卡 |
|---|---|---|---|
| 01 | 废弃车厢 | `NOD-wreck` | `EVT-wreck` |
| 02 | 冻死的旅人 | `NOD-corpse` | `EVT-corpse` |
| 03 | 篝火余烬 | `NOD-ember` | `EVT-ember` |
| 04 | 雪地脚印 | `NOD-tracks` | `EVT-tracks` |
| 05 | 墓地 | `NOD-grave` | `EVT-grave` |
| 06 | 旧世界路牌 | `NOD-sign` | `EVT-sign` |
| 07 | 废弃营地 | `NOD-camp` | `EVT-camp` |
| 08 | 冰裂 | `NOD-crevasse` | `EVT-crevasse` |
| 09 | 雪崩坡 | `NOD-avalanche` | `EVT-avalanche` |
| 10 | 薄冰 | `NOD-thinice` | `EVT-thinice` |
| 11 | 矿井口 | `NOD-mine` | `EVT-mine` |
| 12 | 避难所铁门 | `NOD-shelter` | `EVT-shelter` |
| 13 | 温泉营地 | `NOD-springcamp` | `EVT-springcamp` |
| 14 | 信号塔石碑 | `NOD-monument` | `EVT-monument` |
| 15 | 断桥 | `NOD-bridge` | `EVT-bridge` |
| 16 | 断轨 | `NOD-trackbreak` | `EVT-trackbreak` |
| 17 | 隧道塌方 | `NOD-tunnelcave` | `EVT-tunnelcave` |
| 18 | 隧道深处 | `NOD-tunnelfind` | `EVT-tunnelfind` |
| 19 | 天然冰洞 | `NOD-icecave` | `EVT-icecave` |
| 20 | 地热洞 | `NOD-geocave` | `EVT-geocave` |
| 21 | 熊的冬眠洞 | `NOD-bearcave` | `EVT-bearcave` |
| 22 | 避难所入口 | `NOD-bunkerdoor` | `EVT-bunkerdoor` |

## 仍需要的内部 NOD 卡（34）

| # | 故事 | NOD | 建议卡 id | 卡面标题 | 卡面描述（NOD 正文） |
|---|---|---|---|---|---|
| 1 | 废弃车厢 | `NOD-wreck-inside` | `EVT-wreck-inside` | 车厢内部 | 里面比外面更暗，座椅和货架翻成一团，雪从破窗吹进来，在地板上铺了薄薄一层。靠墙的地方有一只压变形的铁箱。 |
| 2 | 冻死的旅人 | `NOD-corpse-bury` | `EVT-corpse-bury` | 堆个记号 | 雪下面是冻土，挖不动。你只能用石头和碎木堆一个矮堆，把他们的脸盖住。 |
| 3 | 篝火余烬 | `NOD-ember-warm` | `EVT-ember-warm` | 烤一会儿 | 你背对着风坐下，把雪化在铁盒里喝了两口。指尖从刺痛变成发麻，人缓过来了。 |
| 4 | 墓地 | `NOD-grave-names` | `EVT-grave-names` | 读名字 | 你蹲下来，一个一个把雪从刻痕里抠出来。有两个姓是一样的，日期只差三天。 |
| 5 | 墓地 | `NOD-grave-repaired` | `EVT-grave-repaired` | 扶正木牌 | 你把七块牌子重新插进冻土，手冻得握不住刀，但每一块都朝着同一个方向。 |
| 6 | 旧世界路牌 | `NOD-sign-read` | `EVT-sign-read` | 读路牌 | 你顺着箭头看了一眼东北方向。那边只有雪和更远的山，但「3km」这几个字让人心里有点暖。 |
| 7 | 废弃营地 | `NOD-camp-rest` | `EVT-camp-rest` | 生火歇脚 | 你把锅里的冰敲出来，化了一锅水，就着剩下的干粮吃了几口。风还在，但背风的一面是暖的。 |
| 8 | 冰裂 | `NOD-crevasse-far` | `EVT-crevasse-far` | 到了对面 | 你落到对面的雪上，膝盖一软，回头才看见自己刚才踩的那块雪整片塌了下去。岩壁下方有一小片平台，上面挂着一只旧背包。 |
| 9 | 雪崩坡 | `NOD-avalanche-far` | `EVT-avalanche-far` | 到了坡那边 | 你回头看，坡顶的雪檐还在，像一排在等你走远的牙齿。坡脚的雪堆里露出一只手，手指还在动。 |
| 10 | 雪崩坡 | `NOD-avalanche-thanks` | `EVT-avalanche-thanks` | 雪里的人是活的 | 你把他拖出来，他咳了半天，从怀里摸出一只急救包和一张被体温焐软的地图残页，塞给你。 |
| 11 | 薄冰 | `NOD-thinice-far` | `EVT-thinice-far` | 到了对岸 | 你上了岸，裤脚冻成硬壳。岸边有一间歪斜的渔屋，屋顶压着雪；再往前，冰面上有一个被雪盖住的旧冰洞。 |
| 12 | 矿井口 | `NOD-mine-level1` | `EVT-mine-level1` | 第一层巷道 | 里面比外面安静，水滴声从很远的地方传来。灯照到的地方，岩壁上全是旧凿痕。 |
| 13 | 矿井口 | `NOD-mine-level2` | `EVT-mine-level2` | 旧工作面 | 巷道变窄，支架歪向一边。前面有一片发亮的煤线，左边支架后面透出一点水光。 |
| 14 | 矿井口 | `NOD-mine-flood` | `EVT-mine-flood` | 积水层 | 支架后面是一道向下的裂口，底下是一层黑水。水面上漂着碎木板，靠墙的位置有一隻半沉的铁箱。 |
| 15 | 温泉营地 | `NOD-springcamp-soak` | `EVT-springcamp-soak` | 泡温泉 | 你把外套挂在石头上，水没过胸口，冷和热在皮肤上打架。十分钟后，手指才重新听使唤。 |
| 16 | 温泉营地 | `NOD-springcamp-night` | `EVT-springcamp-night` | 火塘边过夜 | 你把火重新点起来，靠着石头睡了一会儿。醒来时火快灭了，但骨头里的寒气散了大半。 |
| 17 | 信号塔石碑 | `NOD-monument-names` | `EVT-monument-names` | 读名字 | 你从上往下读，读到一半发现最下面还有一行小字：「别学我们」。 |
| 18 | 断桥 | `NOD-bridge-far` | `EVT-bridge-far` | 到了对岸 | 你踩上实地，手还抓着那根钢索。桥在身后轻轻响了一声。桥头有一间塌了半边的工具棚，门从里面锁着。 |
| 19 | 断桥 | `NOD-bridge-under` | `EVT-bridge-under` | 桥底 | 桥底比上面安静，钢梁上挂着一卷旧绳和几块被水冲下来的废铁。一个人被压在断梁下面，还在喘气。 |
| 20 | 隧道塌方 | `NOD-tunnelcave-through` | `EVT-tunnelcave-through` | 隧道另一侧 | 你从碎石堆里钻出来，隧道另一侧的灯还亮着一盏，维护间的门半开着。架子上放着东西，墙角有一只上锁的工具柜。 |
| 21 | 隧道深处 | `NOD-tunnelfind-room1` | `EVT-tunnelfind-room1` | 工具间 | 里面只有一人高，墙上钉着木板，地上有一把还能用的工具。木板后面像是空的。 |
| 22 | 隧道深处 | `NOD-tunnelfind-room2` | `EVT-tunnelfind-room2` | 有人住过的房间 | 这间有床、有水壶，炉子里还有一点温灰。墙上挂着一件旧外套，人不在。 |
| 23 | 隧道深处 | `NOD-tunnelfind-squatter` | `EVT-tunnelfind-squatter` | 住在这里的人 | 一个瘦削的人从暗处走出来，手里握着一根铁钎。他没有先动手，只是看着你。 |
| 24 | 隧道深处 | `NOD-tunnelfind-hatch` | `EVT-tunnelfind-hatch` | 铁门 | 走廊尽头是一扇半埋的铁门，门框上有一把新换的锁。门后有风，也有铁架的回声。 |
| 25 | 天然冰洞 | `NOD-icecave-hall` | `EVT-icecave-hall` | 冰洞大厅 | 里面比洞口大得多，冰壁把光折成一层一层的蓝。脚下是镜面，能看见自己的影子。大厅尽头有一面更亮的蓝冰墙，墙里冻着一只背包。 |
| 26 | 天然冰洞 | `NOD-icecave-frozen` | `EVT-icecave-frozen` | 冻住的背包 | 背包被冻在冰壁里，只露出背带和一半帆布。冰层后面还有一道更窄的蓝缝，光从里面透出来。 |
| 27 | 地热洞 | `NOD-geocave-warm` | `EVT-geocave-warm` | 洞口取暖 | 你把手伸进蒸汽里，指尖先是刺痛，然后慢慢有了知觉。硫磺味呛得喉咙发紧。 |
| 28 | 地热洞 | `NOD-geocave-pool` | `EVT-geocave-pool` | 洞底的温泉池 | 洞底有一汪热水，水面上浮着白汽。旁边有一小块干地，像是有人在这里躺过；干地边还放着一个没拆开的急救包。 |
| 29 | 熊的冬眠洞 | `NOD-bearcave-side` | `EVT-bearcave-side` | 侧面的旧道 | 旧道通向洞的侧面，那里有一个被熊蹭开的窄口。你能看见里面堆着的骨头和一张半埋的旧皮，熊的呼吸声在另一边。 |
| 30 | 熊的冬眠洞 | `NOD-bearcave-wait` | `EVT-bearcave-wait` | 在洞口等 | 你把陷阱支在洞口，退到上风处。里面的呼吸声没变，雪落在绳子上，很快就白了。 |
| 31 | 避难所入口 | `NOD-bunkerdoor-foyer` | `EVT-bunkerdoor-foyer` | 门厅 | 门后是一段向下的水泥台阶，墙上的应急灯还亮着一盏。门厅的柜子半开着，走廊深处有发电机的声音，另一头是一扇标着“宿舍”的门。 |
| 32 | 避难所入口 | `NOD-bunkerdoor-generator` | `EVT-bunkerdoor-generator` | 发电机房 | 发电机还在低速运转，旁边堆着燃料桶和一套工具。控制台上有一个手摇启动杆，油箱的指针快到底了。 |
| 33 | 避难所入口 | `NOD-bunkerdoor-dorm` | `EVT-bunkerdoor-dorm` | 宿舍 | 宿舍里有一张床、一张桌子和一个坐在床边的人。桌上放着半杯没结冰的水和一只急救包。 |
| 34 | 避难所入口 | `NOD-bunkerdoor-armory` | `EVT-bunkerdoor-armory` | 铁门 | 走廊尽头是一扇厚铁门，门上有一个电子锁和一道手动插销。门缝里透出冷气，门后有金属架的回声。 |

## 每条故事的缺口数

| 故事 | 内部 NOD 数 |
|---|---:|
| 废弃车厢 | 1 |
| 冻死的旅人 | 1 |
| 篝火余烬 | 1 |
| 雪地脚印 | 0 |
| 墓地 | 2 |
| 旧世界路牌 | 1 |
| 废弃营地 | 1 |
| 冰裂 | 1 |
| 雪崩坡 | 2 |
| 薄冰 | 1 |
| 矿井口 | 3 |
| 避难所铁门 | 0 |
| 温泉营地 | 2 |
| 信号塔石碑 | 1 |
| 断桥 | 2 |
| 断轨 | 0 |
| 隧道塌方 | 1 |
| 隧道深处 | 4 |
| 天然冰洞 | 2 |
| 地热洞 | 2 |
| 熊的冬眠洞 | 2 |
| 避难所入口 | 4 |

## 现有复用的具体问题

- 22 个入口节点：`EVT-<slug>` 与入口正文一致，保留。
- 34 个内部节点：当前 JSON 的 `card` 全部指向入口 `EVT-<slug>`；
  玩家进入内部节点时，卡面下方仍是入口段落的文字，和当前 NOD 正文不一致。
- 这 34 张必须各自有独立 face；不能靠复用入口卡或动作/物品卡解决。

## 下一步

1. 美术/文本按上表补 34 张 `EVT-<node>` 的 face。
2. CardCatalog 增加 34 张 Event 卡；EventDeck 事件池可按需要加入。
3. 把 34 个 NOD 的 `card` 从入口 `EVT-<slug>` 改为各自的 `EVT-<node>`。
4. 再跑 `Snowrail/载入并校验全部剧情`，确认 0 错误。

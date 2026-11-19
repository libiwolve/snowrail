# Snowrail 文档索引

> 2026-11-02 · **新人从这里开始，别一上来翻目录**
> 这个目录有 20 多份文档，混了三年的东西。下面告诉你"哪份是现在有效的、哪份只是历史"。

---

## 0. 拉下来第一次跑：先重建场景（最重要）

⚠️ **`Assets/Scenes/SandboxMap.unity` 不在仓库里** —— 它生成后有 **685 MB**，超过 GitHub 100 MB 限制。
你 clone 下来打开是空的，这**不是坏了**，按下面三步重建（生成是确定性的，每次结果一样）：

```
菜单 Tools/Snowrail/地图 PCG/生成地图（读 StreamingAssets）
菜单 Tools/Snowrail/沙盘布设/① 搭沙盘布设（按地图尺寸自适应）
菜单 Tools/Snowrail/沙盘布设/③ 光照：沙盘暖光（按地图尺寸重调）
```

数据源是 `Assets/StreamingAssets/map_winter128.json`（2.7 MB，在仓库里）。
颜色被手改乱了就点 `地图 PCG/重置材质颜色（覆盖手改）`。

> 代码里**没有 seed 字段**，抖动全部由格子索引派生哈希 ⇒ 同样的 JSON 必然生成同样的图。

---

## 1. 按顺序读这三份（30 分钟）

| # | 文档 | 读它解决什么 | 最后更新 |
|---|---|---|---|
| 1 | `GettingStarted.md` | 骨架怎么接：Core 五个文件、怎么注册子系统、三条铁律 | 2026-09-16（骨架期） |
| 2 | `Architecture.md` | 谁负责什么、目录怎么分、跨系统怎么调 | 2026-09-16 |
| 3 | `交接-地图地形-2026-10-31.md` | **沙盘现在长什么样**：10 个群落、5 个聚落、44 块平地、资源分布 | 2026-10-31 |

---

## 2. 我要干某件事，看哪份

| 我要… | 看这份 |
|---|---|
| **做事件 / 挑牌** | `设计-事件抽取机制-2026-11-02.md`（机制与数据结构）＋ `交接-地图地形-2026-10-31.md`（每个群落适合什么事件） |
| **写事件 JSON** | `Assets/Resources/EventData/README.md`（格式、effect、条件表达式、自检流程） |
| **用地图接口查格子** | `交接-地图地形-2026-10-31.md` §数据在哪；接口签名看 `Core/Interfaces/IGameSystems.cs` 的 `IMapSystem` |
| **加一种人工地形**（矿洞/遗迹/车站） | `Assets/Scripts/Map/PCG/IMapExtension.cs` 顶部注释（怎么写一个扩展，三分钟） |
| 改地形 / 群落配色 | `交接-地图地形-2026-10-31.md` |
| 接自己的子系统 | `GettingStarted.md` §2 |
| 知道谁该做什么 | `Tasks.md`（但看第 3 节的过时提醒） |
| 知道最近改了什么 | `变更记录-2026-10-11.md` |

---

## 3. ⚠️ 已过时，别照着做

| 文档 / 位置 | 为什么 |
|---|---|
| `GettingStarted.md` §5 的 Q1「`Services.Map` 是 null」 | 2026-11-02 已补 `PcgMapSystem`，`Services.Map` 现在**有值**。老代码里那些 `if (map != null)` 判空留着没坏处，但"T1 还没做完"这句话已经不对了 |
| `Tasks.md` 里 T1 的状态 | **T1（六边形地图 + 地形判定）已完成**，别再认领 |
| `交接-Evan-地图PCG-2026-10-21.md` | 10-21 那版 PCG 方案，已被 128 图重做取代。**当历史看，别照着建** |
| `变更记录-2026-09-17.md` / `变更说明-2026-10-13.md` | 历史记录，只用来查"当时为什么这么改" |
| `周计划-2026-10-15.md` | 那周的排期，已做完 |

---

## 4. 专题（用到再看，别通读）

- `EventSystem.md` — 事件图逻辑（纯逻辑，不含 UI）
- `HandCards.md` — 手牌系统
- `IntroCabin.md` — 开场车厢
- `TimeCurve.md` — 时间 / 天气曲线
- `PathPointManager.md` — 路径点
- `Exploration/` — 外出探险
- `Git.md` — 分支与提交规矩

---

## 5. 代码从哪进（比文档更准）

| 想改… | 文件 |
|---|---|
| 跨系统契约（接口） | `Assets/Scripts/Core/Interfaces/IGameSystems.cs` |
| 全局状态总表 | `Assets/Scripts/Core/GameState.cs` |
| 通讯录（`Services.XXX`） | `Assets/Scripts/Core/Services.cs` |
| **地图查询的实现** | `Assets/Scripts/Map/PCG/PcgMapSystem.cs` |
| **地图的扩展点**（加人工地形） | `Assets/Scripts/Map/PCG/IMapExtension.cs` |
| 地图数据 | `Assets/StreamingAssets/map_winter128.json` |
| 地形 / 群落生成 | `Assets/Scripts/Map/PCG/PcgMapGenerator.cs` + `PcgBiome.cs` |
| 七层表现 | `Assets/Scripts/Map/PCG/Layers/`（Steam → Terrain → Lake → Water → Snow → Soil → Bush → Tree） |

---

## 6. 加文档的规矩

- 文件名带**日期**：`交接-XXX-2026-11-02.md`、`变更记录-2026-11-02.md`
- 交接类文档开头写清楚：**一句话现状 + 哪些是已定 / 哪些是已被推翻**
- 新加一份就**回来这里的表格补一行**，否则下一个人又不知道有它

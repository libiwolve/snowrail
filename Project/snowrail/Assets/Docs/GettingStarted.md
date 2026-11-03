# 新手怎么用这套骨架（白话版）

> 给不熟 Unity 的组员。**10 分钟读完**，你就能把自己的子系统接上系统。
> 配套：`Architecture.md`（谁负责什么）、`Tasks.md`（你该做什么）

> 📌 **2026-11-02 现状提醒**：这份写于骨架期（2026-09-16），**骨架部分仍然有效**，但有三处已经不一样了：
> ① **T1 地图已完成**（`Assets/Scripts/Map/PCG/PcgMapSystem.cs`），`Services.Map` 现在**有值**，
> 下面 §5 的 Q1「`Services.Map` 是 null 因为 T1 没做完」已经过时；
> ② **`Assets/Scenes/SandboxMap.unity` 不在仓库里**（685 MB 超 GitHub 限制），要按 `README.md` §0 三步重建；
> ③ 沙盘现在是什么样，看 `交接-地图地形-2026-10-31.md`。
> **文档总入口在 `README.md`。**

---

## 1 一句话理解这套骨架

**骨架干的事只有一个：让 6 个人改同一份数据，但互相不打架。**

它由 4 个东西组成：

| 文件 | 白话解释 | 你要不要动它 |
|---|---|---|
| `Core/GameState.cs` | **全局变量总表**。生命、饱食、体温、时间、天气、列车耐久…都在这里 | ❌ 不改（要加字段先在群里说） |
| `Core/GameManager.cs` | **总管**。持有那份总表、让时钟走、管理所有子系统 | ❌ 不改（T8 例外：那里留了写方程的位置） |
| `Core/Services.cs` | **通讯录**。你想用别人的系统，从这里拿 | ❌ 不改 |
| `Core/GameEvents.cs` | **广播站**。状态变了喊一声，想听的人自己订阅 | ❌ 不改 |
| `Core/Interfaces/IGameSystems.cs` | **合同书**。每个子系统该提供什么，写在这里 | ❌ 不改（要加方法先在群里说） |

**你要写的代码只在你自己那个目录里**（比如 `Assets/Scripts/Map/`）。

---

## 2 第一件事：把自己的子系统"接上系统"

在你自己目录下建一个脚本，照抄这个模板（**把 `Map` 换成你的系统名**）：

```csharp
using UnityEngine;
using Snowrail.Core;

public class MapSystem : MonoBehaviour, IMapSystem
{
    public string SystemName => "Map";

    // 系统被注册时调用一次 —— 在这里"报到"，让别人能通过 Services.Map 找到你
    public void OnRegister(GameManager manager)
    {
        Services.Register<IMapSystem>(this);
        Debug.Log("Map 系统已上线");
    }

    // 场景切换时会通知你（用来显示/隐藏、决定要不要继续更新）
    public void OnSceneChanged(GameSceneId from, GameSceneId to)
    {
        Debug.Log($"场景: {from} → {to}");
    }

    // ... 下面把 IMapSystem 里的方法一个个实现（一开始可以先 return default）
}
```

**然后**：把这个脚本挂到场景里任意一个空物体上，点 Play。
**看到 Console 打出"Map 系统已上线" = 你接上了。** 剩下的全是往里面填玩法。

> 💡 你不需要手动放 `GameManager`——**任意场景点 Play 都会自动生成一个**。

---

## 3 三件最常用的事（抄这三段就够用）

### ① 我想读全局数据

```csharp
var st = GameManager.Instance.State;      // 全局变量总表
Debug.Log($"第 {st.World.DayCount} 天 {st.World.HourOfDay:F1} 点");
Debug.Log($"列车耐久 {st.Train.Durability}，天气 {st.World.Weather}");
```

### ② 我想知道"时间走了一分钟"

```csharp
void OnEnable()  { GameEvents.TimeAdvanced += HandleTime; }
void OnDisable() { GameEvents.TimeAdvanced -= HandleTime; }   // ★ 一定要退订！

void HandleTime(int day, float hour)
{
    // 你的逻辑：掉饱食度、掉体温……
}
```

> ★ **订阅了就必须退订**（`OnEnable` 配 `OnDisable`）。不退订的话，切场景后一个事件会触发好几次——这是新手最常踩的坑。

### ③ 我想用别人的系统

```csharp
var map = Services.Map;                       // 地图系统（T1 做的）
if (map != null)
{
    var terrain = map.GetTerrain(hexCoord);
    Debug.Log($"这格是 {terrain}");
}
else
{
    Debug.LogWarning("地图系统还没上线（T1 还没做完？）");
}
```

通讯录里的名字（**认准这些，别自己 new 别人的类**）：

| 写法 | 拿到谁 | 谁做的 |
|---|---|---|
| `Services.Map` | 地图系统 | T1 |
| `Services.Train` | 列车系统 | T2 |
| `Services.Interior` | 横版剖面 | T3 |
| `Services.Exploration` | 外出探险 | T4 |
| `Services.Hand` | 手牌系统 | T5 |
| `Services.Events` | 事件系统 ★新 | T10 |
| `Services.UI` | UI 系统 | T6 |
| `Services.Director` | 运镜/转场 | T7 |

---

## 3.5 卡牌怎么用：**图纸 ≠ 实物**（最容易踩的坑）

我们有两种"卡"的概念，别搞混：

| | **`CardData`（图纸）** | **`CardInstance`（实物）** |
|---|---|---|
| 是什么 | ScriptableObject，一种卡的模板 | 普通 C# 类，一张具体的牌 |
| 谁造 | 策划在 Project 里右键 → Create → Snowrail → 卡牌 图纸 | 代码运行时造（手牌系统的 `Add`） |
| 放哪 | `Assets/Data/Cards/*.asset` | `GameState.Cards` 的各个 List |
| 里面有 | id / 名字 / 描述 / 类型 / 图标 / 允许的区域地形 | **指向哪张图纸** + 谁持有 + 是否横置 + 临时数值 |
| 能改吗 | ❌ **运行时绝对不要改** | ✅ 随便改 |

**为什么图纸不能改**：图纸是**共用的**。你运行时写 `card.Data.Value = 5`，场上**所有同款牌全跟着变**，而且退出 Play 有时都不会恢复。

```csharp
// ❌ 错的
card.Data.Value = 99;

// ✅ 对的：改"这张牌自己"的数值
card.RuntimeValue = 99;
```

**造一张牌投进手牌**（一般由手牌/事件系统干，你只是知道有这条路）：
```csharp
Services.Hand.Add(someCardData, CardZone.Hand);   // 返回造出来的 CardInstance
```

> ⚠️ **事件牌不算手牌**（策划书 7.1）。事件有**独立的系统**（`Services.Events`，任务 T10），
> 别把事件牌往 `CardZone.Hand` 里塞。

---

## 4 三条铁律（违反了后面一定打架）

### 铁律一：**读**随便读，**写**要走自己系统的方法

```csharp
// ✅ 对的：读"玩家当前操控的角色"（可能是 null —— 还没建角 / 没设 id）
var me = GameManager.Instance.State.ControlledCharacter;
float hp = me != null ? me.Health : 0f;

// ❌ 错的：直接改（别人不知道你改了！）
me.Health -= 5;

// ✅ 对的：改完广播一声
var c = GameManager.Instance.State.ControlledCharacter;
c.Health -= 5;
GameEvents.RaiseCharacterChanged(c);     // 这一句是关键
```

> 记住：**改数据不广播 = 别人看不到**。UI 不会刷新、表现层不会变。
> 名册按 id 查：`State.Characters.Get("id")`（找不到返回 null）。
> ⚠️ **名册不保证顺序**，别再写 `State.Characters[0]`；要"当前操控的人"就用 `State.ControlledCharacter`。

### 铁律二：不要自己存一份

```csharp
// ❌ 错的：你自己又存了一份生命值
private float myHealth = 100f;

// ✅ 对的：永远从总表读
CharacterState me => GameManager.Instance.State.ControlledCharacter;
```

### 铁律三：跨系统只走 `Services.XXX` 接口

```csharp
// ❌ 错的
var train = FindObjectOfType<TrainMover>();
train.DoSomething();

// ✅ 对的
Services.Train.Stop();
```

---

## 5 五个新手最常问的问题

**Q1：`Services.Map` 是 null，为什么？**
A：两种可能 —— ① T1 还没做完；② 做完了但场景里没挂那个脚本，或者它的 `OnRegister` 里忘了 `Services.Register<IMapSystem>(this)`。
**写法永远是 `if (map != null)` 先判空**，别直接点。

**Q2：为什么我的事件一次触发了三遍？**
A：你订阅了但没退订。检查是不是只有 `OnEnable` 没有 `OnDisable`。

**Q3：我改了自己的数值，为什么 UI 不跟着变？**
A：改完要 `GameEvents.RaiseXxxChanged(...)`。另外 UI 那边得**订阅**才能收到（那是 T6 的事，你对齐一下）。

**Q4：我的数值写在哪里？**
A：**能放 Inspector 就放 Inspector**（在字段上加 `[SerializeField]`），别写死在代码里——策划要调数值时总不能让你重编译。

**Q5：我想加个新字段 / 新接口方法，怎么办？**
A：**先在群里说**。因为 `Core` 是 6 个人共享的，你改了别人可能编译不过。流程：群里说 → 我改 → 大家拉最新。

---

## 6 目录规矩（很简单）

- 你只在自己的目录建文件：`Map/` `Train/` `Interior/` `Exploration/` `Cards/` `UI/` `Camera/`
- 卡牌/地形/天气这类**配置数据**放 `Assets/Data/`，用 **ScriptableObject**（右键 → Create → 找我们的菜单），**不要**硬编码在代码里
- 需要给别人看的说明放 `Assets/Docs/`

---

## 7 你的"第一小时"清单

- [ ] 用 Unity **2022.3.62f3c1** 打开工程（提示升级就点"不升级"）
- [ ] 读这份文档
- [ ] 打开 `Core/GameState.cs`，扫一眼全局变量长什么样
- [ ] 新建脚本 → 抄第 2 节的模板 → 挂到空物体 → 点 Play
- [ ] Console 打出你的 SystemName ✅（到这一步就算接上了）
- [ ] 去 `Tasks.md` 认领你的 T 编号，看"第一步先做什么"

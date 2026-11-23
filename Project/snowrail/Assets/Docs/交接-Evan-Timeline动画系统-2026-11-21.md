# 交接：Timeline 动画系统（车厢内互动演出）

> 日期：2026-11-21
> 状态：**代码已交付并通过离线编译验证；prefab 内的 director 与 .playable 资产尚未创建（需人工或工具生成）**
> 读者：接手本项目的 AI / 开发者
> 前置阅读：`Assets/Docs/IntroCabin.md`（开场车厢的来历）、`Assets/Docs/Architecture.md`

---

## 0. 三句话摘要

1. **这个项目的"列车在动"是真的**：`TrainConvoy` 每帧写 `car.position`。但 `AnimationClip` 里只有 `localPosition` / `localRotation`，**从来没有世界坐标曲线**，所以"在车厢的相对位置播动画"是默认行为，不需要任何坐标换算。
2. **Timeline 由三份数据组成、分三处存放**：`.playable`（轨道与时序）、`PlayableDirector` 组件（播放器）、`m_SceneBindings`（绑定表）。**只有第一份能复制，后两份必须重建** —— 这是所有"移植 director"问题的根源。
3. **已经写好的两支脚本解决"按 E → 播 Timeline"和"接错线自动体检"**；剩下的是在 prefab 里放 director、做 .playable 资产，这两件事 Unity 没有脚本化捷径，但流程已在下文写死。

---

## 1. 环境与资产清单（先对齐，别猜）

| 项 | 实际值 |
|---|---|
| Unity | `2022.3.62f3c1`，安装于 `W:/unity/version/2022.3.62f3c1` |
| Timeline 包 | `com.unity.timeline@1.7.7`（`Library/PackageCache/`） |
| 程序集 | **无任何 .asmdef**，全部落在 `Assembly-CSharp` / `Assembly-CSharp-Editor` |
| 命名空间 | `Snowrail.Interaction` / `Snowrail.Interaction.EditorTools` / `Snowrail.Player` / `Snowrail.Train` |

### 关键资产

| 资产 | 路径 | guid |
|---|---|---|
| 真车 prefab | `Assets/Prefabs/train/[列车].prefab` | `f5d6243b1cf85694c9cfd1fc211f9bac` |
| 开场 Timeline ①（看桌子） | `Assets/Animation/MapIntro/gamebeginTimeline.playable` | `02574f54ce971a840a1a39089139fdf7` |
| 开场 Timeline ②（走到门） | `Assets/Animation/DoorIntro.playable` | `f527b1286f6c3bb44922b173a251b48e` |
| 开场场景 | `Assets/Scenes/intro-cabin.unity` | — |
| 编组配置 | `Assets/Resources/Trains/TrainConsist.asset` | `f5e6a7b8c9d04b2695e6f70819a2b345` |
| 占位车厢配置 | `Assets/Settings/LongJourneyP1/P1TrainCars.asset` | `d5d328627609ccc4ebd6ad7df65b945f` |

> ⚠️ `P1TrainCars.asset` 里的 `carPrefab` 是 `{fileID: 0}`（空），那条路生成的是 `CreatePrimitive(Cube)` 占位车。**真正的车是 `[列车].prefab`**，由 `SandboxTrainBridge` 实例化。别被这份配置误导。

### 已交付脚本（本次）

| 文件 | 作用 |
|---|---|
| `Assets/Scripts/Interaction/InteractableTimeline.cs` | 互动物件 → 播一条 Timeline |
| `Assets/Scripts/Interaction/Editor/InteractableTimelineCheck.cs` | 菜单 `Snowrail / 互动 / 检查 Timeline 互动接线` |

### 相关既有脚本（不要重复造）

| 文件 | 与本次的关系 |
|---|---|
| `Scripts/Train/TrainConvoy.cs` | 每帧 `Place()` 写 `car.position` / `car.rotation`；`public Transform[] cars` |
| `Scripts/Player/PlayerPlatformRider.cs` | 世界坐标玩家 + LateUpdate 补平台位移差量 |
| `Scripts/Camera/CameraModeSwitcher.cs` | LateUpdate 每帧硬算相机世界姿态（Exterior / Character 两模式） |
| `Scripts/Interaction/InteractableBase.cs` | 互动基类：`id` / `massage` / `logInteractions` / `IsHasCondition()` / `OnInteract()` / **注意基类里拼成了 `DefaultMassage`（不是 Message）** |
| `Scripts/Interaction/PlayerInteractor.cs` | 射线取 `Collider` 再 `GetComponentInParent` 反查；`ignoreTriggers = true`；`inputEnabled` |
| `Scripts/Player/PlayerFirstPerson.cs` | `SetInputEnabled(bool)`、`inputEnabled` |
| `Scripts/Intro/MapIntroDirector.cs` | 开场编排；**`Play()` 是续播这个坑的原始记录在 222-249 行** |
| `Scripts/Intro/SceneryScroller.cs` | intro 专用的"风景后退"假行驶 |
| `Editor/DshUnityMcp/ProjectBridge.cs` | 只支持 `ready/save/close/enable` 的档案桥，**不是** MCP 指令通道 |

---

## 2. 坐标系归属（这一层错了，后面全错）

项目里同时存在两套"列车在走"，结论相反：

| | `intro-cabin` | 沙盘（`SandboxTrainBridge` + `TrainConvoy`） |
|---|---|---|
| 车怎么动 | `SceneryScroller` 把窗外风景沿 +Z 推走再绕回 | 每帧用轨道曲线算 `car.position` |
| 车厢本体 | **永远在原点，没动过** | **真的在世界里跑** |
| 动画怎么写都行 | 是 | 不行，要守下面的表 |

### 谁拥有哪个 transform

| 对象 | 归谁写 | Timeline 能不能写 |
|---|---|---|
| `Car_N`（车厢根） | `TrainConvoy.Place()` 每帧 | ❌ 会被每帧覆盖 |
| `Car_N/Body/...`（车内一切） | 没人抢 | ✅ 安全区 |
| 玩家根 | `PlayerPlatformRider`（补位移）+ `PlayerFirstPerson`（视角） | ❌ 会被钉在原地 |
| `Main Camera` | `CameraModeSwitcher.LateUpdate` | ❌ 每帧互盖 |
| 粒子 | —— | ⚠️ `Simulation Space` 必须是 **Local** |
| Rigidbody（车内） | Unity 物理（世界坐标） | ⚠️ 父级每帧瞬移会喂假速度，抖动/飞出 |

**一句话纪律**：动画只能写在"没有任何脚本每帧写它"的节点上。车内家具都满足，车厢根、玩家根、相机都不满足。

---

## 3. Timeline 运行逻辑（这是本次交接的核心）

### 3.1 三份数据，三个住处

`intro-cabin.unity` 里 `PlayableDirector` 的真实 YAML（节选）：

```yaml
m_PlayableAsset: {fileID: 11400000, guid: f527b1286f6c3bb44922b173a251b48e, type: 2}
m_SceneBindings:
- key:   {fileID: -973242763148009193, guid: f527b1286f6c3bb44922b173a251b48e, type: 2}
  value: {fileID: 2120916468}
```

注意这个**不对称**：

- `key` 带 `guid` → 它指的是 `.playable` 资产里的某条轨道，资产可以搬家、可以共享
- `value` 是裸 `fileID` → 意思是"**本文件内的某个对象**"，出了这个文件等于门牌号没有街道

所以：

| | 内容 | 搬得走吗 |
|---|---|---|
| ① `.playable` 资产 | 轨道、clip、时序 | ✅ Ctrl+C / Ctrl+V / 另存 |
| ② `PlayableDirector` 组件 | 播放器、`m_WrapMode`、`playOnAwake` | ⚠️ 组件本身能拷贝，但见 ③ |
| ③ `m_SceneBindings` | 轨道 → 真实对象 | ❌ **一定断**，必须重拖 |

场景里的 director，`value` 是 `.unity` 的 fileID；prefab 里的 director，`value` 是 `.prefab` 的 fileID。**后者在 `Instantiate()` 时会逐实例重映射到该实例的对应子物件** —— 这正是"把动画做进 prefab，生成就能用"成立的机制。

### 3.2 一帧内发生什么

```
① 建图      Play() / Awake 时一次：每条轨道长成一个 Playable 节点
② 填槽      从 m_SceneBindings 查出这条轨该接谁，把节点接上去
③ Evaluate 每帧推进 dt：时间点对到哪，就取样那个时刻的曲线
④ 写入      Animator 消化完图，把值写进 transform 的 local（不是 Timeline 直接写）
```

失败只可能在前两步，后两步几乎不会错。而 `③` 的 `dt` 就是 `Time.deltaTime`，所以**演出节奏天然跟着时间走**，不需要自己算。

### 3.3 第 ② 步的源码（`Runtime/Animation/AnimationTrack.cs:758-782`）

```csharp
internal Animator GetBinding(PlayableDirector director)
{
    UnityEngine.Object binding = director.GetGenericBinding(key);
    Animator animator = null;
    if (binding != null)   // the binding can be an animator or game object
    {
        animator = binding as Animator;
        var gameObject = binding as GameObject;
        if (animator == null && gameObject != null)
            animator = gameObject.GetComponent<Animator>();
    }
    return animator;       // 可能是 null
}
```

三种结局：

| 绑的是什么 | 结果 |
|---|---|
| `Animator` | ✅ 直接用 |
| `GameObject` | ✅ `GetComponent<Animator>()` 找，找不到算失败 |
| 别的 / 空 | ❌ **这条轨道静默跳过，Console 一个字都不印** |

> **`Animator` 是唯一入场券。** 所以"我明明绑了，它就是不动"永远是同一件事：这条轨没拿到 Animator。
> 注意 `GetComponent<Animator>()` 是**只在绑定对象自己身上**找，不会往父级找。

### 3.4 两条开场 Timeline 的实际构成（存档）

| | 轨道数 | 内容 | 时长 |
|---|---|---|---|
| `gamebeginTimeline` | 2 | Animation×2（相机、车厢摇晃） | 4.5s |
| `DoorIntro` | 8 | Animation×3（相机、门、手）+ Audio×4 + Marker×1 | 动画到 11.1s，**音效撑到 50.3s** |

两条 director 的 `m_WrapMode` 都是 `2`（`None`）。

相机层级（从 `m_Father` 追出来的）：

```
CabinShake        localPos (0.578, 1.71, -3.792)
  └─ Main Camera  localPos (-0.047, -0.033, 0.093)
```

相机曲线首帧 `(-1.08, -0.11, 2.96)` → 世界 `(-0.50, 1.60, -0.83)`，**y = 1.60 = 人眼高度**。
两段的起点相同（`pitch 75°`，低头看桌）；`DoorIntro` 终点 `(1.04, -0.11, 6.11)` + `pitch 3°`（抬头平视，已到门前）。
纵 3.15m + 横 2.12m，而一节车厢 3.19m —— **是在一节车厢内从这头走到那头**。

### 3.5 移植结论

- **曲线上能复用的部分**：所有 clip 的 `path:` 都是空的（= 绑谁动谁），只有 `DoorOpen_v1.anim` 有子路径 `door_handle` / `door_handle_back`。因为 prefab 同源，这两条路径在沙盘车厢里**天然存在**。
- **不能复用的是相机**：那是一套"摇晃节点 + 相机"的两层装置，且相机会被 `CameraModeSwitcher` 每帧覆盖。

---

## 4. 已交付代码

### 4.1 `InteractableTimeline.cs`

挂载位置：车厢里那个可互动的物件（桌子、抽屉、仪表）。
继承 `InteractableBase`，`[AddComponentMenu("Snowrail/互动/互动触发 Timeline (InteractableTimeline)")]`。
`_director` 留空时自动 `GetComponent<PlayableDirector>()`。

**字段**

| 字段 | 默认 | 说明 |
|---|---|---|
| `_director` | 自动 | 要播的 director |
| `_blockWhilePlaying` | `true` | 演出中再按 E 不理 |
| `_playOnce` | `false` | 只能演一次，之后提示变"已看过" |
| `_cooldownSeconds` | `0.25` | 结束后冷却，防手残连按 |
| `_lockPlayerInput` | `true` | 演出期间关 WASD 与视角 |
| `_lockInteractor` | `true` | 演出期间关互动射线 |
| `_restoreOnFinish` | `false` | 播完把被动过的物件还原到演出前 |
| `_extraRestoreTargets` | 空 | 额外要还原的物件 |
| `_prompt` / `_promptPlaying` / `_promptUsed` | 按 E 查看 / 演出中… / 已看过 | 提示字 |

**对外 API**：`Play(GameObject interactor = null)`、`StopNow()`、`ResetUsed()`、`IsPlaying`、`HasPlayed`、`Director`、`event finished`。

**四个刻意的设计决定（不要"优化"掉）**

1. **演出期间只关 input，绝不动玩家的 transform。**
   玩家是 world-space 物件，位置归 `PlayerPlatformRider`。Timeline 一旦写玩家世界坐标，就是每帧把他钉在同一个绝对位置——车开走他就留在原地。

2. **起播一律走 `Restart()`（`Stop` → `time=0` → `Evaluate` → `Play`）。**
   `PlayableDirector.Play()` 是**续播**：播过一次后时间停在片尾，再按等于"从结尾播"，症状是有 log、时间在走、**画面完全不动**。同坑见 `MapIntroDirector.cs:222-249`（2026-10-13 实测）。
   `Evaluate()` 放在 `Play()` 前，是为了先把第 0 帧摆上，免得旧姿势闪一帧。

3. **还原用局部坐标快照。**
   世界坐标快照在列车移动后会把物件拉回"出发时的世界位置"，物件会直接飞出车厢。

4. **锁/解锁是"还原成进场前的值"，不是硬设 `true`。**
   如果触发时玩家本来因为 UI 模式锁着，硬解锁会把 UI 模式一起解掉。
   同时挂了 `OnDisable` 兜底：演出中途物件被关/换场景，至少把人放开。

**Loop 直接判为不可互动**（`IsHasCondition` 返回"Timeline 设成循环播放"）：Loop 永远不结束 → `stopped` 不来 → 玩家被锁死。与其让人查半天，不如挡在前面。

**安全网**：`Update()` 每帧确认 `director.state != PlayState.Playing` 就收尾，不依赖 `stopped` 事件（外部 Stop / 不同播放模式时事件不一定来）。重复调用安全。

### 4.2 `InteractableTimelineCheck.cs`

菜单：`Snowrail / 互动 / 检查 Timeline 互动接线`（优先级 20）。
输出到 Console（有错误 → LogError，只有警告 → LogWarning，全过 → Log）。

**检查项**

| 级别 | 检查 |
|---|---|
| 错误 | 物体（含父/子）没有 `Collider` —— 射线永远打不到 |
| 警告 | 命中用的 `Collider` 是 Trigger（`PlayerInteractor.ignoreTriggers` 默认 `true` 会跳过） |
| 错误 | 没有 `PlayableDirector` |
| 错误 | 同一个 director 被两个互动物件共用（绑定会互相盖） |
| 错误 | `playableAsset` 为空 / `duration <= 0` |
| 错误 | `Wrap Mode = Loop` |
| 警告 | `playOnAwake` 勾着（一进场景就自己播） |
| 警告 | 某条轨道没有绑定 |
| **错误** | **轨道绑到玩家根（或玩家祖先）** —— 列车开走时玩家被钉在原地 |
| 警告 | 轨道绑到相机 —— 与 `CameraModeSwitcher` 每帧互盖 |
| 警告 | 轨道绑到车厢外的物件 —— 车开走后它被留在世界原处 |
| 警告/错误 | 一条轨道都没有 / 所有轨道都没绑 |

**为什么要这支**：上面三种坐标归属错误**在画面上长得一模一样**（按 E 没反应，或东西飞出车厢），但根因完全不同。既然可以用程式判定，就不要用猜的。

**已知局限**

- 用 `FindObjectsOfType`，只扫**已加载场景**。在 Prefab Mode 下跑：玩家/编组都找不到，相关检查会**静默跳过**（`playerRoot == null` 时直接不判）。要查 prefab 内部，需另写针对 `PrefabStage.prefabContentsRoot` 的版本。
- 只看"绑定到了谁"，**不看 clip 内容**（曲线写的是不是 local、有没有多余路径）。更深的体检需读 `.anim`。

---

## 5. 移植到 `[列车].prefab` 的流程

沙盘的车是运行时 `Instantiate` 出来的，**在场景里挂东西会被覆盖**。所以全部操作都在 prefab 内完成。

1. **另存 `.playable`**。不要直接改 `gamebeginTimeline` / `DoorIntro` —— 它们还被 `intro-cabin.unity` 的 director 指着。新建 `Assets/Animation/Interior/<名字>.playable`。
2. **双击 `[列车].prefab` 进 Prefab Mode**。这一步是必须的：在场景里对实例加组件只会变成 override，行为不稳。
3. 选 `Car_2/Body/CabinGreybox`，Add Component → `Playable Director`。Playable 指到第 1 步的资产。
4. **在 Timeline 窗口里逐轨绑定**，拖的是**本 prefab 内的子物件**。绑定会以 prefab 内 fileID 存下，`Instantiate` 时逐实例重映射。
5. 取消 `Play On Awake`；`Wrap Mode = Hold`（播完停在最后一格）或 `None`（播完收回）。
6. 在同一个物件上挂 `InteractableTimeline`（或挂到具体家具上，让 `_director` 自动抓取）。

**生成后唯一需要的代码**（放在 `SandboxTrainBridge` 装完车之后，保险用）：

```csharp
var d = carRoot.GetComponentInChildren<PlayableDirector>(true);
if (d != null) { d.playOnAwake = false; d.Stop(); }
```

> **五节车的问题不需要代码解决**：只在 `Car_2` 放 director，其他四节不放，`GetComponentInChildren` 抓到的一定是主角那节。

---

## 6. prefab 实际层级（照抄用）

根节点：`[列车]`
└─ `列车（占位长方体）`
   └─ `Car_0` … `Car_4`（5 节，结构完全一致）

```
Car_2                                    (0, 0, 0)
└─ Body                                  (0, 0.41, 0)
   └─ CabinGreybox                       (0, 0, 0)
      ├─ 00_结构
      │   ├─ floor_地板                   (0, -0.1, 0)
      │   ├─ ceiling_天花板               (0, 2.5, 0)
      │   ├─ window_left_左窗             (-1.38, 1.5, -1.29)
      │   └─ window_right_右窗            (1.22, 1.5, -1.29)
      ├─ 01_家具                          (-0.79, 0, -0.91)
      │   ├─ table_沙盘台面               (0, 0.75, 0)      ★ 有 BoxCollider
      │   ├─ table_桌腿                   (0, 0.36, 0)
      │   ├─ Stove                       (-1.65, 0.59, -0.2)
      │   ├─ Kettle                      (-1.35, 1.3, -0.14)
      │   ├─ Stool                       (1.11, -0.04, -0.16)
      │   ├─ ChairBack                   (1.27, -0.06, -0.16)
      │   ├─ Shelf                       (2.62, 1.33, 0.72)
      │   ├─ StorageCabinet              (0.64, 0, 1.92)
      │   ├─ DoorLantern                 (-3.15, 2.42, 1.31)
      │   ├─ Carpet                      (-0.5, 0, 1.02)
      │   ├─ 02_摆件
      │   ├─ steam_pipe_… ×2
      │   ├─ FloorCans / Coat / Gun / StovePipe
      │   └─ Door                        (-2.8, 0, 2.0)    ★ 无 Collider
      │       ├─ maindoor                                   ★ 有 Animator（controller 为空）
      │       │   ├─ door_handle         ← DoorOpen_v1 曲线路径
      │       │   ├─ door_handle_back    ← DoorOpen_v1 曲线路径
      │       │   ├─ door_leaf           ★ 也有 Animator
      │       │   └─ door_window_* ×6
      │       ├─ door_frame（静态，别绑）
      │       └─ door_hinge_1 / door_hinge_2
      └─ 02_自发光
          └─ boiler_fire_锅炉火口         (-0.85, 0.5, 0.73)
```

### 三个已核实的细节

1. **`table_沙盘台面` 带 `BoxCollider`** → 桌子可以直接按 E。
2. **`Door/maindoor` 一个 `Collider` 都没有**（只有 Transform + Animator），`door_handle` 也只有 MeshFilter + MeshRenderer。**想让门能按 E，必须自己加一个 Collider**（建议在 `door_handle` 上加，或加一个不可见的 Box）。
3. **5 个 `maindoor` 各自的 Animator 都挂了、但 controller 字段是 `0`（空）**。这正是 Animation Track 想要的干净状态：有 Animator 可驱动，没 controller 不会互抢。
   （`Assets/Animation/maindoor.controller` 里有一个叫 `DoorOpen_v1` 的默认 state，但没有任何 Animator 引用它 —— 是作者的遗留物。若只想开门不开 Timeline，可以给它挂一个 controller 然后 `animator.Play("Open")`。）

---

## 7. 已知坑对照表

| 症状 | 根因 | 修法 |
|---|---|---|
| 按 E 完全没反应 | 没 Collider / 是 Trigger / 没挂 `IInteractable` | 跑体检菜单 |
| 有 log、时间在走、画面不动 | 第二次起播用了 `Play()`（续播） | 用 `Restart()`（脚本已内置） |
| 某条轨道永远不动 | 绑定解析不到 `Animator` | 确认绑定对象自己有 Animator；`GetComponent` 不往父级找 |
| 物体飞出车厢 | 还原用了世界坐标 | 只写 local（脚本已内置） |
| 玩家被钉在原地 | 轨道绑到玩家根 | 改绑玩家底下的手臂节点 |
| 相机抽搐 / 被拉回 | 轨道绑了相机 | 用 `CabinShake/ShotRig` 空节点当锚点，相机去读锚点世界姿态 |
| 按一次 E 锁 50 秒 | 搬了 `DoorIntro` 的音效轨（总长 50.3s） | 删音轨，或只用动画 11.1s 的部分 |
| 一进场景五节车一起演 | `playOnAwake` 勾着 / 五节都有 director | 只放 `Car_2`；`playOnAwake = false` |
| 玩家永远锁在演出状态 | `Wrap Mode = Loop`，`stopped` 不来 | 改 `Hold` / `None`（脚本已挡） |
| 改了曲线不生效 | 没 `AssetDatabase.SaveAssets()` / Timeline 窗口没刷新 | 编辑器工具里要 `SaveAssets` + `TimelineEditor.Refresh(RefreshReason.ContentsModified)`（1.7.7 已确认 public） |
| 绑定全变 None | 在场景里复制 director，或用 `GetComponentInChildren` 抓到隔壁车厢 | prefab 内绑定，路径限定 `Car_2` |
| 根运动跟车厢打架 | `Apply Root Motion` 开着 | 关掉 |

---

## 8. 未完成事项与建议顺序

| 顺序 | 事项 | 说明 |
|---|---|---|
| 1 | **在 prefab 的 `Car_2` 放 director + 一条门轨道** | 这一步同时验证三件事：内部绑定能否随实例存活、路径是否匹配、Animator 是否可用。**先做这个，别一次做全。** |
| 2 | **给 `Door` 补一个 Collider** | 否则门根本没法按 E |
| 3 | 建 `Assets/Animation/Interior/` 下的 `.playable` | 轨道/时序，先只要门开 2 秒 |
| 4 | 加相机锚点 `Car_2/Body/CabinGreybox/CabinShake/ShotCamera` | 空节点即可，做运镜时用 |
| 5 | `CameraModeSwitcher` 加 takeover 开关 | **唯一必须改现有系统的一段**；不加就没法运镜 |
| 6 | （可选）绑定状态打印工具 | 见 §9.3，30 行，值得做 |
| 7 | （可选）intro 两条 Timeline 的整体移植 | 见 §10 的取舍 |

### 关于"要不要把开场那两段搬过来"

已评估过三条路：

- **A. 把车厢搬进沙盘** → 两段原封不动可跑，但尺度/转向架全要重算，视觉一眼假。**不推荐。**
- **B. 搬动画、重建宿主** → 要在 prefab 里造 `CabinShake` / `ShotCamera` / `Door` / `Hand`，逐轨重绑 + 平移曲线。工程量大，为了一段一次性过场不值得。
- **C. 只搬"按 E"那两秒** → 只拿 `DoorOpen_v1`(2s) + `HandMove`(5.9s)，相机轨整条不要（第一人称本来就在看）。**唯一能在现有沙盘上真跑起来的做法，推荐。**

理由：那两段是**一次性线性过场**（有相机走位、脚本化时序、50 秒音效尾巴），而需求是**可重复触发的小互动**。硬搬会带来一堆用不上的包袱。

---

## 9. 验证方法

### 9.1 离线编译（不用开 Unity，30 秒出结果）

在 `Temp/CompileCheck/` 建一个 csproj，`ReferencePath` 指向：

```
W:\unity\version\2022.3.62f3c1\Editor\Data\Managed\UnityEngine\*.dll
W:\unity\version\2022.3.62f3c1\Editor\Data\Managed\UnityEditor.dll
..\..\Library\ScriptAssemblies\*.dll
```

然后 `dotnet build`。**注意**：用 `<ReferencePath>` 而不是 `<Reference Include>`，后者在这套路径下解析不到。跑完记得删掉 `Temp/CompileCheck`。

本次两支脚本已用此法验证：**0 error / 0 warning**。

### 9.2 接线体检

Unity 菜单 `Snowrail / 互动 / 检查 Timeline 互动接线`。

### 9.3 运行期打印每条轨绑到了谁（强烈建议做成工具）

因为第 ② 步失败不报错，最快的定位方式是：

```csharp
foreach (var o in director.playableAsset.outputs)
    Debug.Log($"{o.streamName} → {director.GetGenericBinding(o.sourceObject)?.name ?? "未绑定"}");
```

印出"未绑定"的那条就是回去重拖的那条。

---

## 10. 红线（不要做的事）

1. **不要用 Timeline 写玩家根的 transform** —— 只关 input，要动身体就动玩家底下的手臂节点。
2. **不要绑相机** —— `CameraModeSwitcher` 每帧 LateUpdate 覆盖。
3. **一条 Timeline 只能有一个互动物件** —— 绑定存在 director 上，共用就互相盖。
4. **互动用的 Timeline 不要用 Loop** —— 永远不会结束。
5. **不要把 director 挂在 `trainRoot` 上** —— 那是运行时 `new GameObject` 出来的，每次重建。
6. **不要直接改 `gamebeginTimeline.playable` / `DoorIntro.playable`** —— `intro-cabin.unity` 还在用。
7. **不要靠 `GetComponentInChildren` 找家具** —— 5 节车各有一套同名物件，必须用 `Car_2` 限定路径。
8. **不要在移动父级下放 Rigidbody 做物理互动** —— 每帧瞬移会喂假速度。
9. **改完 `.playable` 记得 `SaveAssets` + `TimelineEditor.Refresh`** —— 否则一进 Play 新建的轨道消失（Play 会从已序列化数据重建 graph）。

---

## 11. 一句话记住整套逻辑

> **Timeline 是一份乐谱，director 是拿着座位表的指挥，而动画是坐在座位上的 Animator 自己演的。**
> 指挥搬到哪个 prefab 都行；座位表只要写的是"自己体内的座位"（prefab 内子物件），就永远有效。

# 计划 · 把剖面手牌面板交给 `HandCardHud` 托管

> 日期：2026-09-29 ｜ 状态：**代码已实施；待你在 Unity 里跑一次生成器 + Play 验收**
> 归属：UI/Interior（节点与 toggle）+ Cards（脚本改造）
> 关联：`Assets/Scripts/Cards/HandCardHud.cs`、`Assets/Scripts/Cards/HandCardDropZone.cs`、
> `Assets/Scripts/UI/Interior/HandPanelToggleView.cs`、`Assets/Scripts/UI/Editor/InteriorHudBuilder.cs`、
> `Assets/Docs/HandCards.md`、`Assets/Scenes/Interior.unity`

---

## 0 一句话目标

把 `Interior.unity` 里那个占位用的 `HandPanel` 节点**改名为 `HandCardHud` 并直接挂上 `HandCardHud` 脚本**，
引用全部显式指定（不再"按名字搜场景容器"），并且**不再在不需要的场景自动创建手牌 HUD**。

---

## 1 现状（为什么会变成现在这样）

**队友脚本的机制**（`HandCardHud.cs`）：

1. `[RuntimeInitializeOnLoadMethod] AutoBoot()` —— 任何场景启动都自动 `new GameObject("[HandCardHud]")`；
2. `Awake` 里自建一个 `DontDestroyOnLoad` 的 Canvas：`ScreenSpaceOverlay`、`sortingOrder = 500`，
   上面放 `DragLayer`、顶部三个投放区（`PLAY CARD / DISCARD / EQUIP`），以及自用的 `HandPanel_Runtime`（1420×250，y=28）；
3. `FindSceneHandPanel()` 用 `FindObjectsOfType<RectTransform>(true)` **全场景遍历**，找到名字正好等于 `"HandPanel"`
   且属于"另一个场景"（即场景实例，不是它自己的持久对象）的节点就**复用它当卡牌容器**；
4. `RebindPanel()` 会对选中的容器 `SetActive(true)`、挂/改 `HorizontalLayoutGroup`、并隐藏子节点 `Hint`；
5. 所有卡牌视图都 `CreateCardView(card, _activePanel)` —— **卡牌是这个容器的子节点**（180×214 + LayoutElement）。

**我们这边**：`HandPanel` 只是空占位（半透明底 + `Hint` 文字），`HandPanelToggleView` 负责把它推进/推出屏幕，
并在收起时关掉 `CanvasGroup.blocksRaycasts`。

**四个问题**：

| # | 问题 | 后果 |
|---|---|---|
| 1 | 靠**字符串名字**耦合（`name != "HandPanel"` 就跳过） | 我们一改名，他就静默退回自建面板，尺寸位置全变，且没有任何报错 |
| 2 | 每次重绑都 `FindObjectsOfType` 全场景遍历 | 脆弱 + 无谓开销 |
| 3 | `AutoBoot` 在**所有**场景造持久手牌 HUD | 开场车厢、结算这类场景也会冒出手牌 UI |
| 4 | 卡牌由他运行时创建 | UI 同学在 Editor 里**看不到**手牌区长什么样，没法调 |

---

## 2 目标形态

```
Canvas（Interior 场景）
├─ HandCardHud              ← 挂 HandCardHud 脚本；面板本体（底板/尺寸），★ 自身不挂布局组
│  ├─ Cards                 ← 卡牌容器：卡牌视图的父节点（_cardRoot），★ 布局组挂它身上
│  │  └─ Card_xxx           ← ★ 唯一由脚本生成的：卡牌视图（数量随数据变）
│  └─ DropZones             ← 投放区容器（场景里摆好；在 Cards 之外，不受布局组影响）
│     ├─ PLAY CARD           ← Image + HandCardDropZone（_action = Play）+ TMP 文案
│     ├─ DISCARD             ← Image + HandCardDropZone（_action = Discard）
│     └─ EQUIP               ← Image + HandCardDropZone（_action = Equip）
└─ DragLayer                ← 拖拽层（★ 必须在 Canvas 下、铺满全屏、保持 Canvas 最后一个 sibling）
```

- ★ **除卡牌视图外，UI 节点全部在 Editor 里摆好**：面板自身、`Cards`、`DropZones`、三个投放区、`DragLayer`……
  运行时不再 `CreateRect` / `CreateDropZone` 造 UI（它们本来就是“长什么样由美术定”的东西）；
- 引用全部走 `[SerializeField]`：`_panel`（留空 = 自身）、`_cardRoot`（= `Cards`）、`_dropZones` 数组、`_dragLayer`；
- **删掉** `FindSceneHandPanel()` 的名字搜索；
- **删掉**全局 `AutoBoot`（本方案下不需要任何“场景白名单”来限制它）；
- 挂载即生效：**场景里不放这个节点 = 该场景没有手牌 UI**，白名单问题自然消失。

> **为什么 `DropZones` 不直接挂面板下？** 因为布局组会接管**直接子节点**：`HorizontalLayoutGroup`（他会在面板上挂）
> 会把投放区容器当成“又一张卡”去排布。所以单开一层 `Cards` 把布局组关进去，`DropZones` 放在它外面。
>
> **为什么 `DragLayer` 不挂面板下？** 它得是个**铺满全屏**且**在同 Canvas 内置顶**的层：
> 面板只有 1400×320、还在屏幕底部，卡牌从面板拖出去后需要在大范围内移动（拖到投放区）。
>
> ★ **硬约束（核对时发现）**：`DropZones` **必须在面板矩形以内**（推荐面板内顶部一条）。
> 因为“收起手牌”是靠**把面板滑出屏幕**实现的 —— 如果投放区溢出面外，面板下移后它还会残留在屏幕边缘。
>
> **面板高度算账**：卡牌 214 + 上下 padding 36 = **250**，再加投放区那一条（他原来是 74）≈ 324
> → **面板建议 1400×380**（留余量），或把投放区放成面板底部的一条。
>
> ★★ **收起位置不再手填**（实施时改掉了）：`HandPanelToggleView` 改成
> 按**面板实际高度**算偏移 = `面板高 + _collapseMargin(24)`，直接把整块推到屏幕下方之外。
> 这样面板从 320 改成 380（或以后再加高）都不会“露一截在屏幕边缘”，也不需要两处数字同步。

---

## 3 采用方案 · 场景化实例

- `HandCardHud` 挂在场景节点上，**每个需要手牌的场景各放一份**（首期只放剖面 `Interior.unity`）；
- 脚本不再是 `DontDestroyOnLoad` 单例，`Instance` 改成"当前场景那一份"（`Awake` 赋值、`OnDestroy` 里 `== this` 才清空）；
- 不需要自建 Canvas：卡牌、投放区都挂在 `HandCardHud` 节点下；**`DragLayer` 挂在 Canvas 下**（要全屏 + 置顶，见 §2）；

| | |
|---|---|
| ✅ 好处 | 层级在 Editor 里完全可见可调；不需要任何名字搜索；不需要白名单；一个节点管完 |
| ⚠️ 代价 | 切场景时卡牌视图会重建（现在每次 `RefreshCards` 也是全重建，实际无感）；**拖拽层只能在同一 Canvas 内置顶**（见 §5 第 2 条） |

> **决定（2026-09-29）**：采用场景化实例方案。理由：引用显式化、干掉名字搜索、干掉全局自动创建 —— 三个问题一次解决；
> 代价（拖拽层层级、卡牌视图重建）已评估为可接受。
> ※ 早期版本的“持久单例 + 场景白名单”备选方案**已废弃并从本文档删除**（不要再按那个方向改）。

---

## 4 改动清单

### 4.1 我们这边（UI/Interior）

| 文件 / 对象 | 动作 |
|---|---|
| `Interior.unity` 里的节点 | `HandPanel` → **改名 `HandCardHud`**；**尺寸从 1400×320 改为 1400×380**（原高度装不下“投放区条 + 卡牌”，见 §2）—— ★ 生成器已有现成的“旧名迁移”机制：`EnsureChild(parent, "HandCardHud", legacyName: "HandPanel", …)` 会直接把它改名并复用，**不会重建节点** |
| 同上节点 | 挂上 `HandCardHud` 脚本；删掉 `Hint` 占位子节点；**自身不要挂布局组** |
| **新建 `Cards` 子节点** | `HandCardHud` 的子节点，铺满面板内部（留 padding）；**布局组挂这一层**，卡牌视图也归它 |
| **新建 `DropZones` 容器** | `HandCardHud` 的子节点（在 `Cards` **之外**，所以不会被布局组排）；**必须落在面板矩形内**（见 §2 硬约束），推荐做成面板顶部一条；★ 在子节点顺序里要放在 `Cards` **之后**，否则会被卡牌盖住 |
| **新建 3 个投放区节点** | `PLAY CARD` / `DISCARD` / `EQUIP`，每个：`Image`(Raycast ✓) + `HandCardDropZone`（在 Inspector 里选 `_action`）+ 一个 TMP 文案子节点 |
| **新建 `DragLayer` 节点** | ✖ **不是面板子节点** —— 放在 `Canvas` 下，anchor 铺满全屏，并保持它是 Canvas 的**最后一个子节点**（置顶） |
| `HandCardHud` 的引用 | `_panel` = 自身；`_cardRoot` = `Cards`；`_dropZones` = 拖 3 个投放区；`_dragLayer` = 拖 `DragLayer` |
| `HandPanelToggleView._panel` | 指到改名后的 `HandCardHud` 节点（行为不变：推入/推出屏幕 + 广播 `ExpandedChanged`） |
| `HandPanelToggleView._startExpanded` | ★ **取消勾选 = 开局收起**（2026-09-29 定），玩家点 `Btn_HandToggle` 才展开；开局按钮文案自然就是 `Show Hand` |
| ~~`HandPanelToggleView._collapsedPosition`~~ | ✅ **实施时废掉了这个字段**：收起偏移改由脚本按面板高度自动算（`CollapsedPosition` 属性），新字段 `_collapseMargin = 24`（页边余量） |
| ~~收起时隐藏投放区~~ | ✅ **不需要了**：`DropZones` 是面板的子节点，**跟着面板一起滑出屏幕**；如果以后改成投放区固定在屏幕上、不随面板动，再给 toggle 加一个 `_dropZones` 字段（备选方案） |
| `InteriorHudBuilder` | 同步：节点名改成 `HandCardHud`（legacyName 迁移）、不再创建 `Hint`、**同一批次里把 `Cards`/`DropZones`/3 个投放区/`DragLayer` 建好并连线**（与现有“补齐不删已有”的策略一致）；★ `_collapseMargin` 不需要生成器写（脚本默认 24 就够） |

> 我们**不动** `HudInteractView` / `StatIconView` / 图标那块，本次只碰手牌面板这一条线。

### 4.2 他那边（`Scripts/Cards/HandCardHud.cs`）

> ✅ 已确认：本模块在**代码阶段可以改**（由 UI 侧直接改，改完请 Cards 同学 review 一遍）。
> 原因：A 方案必须两侧一起改才能跑通 —— 他的脚本现在是 `DontDestroyOnLoad` 单例 + 自建画布，
> 单挂到场景节点上会在 `Awake` 里因 `Instance != null` 自杀，手牌 UI 直接消失。

1. 删 `[RuntimeInitializeOnLoadMethod] AutoBoot()`；
2. 删 `FindSceneHandPanel()`，改成 `[SerializeField] private RectTransform _panel;`（留空 = 用自身）；
3. 删自建的 `HandPanel_Runtime` 与 `_persistentPanel` 相关分支；
4. `Instance` 改成场景实例 —— ※ 核对后：**`OnDestroy` 里已经是 `if (Instance == this) Instance = null;`**，所以这条只剩“删掉 `DontDestroyOnLoad`”+ 删头部的重复实例判断；
5. `RebindPanel()` / `RebindAndRefresh()` 简化为 `Refresh()`（面板引用固定，不需要重绑）；
   其中 `ConfigureCardLayout(_activePanel)` 改成 **`ConfigureCardLayout(_cardRoot)`** —— 布局组挂 `Cards`，不挂面板；
   ⚠️ 顺带改一手：现在的写法是 `GetComponent ?? AddComponent`（好，能保留场景里的组件），但**后续 `spacing/padding/childAlignment` 是无条件覆盖的** → 美术在场景里调的间距会被代码吃掉。建议改成“只在自己新建布局组时才写默认值”，或者把这些值改成 `[SerializeField]`；
6. `RefreshCards()` 里 `CreateCardView(card, _activePanel)` 改成 **`CreateCardView(card, _cardRoot)`**；
7. **删 `BuildDropZones()` / `CreateDropZone()`**；`_dropZones` 改成 `[SerializeField] private HandCardDropZone[] _dropZones;`
   （场景里已经摆好，脚本只负责订阅它们的 `DropRequested`；已订阅的要在 `OnDisable`/`OnDestroy` 里退订）；
   ⚠️ **必须同时加判空**：`OnCardBeginDrag` 里那行 `for (int i = 0; i < _dropZones.Length; i++)`（第 ~326 行）没判 `_dropZones == null`，场景里忘了拖引用就会在**拖第一张牌时 NRE**；
8. **`DragLayer` 改成 `[SerializeField] private RectTransform _dragLayer;`**（场景节点，从 Canvas 下取），
   拖拽时仍然 `view.transform.SetParent(_dragLayer, true)` + `SetAsLastSibling()`，但**不再创建**；`BuildCanvas()` 整个删掉；
   ⚠️ **删 `BuildCanvas()` 必须同步改 `DragLayer` 属性**：它现在是 `_dragLayer != null ? _dragLayer : _canvas.transform as RectTransform;`，`_canvas` 字段一删就编译不过 → 回退改成 `_panel`（或直接去掉回退）；
9. 视方案删掉 `DontDestroyOnLoad` / `SceneManager.sceneLoaded` / `GameEvents.SceneChanged` 中的多余订阅；
10. `AddLabel()` / `CreateRect()` **必须保留** —— 它们仍被 `CreateCardView()` 用来生成卡牌子节点（Icon / 标题 / 描述）。
    只有 `CreatePanel()`（专给 `HandPanel_Runtime` 用）随 `BuildCanvas()` 一起删。
    ⚠️ 小备注：他造卡牌文案用的是**旧版 `Text`**（`LegacyRuntime.ttf`），而我们新建的投放区文案用 **TMP** —— 字体渲染会略有差异但也无妨；以后要统一另开一条小活。
11. `Start()` 里的 `RebindAndRefresh()` 保留即可（改成 `Refresh()`）；⚠️ **不要把 `HandCardHud` 节点做成“开局 inactive”来隐藏手牌** —— `Start()` 不会跑，之后就永远没牌；隐藏只靠 toggle 把面板推走。

### 4.3 `Scripts/Cards/HandCardDropZone.cs` —— 需要一个小改（否则场景里手摆的投放区会隐形）

现状：`_action` 是 `[SerializeField]`（Inspector 能选 ✅），但 **`_normalColor` / `_hoverColor` 是私有的、没序列化** ——
它们只在 `Configure(action, normal, hover)` 里赋值。如果投放区改成场景里手摆、没人调 `Configure`，
两个颜色就是默认的透明黑 → 一 hover 变透明，看起来像“投放区消失了”。

改法（二选一）：

- **推荐**：把 `_normalColor` / `_hoverColor` 改成 `[SerializeField]`，并在 `Awake()` 里 `EnsureImage()` + 把当前颜色写成 `_normalColor`；
  `Configure()` 保留（代码路径仍可用），但不再是从场景使用的必经之路；
- 或者：给它加一个 `[ContextMenu("应用颜色到 Image")]`，手摆时点一下把颜色刷进 Image（不改字段可见性）。

> 顺带确认：`EnsureImage()` 会在没有 Image 时 `AddComponent` —— 场景里我们直接放好 Image，它就只是 `GetComponent`，兼容。

---

## 5 已确定的取舍（原待拍板 4 问）

| # | 问题 | 结论 | 说明 |
|---|---|---|---|
| 1 | 哪些场景要有手牌？ | **用“场景里放不放节点”表达** | 放 `HandCardHud` 节点 = 该场景有手牌。首期只放剖面（`Interior.unity`），主地图/探险要开的时候再各放一份 |
| 2 | 拖拽层要不要盖住别的 Canvas？ | **先不要求** | `DragLayer` = **场景节点**（挂在 `Canvas` 下、铺满全屏、保持 Canvas 最后一个 sibling）+ 运行时 `SetAsLastSibling()` 保证置顶，同 Canvas 内够用。★ 已知限制：盖不住**其他更高 sortingOrder 的 Canvas**，以后出现浮层需求再把这个层搬去高 order 画布 |
| 3 | 卡牌归属 | **维持：卡牌是面板子节点** | 收起手牌 = 卡牌跟着滑出屏幕（与现状一致，也与 `ExpandedChanged` 语义一致） |
| 4 | 节点名 | **`HandCardHud`** | 节点名 = 脚本名 = 类名，避免“名字对不上就静默失效”这类问题 |
| 5 | 开局是展开还是收起？ | ★ **开局收起**（2026-09-29 定） | 玩家点 `Btn_HandToggle` 才展开；避免一进场景就挂着一个空面板 + 三个空投放框。实施时记得 `_startExpanded` **取消勾选**（场景里已经序列化成 true 了） |

> 只剩一项在实施时顺便确认：**首期哪些场景真的放这个节点**（属于在 Unity 里摆放的活，不影响代码结构）。

---

## 6 验收标准

- [ ] Console 里不再出现 `HandPanel_Runtime` 相关对象；
- [ ] **运行时不再新建 UI 节点**（投放区/拖拽层在 Editor 里就存在，Play 前后 Hierarchy 结构不变）；
- [ ] **三个投放区在 Editor 里可见可调**（位置/尺寸/底色/文案），且 hover 变色正常（不会变透明）；
- [ ] **投放区跟着手牌面板一起滑出屏幕**（收起后看不到那三个框）；
- [ ] 拖拽途中卡牌显示在最上层（盖住其他卡牌与面板内其他元素）；
- [ ] 面板上的布局组只作用于 `Cards` 直系子节点，投放区没被排进去；
- [ ] 运行时有牌时，卡牌子节点出现在场景里那个 `HandCardHud` 节点下面；
- [ ] 之后**移动/改名面板不需要改任何代码**（引用是显式的）；
- [ ] 打开一个**没放** `HandCardHud` 的场景（如 `intro-cabin.unity`），不会有手牌 UI 冒出来；
- [ ] `Btn_HandToggle`：点一下推出、再点一下推出屏幕；**收起时三个投放区一起消失**；收起后不挡点击；
- [ ] 拖拽卡牌到 `PLAY CARD / DISCARD / EQUIP` 仍然正常，且拖拽中的卡牌显示在最上层。

---

## 7 落地顺序

1. ✅ 方案确认（A）与取舍拍板（§5）—— 2026-09-29 完成；
2. ✅ 改 `HandCardHud.cs` + `HandCardDropZone.cs`（§4.2/§4.3）—— 已完成；
3. ✅ 改生成器 + toggle（§4.1）—— 已完成；⬜ **待你在 Unity 里点一次 `Tools/Snowrail → 构建 / 补齐剖面 HUD`** 把场景节点建/改名并连线；
4. ⬜ Play 走一遍 §6 的验收清单（需要你在 Unity 里做）；
5. ⬜ 验收通过后把本文档状态改成 `已实施（已验收）`，并在 §10 补一行。

---

## 8 附：目录约定

- 本类文档统一放 `Assets/Scripts/UI/Plan/`，命名 `YYYY-MM-DD-<主题>.md`；
- 计划文档是**进度性质**的，落地后把顶部"状态"改成 `已实施` 并补一行实际改动摘要，不要删掉。

---

## 9 实施前核对结论（2026-09-29）

**结论：可以开始实施。** 无阻塞项；但有下文 6 条必须先补进计划。

### 9.1 已核对的事实（都是看代码/场景确认的，不是推测）

| 核查项 | 结论 |
|---|---|
| `HandCardHud.cs` 是否被别处引用？ | ❌ **没有任何人用 `HandCardHud.Instance`**（全仓库搜过）→ 改成场景实例安全 |
| 卡牌拖拽是否依赖 HUD？ | ❌ `HandCardView.RestoreOriginalParent()` 自己记着原父节点，**不依赖 HUD** → 换成场景 `DragLayer` 可行 |
| `HandCardDropZone` 能不能在 Editor 配？ | ✅ `_action` 是 `[SerializeField]`；⚠️ `_normalColor/_hoverColor` 没序列化（见 §4.3，不是可选项） |
| `HandCardSystem`（数据系统）要不要一起改？ | ❌ **不动**。它自己 `BeforeSceneLoad` AutoBoot + `DontDestroyOnLoad`，是**持久的数据层**，而 HUD 是表现层 —— 两者生命周期不同是正常的 |
| `HandCardView` / `HandCardPrefabTester` / `HandCardDemoSeeder` | ❌ 都不依赖 HUD（Tester 只调 `Services.Hand`，Seeder 是场景组件）→ 不用动 |
| `Interior.unity` 现状 | ✅ 仍有 `HandPanel`（+ 子节点 `Hint`），没有同名冲突；`EventSystem` 存在 |
| 生成器现状 | ⚠️ `GeneratedRootNames` 里还是 `"HandPanel"`，且会创建 `Hint` → **必须同步，否则“清除/补齐”会漏掉或重建出重复节点** |

### 9.2 必须补的 6 条（已写入上文对应章节）

1. **投放区必须在面板矩形内**（面板高度建议 320 → ~360）—— 否则“滑出屏幕隐藏”会残留（§2 硬约束）；
2. **`AddLabel()` / `CreateRect()` 不能删**（原文档写错了：它们还被 `CreateCardView()` 用着，只能删 `CreatePanel()`）（§4.2-10）；
3. **生成器同步**：`GeneratedRootNames` 把 `"HandPanel"` 改 `"HandCardHud"`，并加上 `"DragLayer"`；`DragLayer` 建好后要 `SetAsLastSibling()`（§4.1）；
4. **非破坏式生成器的例外**：允许删除占位子节点 `Hint`（要写进生成器注释，否则下次又冒出来）；
5. ✅ **开局展开状态：已定 = 收起**（2026-09-29）→ `_startExpanded` 已置 false；收起偏移由脚本自动算（无需同步数字）
6. **与我们的 HUD 的渲染顺序**：都在同一个 Canvas 里，靠 sibling 顺序定层级 —— `HandCardHud` 要建在 `HUD_Buttons` **之前**，这样按钮画在手牌之上（和现在一致）

### 9.3 实施顺序（与 §7 一致，加了依赖标注）

1. 先改 `HandCardDropZone.cs`（§4.3，独立，不依赖其他改动）
2. 再改 `HandCardHud.cs`（§4.2）—— 此时场景里还是旧节点，会退化成“无 HUD”（预期中间态）
3. 然后一次性完成场景 + 生成器（§4.1），跑一次菜单把节点与连线补齐
4. Play 过 §6 验收清单，把本文档状态改成 `已实施`

### 9.4 第二轮核对的新发现（2026-09-29，共 8 条，已分别写入上文章节）

| # | 发现 | 不处理会怎样 |
|---|---|---|
| 1 | `OnCardBeginDrag` 里 `_dropZones.Length` **没判空**（~326 行） | 场景里忘拖这个数组 → **拖第一张牌就 NRE**（§4.2-7） |
| 2 | `DragLayer` 属性回退用了 `_canvas` | 删 `BuildCanvas()` 后**编译不过**（§4.2-8） |
| 3 | `ConfigureCardLayout` **无条件覆盖** spacing/padding/alignment | 美术在场景里调的间距会被代码吃掉（§4.2-5） |
| 4 | `Instance` 语义**本来就已经对了** | 实施时别去重写 `OnDestroy`，只需删 `DontDestroyOnLoad`（§4.2-4） |
| 5 | 生成器已有 **legacyName 迁移机制** | 不用手改场景：传 `legacyName: "HandPanel"` 它会把现有节点改名复用（§4.1） |
| 6 | `DropZones` 的 sibling 顺序必须靠后 | 放在 `Cards` 前面会被卡牌盖住（§4.1） |
| 7 | 别用“开局 inactive”隐藏 HUD | `Start()` 不跑 → 永远不出牌（§4.2-11） |
| 8 | `Assets/Docs/HandCards.md` 描述的是**旧机制** | 实施完必须同步该文档，否则下一个人按旧文档接线 |

> 另外确认过：`Interior.unity` 里**没有任何 Prefab 实例**（不存在 HandCard.prefab 实例残留），`EventSystem` 在位，全仓库没有人引用 `HandCardHud.Instance`。

### 9.5 第三轮核对（针对“开局收起”这个决定）

| # | 发现 | 说明 |
|---|---|---|
| 1 | ★ **面板高度与收起距离曾经是耦合的** | 面板 320 → 380 后 `-340` 会露一截 → ✅ **已修**：收起偏移改成按面板实际高度自动算（`CollapsedPosition`），以后改高度不用管这个值 |
| 2 | **开局收起时 `SetExpanded(false, instant: true)` 是瞬间到位** | ✓ 不会出现“进场景先看到面板滑下去”的闪现 |
| 3 | **开局收起后，手牌与投放区都不可见也不可点** | ✓ 符合预期：`ApplyPanelInteraction()` 会把 `CanvasGroup.blocksRaycasts/interactable` 一并关掉，不会留隐形热区 |
| 4 | **`HandCardPrefabTester` 不能再放进面板里调** | `Assets/Prefabs/Cards/README.md` 已经写了“不要放进默认隐藏的面板”；开局收起后这条更要遵守（放进去就看不见） |
| 5 | **收起状态不影响拖拽层** | `DragLayer` 挂在 Canvas 下、不在面板里，所以“展开 → 拖牌 → 卡牌挂到 DragLayer”这条链与收起状态无关 |
| 6 | 玩家要展开才能看到牌 | 所以 `Btn_HandToggle` 的按钮文案/提示要知道自己的状态（`_labelWhenCollapsed = "Show Hand"` ✓ 已实现） |

---

## 10 实施备忘（落地时填）

| 日期 | 做了什么 | 改动文件 | 遗留 |
|---|---|---|---|
| 2026-09-29 | 方案 A 确认，取舍拍板；本文档建立 | — | 待改代码 |
| 2026-09-29 | 追加决定：**投放区（含其容器）与拖拽层也持久化成场景节点**，运行时不造 UI；补充 `HandCardDropZone` 颜色字段未序列化的风险与改法（§4.3） | — | 待改代码 |
| 2026-09-29 | 删除已废弃的“持久单例 + 白名单”备选方案（§3 只保留所选方案与理由） | — | 待改代码 |
| 2026-09-29 | 结构纠正：① 面板下新增 `Cards` 层承载布局组（否则投放区会被当卡排）；② `DragLayer` 改挂 **Canvas** 下（必须全屏+置顶，不能在面板里）；③ 投放区随面板滑出，toggle 不再需要额外字段 | — | 待改代码 |
| 2026-09-29 | 实施前核对：新增 §9（结论：可实施 + 6 条待补）；修正 §4.2 中“`AddLabel` 可删”的错误（它仍被卡牌视图使用） | — | 待改代码 |
| 2026-09-29 | 第二轮核对（§9.4）：又查出 8 条实现级问题 —— `_dropZones` 未判空会 NRE、`DragLayer` 属性依赖 `_canvas` 会编译失败、布局值被无条件覆盖、生成器可用 legacyName 迁移、sibling 顺序、别用 inactive 隐藏、`HandCards.md` 需同步 | — | 待改代码 |
| 2026-09-29 | 决定 **开局收起**（`_startExpanded` 取消勾选）；第三轮核对（§9.5）发现面板高度与 `_collapsedPosition` 耦合 → 面板 320→380、collapsed 改 -404，且由生成器按面板高度计算 | — | 待改代码 |
| 2026-09-29 | ★ **实施（代码部分）**：① `HandCardHud.cs` 去 AutoBoot / 去 `DontDestroyOnLoad` / 去名字搜索 / 去自建 Canvas+投放区，改场景实例 + `_panel`/`_cardRoot`/`_dropZones`/`_dragLayer` 显式引用；`Refresh()` 取代 `RebindAndRefresh/RebindPanel`；`_dropZones` 判空；`DragLayer` 属性不再依赖 `_canvas`；`ConfigureCardLayout` 只在新建布局组时写默认值；② `HandCardDropZone.cs` 颜色字段序列化 + `Awake` 应用；③ `InteriorHudBuilder` 建 `HandCardHud`(legacyName=HandPanel)/`Cards`/`DropZones`/3 投放区/`DragLayer` 并连线、删 `Hint`、面板高度抬到 380、写 `_startExpanded=false` 与派生的 `_collapsedPosition`；④ `HandPanelToggleView` 默认值改开局收起 / -404；⑤ 同步 `Docs/HandCards.md` | 见“改动文件”列 | **待 Unity 内跑生成器 + Play 验收** |

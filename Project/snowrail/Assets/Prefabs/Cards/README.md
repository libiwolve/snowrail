# 卡牌 Prefab 测试

> ⚠️ **历史文档**：2026-11 后手牌已 3D 化，`HandCardPrefabTester` 已删除；本文描述的是旧 2D
> `HandCard.prefab`（180×214）的测试流程，不再适用。
> 当前 3D 卡资源（通用 `CardModel.fbx` + 每卡正面贴图）见
> `Assets/Scripts/UI/Plan/2026-11-06-手牌3D化设计.md` §三·五。

## 开始测试

1. 打开 `Assets/Scenes/Interior.unity`，将本目录的 `HandCard.prefab` 拖到场景 Canvas 下。不要放进默认隐藏的面板。卡面为 180 × 214。
2. 选中实例，`Hand Card Prefab Tester` 的 **Card Data** 默认是已有的 `Card_WarmDrink.asset`，**Add On Start** 默认开启。
3. 点击 Play。Prefab 通过 `Services.Hand.Add` 发一张牌，随后隐藏自身预览，由现有手牌 HUD 显示可操作的卡牌。
4. 点击手牌，或拖到顶部 **PLAY CARD**，验证出牌后变暗、保留在手牌、不可重复打出；拖到 **DISCARD** 验证进入弃牌堆。
5. Play 中可通过测试组件右上角菜单 **Add Test Card** 再发一张。复制场景中的 Prefab 可测试同图纸多张独立实例。

在空场景测试时，需要一个启用的 Canvas（带 Graphic Raycaster）和 EventSystem（Standalone Input Module）；可通过 `GameObject > UI` 菜单创建。GameManager、HandCardSystem、HandCardHud 会使用现有自动启动逻辑创建。

## 更换卡牌与测试范围

- 将其他 CardData 拖到 **Card Data**。编辑模式下可执行测试组件菜单 **Refresh Card Preview** 更新预览文字、颜色和图标。
- 已有 `Card_SnowShovel.asset` 可用于行动牌测试；`Card_InsulatedCoat.asset` 可用于装备牌测试。Event 类型按现有规则不能发到手牌。
- **EQUIP** 成功需要游戏状态中有当前受控角色且背包有空位；本 Prefab 不创建角色或修改容量。缺少角色时可验证操作被拒绝且卡牌留在原处。
- 打出只验证现有手牌规则。Warm Drink 的卡面描述是效果占位，当前不会实际增加角色体温。
- 手工场景预览与运行时 HUD 卡面是两个阶段：HUD 仍由原有 `CreateCardView` 动态创建，修改本 Prefab 的排版不会改变 HUD 卡面。本次不改 HUD 生成方式。

## 组件与边界

根节点含 Image、CanvasGroup、LayoutElement、HandCardView 和新增的 HandCardPrefabTester。子节点为 Title、KindLabel、Icon、Description、Stats、StateLabel；图标和状态覆盖层默认隐藏，仅根背景接收鼠标射线。

关闭/移除 HandCardPrefabTester 可把资源作为普通 UI 卡面复用。若在自定义代码中直接实例化它，须用 `HandCardView.Configure(card, color)` 绑定有效数据；卡牌交互通过 `PointerEntered`、`PointerExited`、`PointerClicked`、`BeginDragRequested`、`Dragged`、`EndDragRequested` 事件响应，不需要持有 HUD 引用。

本次只新增 Prefab、配套测试组件及说明；复用现有 CardData，没有修改任何已有脚本、场景或 Core 全局变量。发牌只在 Play 时通过公开接口创建 CardInstance，不改图纸资源。

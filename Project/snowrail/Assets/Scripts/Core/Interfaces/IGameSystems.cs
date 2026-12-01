// =============================================================================
//  IGameSystems.cs —— 全部子系统接口（一份看完）
//  归属：Core（公共骨架）。★ 跨子系统只认这些接口，不认具体类。
//  规则：要加/改方法 → 先在群里说，改完同步更新 Assets/Docs/Architecture.md 第 6 节。
//  本轮：这些接口**只声明不实现**，谁领了子系统谁去写实现类。
//  ⚠️ 2026-10-11：`IUISystem.LoadUIPrefab` 收的是预制体引用（`GameObject`）
//     ⇒ 本文件从"不依赖 UnityEngine"变成 **只为一个方法依赖**（其余接口仍是纯 C#）。
//     想彻底去掉这个依赖：让 UI 那边自己定加载方式，把该方法从这个接口里拿掉。
// =============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Core
{
    /// <summary>所有子系统的公共基接口。实现类由 GameManager 统一注册。</summary>
    public interface IGameSystem
    {
        /// <summary>系统名（日志/调试用），建议用目录名，如 "Map" / "Train"。</summary>
        string SystemName { get; }

        /// <summary>注册到 GameManager 时调用一次（在这里 Services.Register 自己）。</summary>
        void OnRegister(GameManager manager);

        /// <summary>场景切换时通知（子系统据此显示/隐藏、决定是否继续更新）。</summary>
        void OnSceneChanged(GameSceneId from, GameSceneId to);
    }

    /// <summary>统一行动消耗；AdvanceAction 已推进时间，调用方不要再次 AdvanceMinutes。</summary>
    public interface ISurvivalSystem : IGameSystem
    {
        bool IsReady { get; }
        SurvivalCost Preview(SurvivalAction action, int minutes);
        int AdvanceAction(SurvivalAction action, int minutes);
        void SetModifier(string characterId, SurvivalModifier modifier);
        void RemoveModifier(string characterId, string sourceId);
    }

    // =========================================================================
    //  ① 主场景地图（Map/）
    //  负责人职责：六边形网格铺设、逐格地形查询、区域划分、
    //              停车时"判定点"落在哪一格/哪个区域、按区域给出事件牌池、
    //              连片同类地形（例如成片树林）的整体拼接与美观、视差分层的表现。
    // =========================================================================
    public interface IMapSystem : IGameSystem
    {
        /// <summary>查询某格的逻辑地形。</summary>
        TerrainType GetTerrain(HexCoord hex);

        /// <summary>查询某格属于哪个区域（下车事件池按区域给）。</summary>
        RegionType GetRegion(HexCoord hex);

        /// <summary>该格是否已探明（迷雾：视野默认周围一格以内）。</summary>
        bool IsExplored(HexCoord hex);

        /// <summary>以 center 为中心揭开 radius 格迷雾。</summary>
        void RevealAround(HexCoord center, int radius);

        // 注：**事件牌池不在这里** —— 事件由独立的 IEventSystem 负责（见下方"事件系统"）。
        //     地图只回答"这格是什么地形 / 属于哪个区域"，事件系统据此挑牌。

        /// <summary>把逻辑格坐标转成世界坐标（表现层用；给列车/摄像机定位）。</summary>
        bool TryGetWorldPosition(HexCoord hex, out float x, out float y, out float z);

        // —— 资源（2026-11-04 补；11-04 晚改成字符串 id，加新资源不用改代码）——
        // 事件系统挑牌时要问「这格能捡到什么」，比如"温泉旁边有枯木"才能生火。
        // 这几格的数据由 Map/PCG 的资源层写进 MapCell，地图只负责如实回答。

        /// <summary>
        /// 查询某格的资源位掩码：第 n 位（<c>1 &lt;&lt; n</c>）= 第 n 种资源存在，0 = 什么都没有。
        /// ★ 第 n 种是哪个资源由 <see cref="ResourceIds"/> 决定（按 id 字典序，确定性）。
        ///   要判断某一种资源请用 <see cref="HasResource"/>，别自己拆位。
        /// </summary>
        int GetResources(HexCoord hex);

        /// <summary>这张图上有哪些资源 id，下标 = 位掩码的位序。（空数组 = 没跑资源层）</summary>
        string[] ResourceIds { get; }

        /// <summary>资源 id → 位序；这张图上没有这种资源返回 -1。</summary>
        int ResourceIndexOf(string resourceId);

        /// <summary>该格有没有某种资源。id 用 <see cref="ResourceIds"/> 里的字符串（如 "wood"）。</summary>
        bool HasResource(HexCoord hex, string resourceId);

        /// <summary>该格某种资源的丰度 1~5；没有这种资源返回 0。</summary>
        int GetResourceAmount(HexCoord hex, string resourceId);
    }

    // =========================================================================
    //  ② 列车（Train/）
    //  负责人职责：长方体（原型期不做模型）带惯性的前进/后退/停靠、
    //              破雾效果、停车时抛事件牌、事件牌从画面上方像吊牌一样垂下、
    //              左下角挂起圆圈事件。
    // =========================================================================
    public interface ITrainSystem : IGameSystem
    {
        /// <summary>请求停车（会走减速惯性，停稳后发 GameEvents.TrainStopped）。</summary>
        void Stop();

        /// <summary>请求前进（带加速惯性）。</summary>
        void MoveForward();

        /// <summary>请求后退（需要 ReverseLocomotiveUnlocked）。</summary>
        void MoveBackward();

        /// <summary>切换行驶方向（未解锁反向火车头时应被拒绝）。</summary>
        bool TrySetDirection(TrainDirection dir);

        /// <summary>列车是否停稳（停稳才能下车/切剖面）。</summary>
        bool IsStopped { get; }
    }

    // =========================================================================
    //  ③ 横版剖面（Interior/）
    //  负责人职责：2D 剖面侧视场景（能看到车厢内部与 NPC）、
    //              与主场景状态保持一致（主场景黑夜→车内也黑夜；路过地形→窗外换景色）、
    //              点击热点交互：窗帘拉开看外面 / 床铺睡觉 / 仓库进出。
    // =========================================================================
    public interface IInteriorSystem : IGameSystem
    {
        /// <summary>进入某个车厢（按车厢 id）。</summary>
        void EnterCarriage(string carriageId);

        /// <summary>离开剖面回到主场景。</summary>
        void LeaveCarriage();

        /// <summary>某热点被点击（窗帘/床铺/仓库…）。表现由本系统处理，业务后果调别的系统。</summary>
        event Action<string> HotspotClicked;
    }

    // =========================================================================
    //  ④ 外出探险（Exploration/）
    //  负责人职责：杀戮尖塔式节点图移动、角色牌当棋子、
    //              每次移动消耗相同时间、地点牌翻开→触发事件链小界面、
    //              事件链里插入行动牌 / 拖拽回应 / 奖励 3 选 1 / 结尾结算。
    // =========================================================================
    public interface IExplorationSystem : IGameSystem
    {
        /// <summary>从当前格下车，进入探险地图。返回 false 表示当前不可下车。</summary>
        bool EnterExpedition(HexCoord from);

        /// <summary>
        /// 移动到某个节点（内部应按"每次行动消耗相同时间"扣时间与资源）。
        /// ★ 首次到达非初始节点后**不要自己处理事件** —— 由探险系统调用 Services.Events.StartChain(nodeId)。
        ///   每个节点在本次探险中最多触发一次；初始节点和回访节点不触发事件。
        /// </summary>
        void MoveToNode(string nodeId);

        /// <summary>结束探险返回列车。</summary>
        void ExitExpedition();

        /// <summary>是否正在探险中。</summary>
        bool IsExploring { get; }
    }

    // =========================================================================
    //  ⑤ 手牌（Cards/）
    //  负责人职责：手牌在**三个场景**都能显示（作为物品栏）、
    //              拖拽/使用/丢弃、手感打磨；
    //              对外只暴露下面几个动作 + OnHandChanged，别人不碰表现层。
    // =========================================================================
    public interface IFacilitySystem : IGameSystem
    {
        WarehouseState Warehouse { get; }
        WorkbenchState Workbench { get; }
        StoveState Stove { get; }

        FacilityState Find(string facilityId);

        bool TryStore(string characterId, CardInstance card, out string reason);
        bool TryTake(string characterId, CardInstance card, out string reason);
        bool TryAddFuel(string characterId, CardInstance card, out string reason);
        bool TryTakeFuel(string characterId, CardInstance card, out string reason);
        void TickStove(float gameMinutes);
        void NotifyChanged(FacilityState state);

        event Action<FacilityState> Changed;
    }

    public interface IHandCardSystem : IGameSystem
    {
        string LastFailure { get; }
        /// <summary>角色当前手牌列表（直接持有，读取/移动都用它）。</summary>
        List<CardInstance> GetHandList(string characterId);

        /// <summary>手牌 + 临时行动牌的只读合并视图（给 HUD 显示用）。</summary>
        IReadOnlyList<CardInstance> GetHandWithTemporary(string characterId);

        /// <summary>角色当前背包列表。</summary>
        List<CardInstance> GetBackpackList(string characterId);

        /// <summary>角色当前临时行动牌列表。</summary>
        List<CardInstance> GetTemporaryList(string characterId);

        /// <summary>按图纸造一张实物并放进指定列表。</summary>
        CardInstance Create(CardData data, List<CardInstance> to, CardZone zone);

        /// <summary>把实物从一个列表移到另一个列表；from 可为 null（牌桌上的无列表牌）。</summary>
        bool Move(CardInstance card, List<CardInstance> from,
                  List<CardInstance> to, CardZone toZone);

        /// <summary>把牌移到 Pickable / Table；这两个分区由事件系统持有，没有目标列表。</summary>
        bool MoveToTable(CardInstance card, CardZone zone);

        /// <summary>从指定列表移除并删除实物。</summary>
        bool Discard(CardInstance card, List<CardInstance> from);

        /// <summary>装备：从角色手牌移入背包，并同步 Equipped。</summary>
        bool Equip(CardInstance card, string characterId);

        /// <summary>按图纸 id 打出指定角色的第一张可用手牌。</summary>
        bool TryPlay(string characterId, string cardId);

        /// <summary>按实物打出指定角色的手牌。</summary>
        bool TryPlayInstance(string characterId, CardInstance instance);

        /// <summary>这张实物是否在该角色的 Hand / Temporary / Pickable 中。</summary>
        bool IsInHand(string characterId, CardInstance instance);

        /// <summary>插入事件临时行动牌。</summary>
        void AddTemporary(string characterId, IReadOnlyList<CardData> datas);

        /// <summary>收回并删除事件临时行动牌。</summary>
        void RecycleTemporary(string characterId);

        /// <summary>在角色普通手牌内调整顺序。</summary>
        bool MoveInHand(string characterId, CardInstance card, int insertIndex);

        /// <summary>按 id 找角色手牌。</summary>
        CardInstance FindInHand(string characterId, string cardId);

        /// <summary>某个具体列表发生变化；UI 用它精确刷新。</summary>
        event Action<List<CardInstance>> CardsChanged;
    }

    // =========================================================================
    //  ★ 事件系统（Events/）—— 2026-09-17 新增，对应任务 **T10**
    //  为什么独立：策划定「事件是我们比较独立的一环」——事件牌**不算手牌**（策划书 7.1），
    //              放在 Cards 里会把手牌语义搞混，所以单拎一个子系统。
    //  负责人职责：事件牌池、事件链推进、玩家拖牌回应、奖励三选一、链尾结算。
    //  谁来调它：① 列车停车 → RequestStopActions（吊牌垂下）
    //            ② 外出探险走到节点 → StartChain
    //  它来调谁：用 Services.Hand 插入/回收临时行动牌；用 Services.UI 出弹窗与结算画面。
    // =========================================================================
    public interface IEventSystem : IGameSystem
    {
        /// <summary>乙·停车动作牌（不是事件牌）。</summary>
        IReadOnlyList<CardData> RequestStopActions(HexCoord hex);

        /// <summary>
        /// ★【摇事件】**唯一公开的摇取入口**：遍历全部剧情，按
        /// 权重 = 基础 × 区域 × 时段 × 天气 抽一份并发布。
        /// <para>不抢焦点（要触发就让玩家马上处理，进 <see cref="StartChain"/>）；</para>
        /// <para>摇不到（库空 / 全 0 权重 / 并发已满 / 取不到世界状态）返回 null，原因进日志。</para>
        /// </summary>
        /// <param name="sourceNodeId">来源标记（探险节点 / 停车点等），只记录不参与逻辑。</param>
        string RollEvent(string sourceNodeId = null);

        /// <summary>
        /// ⚠️【甲·行驶途中的突发事件】—— **薄封装**，只为兼容 <c>EventCardSlideInView</c> 的演示/测试。
        /// 真正的摇取已统一到 <see cref="RollEvent"/>；本方法 = 摇一份剧情 + 把入口卡交给
        /// <c>EventSystem.TravelEventPresenter</c>；没人登记就只摇不弹，并打一条日志。
        /// ★ 触发时机仍未定：调它之前先想清楚"什么时候该在路上摇事件"。
        /// </summary>
        CardData RollTravelEvent();

        /// <summary>
        /// ★【丙·探险节点事件】外出探险走到节点时调用：开一条事件链。返回链 id。
        /// </summary>
        /// <param name="sourceNodeId">
        /// **来源标记**（探险节点 id）—— 只记录，不参与任何逻辑。名字容易误解：
        /// 它不是"从事件图的哪个节点开始"，开哪条剧情由 <paramref name="storyId"/> 决定。
        /// </param>
        /// <param name="storyId">要跑的剧情 id；为空则按当前区域/地形自动挑一份。</param>
        string StartChain(string sourceNodeId, string storyId = null);

        /// <summary>当前链正在结算的事件牌（给 UI / 探险读）。</summary>
        CardData CurrentEvent { get; }

        /// <summary>
        /// 玩家拖牌回应：playedCards 是放到"箭头上方槽位"的牌**实物**（策划书 11）。
        /// 内部负责向手牌插入所需的临时行动牌、回应后收回多余的。
        /// </summary>
        /// <remarks>
        /// ⚠️ 这里传 **CardInstance 实物**而不是图纸 id：<c>CardInstance</c> 没有自己的 id
        /// （<c>GameState.cs</c> 里 <c>CardInstance.Id</c> 返回的就是 <c>Data.Id</c>），
        /// 一旦退化成字符串，同图纸的多张牌就再也分不出玩家放的是哪一张了。
        /// </remarks>
        /// <summary>指定回应角色；为空时使用当前操控角色。</summary>
        void RespondAs(string characterId, IReadOnlyList<CardInstance> playedCards);

        /// <summary>
        /// 领取奖励（三选一之后）。
        /// toCharacterId 为空 = 当前操控角色（迁移中；当前实现仍走全局手牌，待改为按角色发放）。
        /// </summary>
        void ClaimReward(string cardDataId, string toCharacterId = null);

        /// <summary>结束当前事件链并结算（策划书 11：加入结算画面）。</summary>
        void FinishChain();

        /// <summary>是否正在事件链中（期间通常要屏蔽移动与其他输入）。</summary>
        bool InChain { get; }

        event Action<string> ChainStarted;
        event Action<string> ChainFinished;
    }

    // =========================================================================
    //  ⑥ UI / UX（UI/）
    //  负责人：UI 同学（有独立组员负责，按 Figma 实现）。
    //  ★ 这里**只声明"别人需要 UI 做什么"**，具体实现全空着，我们不去猜他的做法。
    //    他如果觉得接口不够，让他在群里说，我们加。
    // =========================================================================
    public interface IUISystem : IGameSystem
    {
        /// <summary>请求切换场景（内部应转交 Services.Director 播转场）。</summary>
        void RequestSceneSwitch(GameSceneId target);

        /// <summary>显示结算画面。</summary>
        void ShowSettlement(string summaryId);

        /// <summary>
        /// 加载一个 UI 预制体到当前场景（HUD / 弹窗 / 结算画面…）。
        /// ★ 直接传**预制体引用**（在 Inspector 里拖），不要传名字 ——
        ///   名字字符串只有 Resources / Addressables 那套才认得，
        ///   而"拖引用"写的是 GUID，**打包后也一定在**。
        /// </summary>
        void LoadUIPrefab(GameObject prefab);

        /// <summary>停车/出发按钮被点击（策划书 11）。</summary>
        event Action StopOrDepartClicked;

        /// <summary>UI 层上的时间/天气/温度标需要刷新（策划书 11：三者是 UI 标，存在于 UI 层）。</summary>
        void RefreshWorldHud();

        // 其余（背包/装备区/手牌区/暂停菜单…）由 UI 同学自行在实现类里扩展，
        // 需要对外暴露时再往这里加方法。
    }

    // =========================================================================
    //  ⭐ 运镜 / 转场（Camera/）
    //  负责人职责：开场（列车长室 → 沙盘）、下车（牌桌转身 → 车门 → 暴风雪糊脸 → 探险地图）、
    //              日常场景切换的过场。**待分配。**
    // =========================================================================
    public interface ICameraDirector : IGameSystem
    {
        /// <summary>开场运镜：列车长室 → 主场景沙盘。</summary>
        void PlayIntro();

        /// <summary>
        /// 播放一次转场，结束时回调 onDone（由调用方决定何时切场景）。
        /// ★ `maskColor` = 这次盖什么颜色的遮罩（常规切换传 `Color.black`；intro 下车转场传 `Color.white`）。
        ///   颜色**由调用方给**，接口不替调用方决定。
        /// </summary>
        void PlayTransition(GameSceneId from, GameSceneId to, Color maskColor, Action onDone);

        /// <summary>
        /// ★ 请求切到某个场景：内部负责加载 Unity 场景、播转场、调 GameManager.SetScene 记账。
        /// 外部（按钮 / 剧情 / 调试）要切场景**只调这个** —— 别自己 LoadScene，也别自己改 State.CurrentScene。
        /// ★ `maskColor` = 盖什么颜色的遮罩（常规传 `Color.black`）。
        /// </summary>
        void RequestSwitch(GameSceneId target, Color maskColor);

        /// <summary>转场是否正在播放（期间应屏蔽输入）。</summary>
        bool IsTransitioning { get; }
    }
}

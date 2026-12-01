// =============================================================================
//  UISortingOrder.cs —— UI 各层的叠放顺序（唯一真相）
//  归属：Core（跨层常量）。放在这里是**故意的**：
//    UIManager / SceneFlowManager（Core）、HandCardHud（Cards）、
//    IntroCabinDisembarkButton（Intro）、EventUI（UI）都要用同一个数字，
//    放任何一层都会形成反向依赖，所以放到最底层的 Core。
//
//  ★ 2026-10-21 架构复盘：这些数字原来散在 5 个文件里，靠 [Tooltip] 写
//    "要比某某高"来维持顺序，迟早撞。现在集中在这里，改顺序只改一处。
//
//  规则：**数字越大越靠上**。同一 Canvas 内还可以用 sibling 顺序细调，
//  但跨 Canvas（每个 Canvas 各自排序）就只能靠这个值。
// =============================================================================
namespace Snowrail.Core
{
    public static class UISortingOrder
    {
        /// <summary>常规 UI 层（<c>[UILayer]</c> / InteriorUI）。<c>UIManager.LayerSortingOrder</c> 的默认值。</summary>
        public const int UILayer = 100;

        /// <summary>事件牌堆 + 小牌桌窗口（<c>EventUI.prefab</c>）。盖在常规 UI 上。</summary>
        public const int EventUI = 110;

        /// <summary>车厢设施窗口（<c>InteractWindowUI.prefab</c>）。</summary>
        public const int FacilityWindow = 115;

        /// <summary>
        /// 沙盘的岔口选路面板（<c>TrainControl.SwitchPanel</c> 的嵌套 Canvas）。
        /// <para>
        /// 故意压在事件牌堆（<see cref="EventUI"/>）之上：选路是一瞬间必须回应的选择，
        /// 玩家不该因为牌堆挡着而看不见，也不该为了看它去挪牌。
        /// 但必须低于 <see cref="DragLayer"/>——玩家正拖着的那张卡仍要在最上面。
        /// </para>
        /// </summary>
        public const int RouteChoice = 120;

        /// <summary>
        /// 拖拽中的手牌（<c>HandCardHud.DragLayer</c> 的嵌套 Canvas）。
        /// 必须高于 <see cref="EventUI"/>，否则拖着牌经过牌桌时会被面板盖住看不见。
        /// </summary>
        public const int DragLayer = 130;
        /// <summary>手牌地图、刊物阅读层，遮挡手牌与事件窗口。</summary>
        public const int CardReading = 160;

        /// <summary>开场小屋的「下车」按钮这类一次性覆盖层。</summary>
        public const int IntroOverlay = 200;

        /// <summary>场景转场黑幕，盖住一切。</summary>
        public const int FadeOverlay = 32767;
    }
}

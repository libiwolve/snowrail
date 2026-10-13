// =============================================================================
// EventSystemGameBoot.cs - T10 事件系统的**全局引导**（方案 B：挂在 GameManager 生命周期上）
//
// 【为什么有它】事件系统是全局概念（跨场景存活、Services.Events 常驻），所以它的初始化
//   不应该依赖"某个场景里刚好挂了 EventSystemBootstrap"—— 那种设计下，没挂的场景会**静默失效**
//   （Services.Events == null，所有调用打警告返回空，界面上什么都不发生）。
//   现在改为：进 Play 时由 GameManager 的 boot 回调用 Resources 里的全局默认牌库初始化。
//
// 【初始化入口只有一个】以前还有个"挂到场景里的 EventSystemBootstrap"，全局化之后已经**删掉**了。
//   事件系统全局只有一份，来源固定是 Assets/Resources/EventData/EventDeck.asset（+ EventCatalog）。
//   想手动拨弄事件系统，用顶部菜单 Snowrail → 事件系统调试（Events/Editor/EventSystemDebugMenu.cs）。
//
// 【为什么注册点做成 static】本类的 [RuntimeInitializeOnLoadMethod(BeforeSceneLoad)] 与
//   GameManager.AutoBoot 是**同一时机**，Unity 不保证谁先谁后。GameManager.AddBootCallback
//   是静态入口：Instance 还没建就先排队，已经建好就入队/立即执行 —— 两种顺序都正确。
//
// 【为什么不新增宿主 GameObject】方案 A（自己 AutoBoot 一个 DontDestroyOnLoad 的宿主）已被否决：
//   多一个全局单例就多一份生命周期要维护。跟着 GameManager 走，不另起炉灶。
//
// 【呼应已经删掉的 EventSystemBootstrap 里记的那三条历史教训】
//   ① 空壳顶替配置实例 → 本方案**不建任何 GameObject**，不存在空壳。
//   ② 跨场景互搏       → 全局只有 GameManager 一份 boot 回调，牌库只有一个来源，没有第二个来抢。
//   ③ 域重载静态残留   → GameManager.OnDestroy → shutdown 回调 → EventSystem.Reset() 兜底。
// =============================================================================
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Events
{
    /// <summary>
    /// 把事件系统的初始化 / 清理挂到 <see cref="GameManager"/> 的全局生命周期上。
    /// 任意场景点 Play 都有 <c>Services.Events</c>，不依赖任何场景挂载。
    /// </summary>
    public static class EventSystemGameBoot
    {
        /// <summary>
        /// 在 <see cref="RuntimeInitializeLoadType.BeforeSceneLoad"/> 阶段注册两个回调。
        /// ★ 用 <c>RuntimeInitializeOnLoadMethod</c> 而不是静态构造函数：C# 静态构造与
        ///   <see cref="EventSystem.Initialize"/> 之间可能形成重入。
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void HookIntoGameManager()
        {
            GameManager.AddBootCallback(EventSystem.InitializeFromResources);
            GameManager.AddShutdownCallback(EventSystem.Reset);
        }
    }
}

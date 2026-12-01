// =============================================================================
//  Services.cs —— 系统注册表（"拿接口"的唯一入口）
//  归属：Core（公共骨架）。
//  用法：想用别的子系统 → Services.Map / Services.Train / Services.Hand ...
//        ★ 绝对不要 new 别人的具体类、也不要用 FindObjectOfType 找别人的组件。
//  本文件刻意不依赖 UnityEngine。
// =============================================================================
using System;
using System.Collections.Generic;

namespace Snowrail.Core
{
    public static class Services
    {
        private static readonly Dictionary<Type, object> Registry = new Dictionary<Type, object>();

        /// <summary>由 GameManager 在系统注册时调用。一般组员不用管。</summary>
        public static void Register<T>(T impl) where T : class
        {
            if (impl == null) throw new ArgumentNullException(nameof(impl));
            Registry[typeof(T)] = impl;
        }

        public static void Unregister<T>() where T : class => Registry.Remove(typeof(T));

        public static T Get<T>() where T : class
        {
            return Registry.TryGetValue(typeof(T), out var v) ? (T)v : null;
        }

        public static bool TryGet<T>(out T impl) where T : class
        {
            if (Registry.TryGetValue(typeof(T), out var v)) { impl = (T)v; return true; }
            impl = null; return false;
        }

        public static void Clear() => Registry.Clear();

        // ---------------- 便利访问器（对应架构文档的分工表） ----------------
        public static ISurvivalSystem Survival => Get<ISurvivalSystem>();          // 行动消耗与来源修正
        public static IMapSystem Map => Get<IMapSystem>();                          // ① 主场景地图
        public static ITrainSystem Train => Get<ITrainSystem>();                    // ② 列车
        public static IInteriorSystem Interior => Get<IInteriorSystem>();           // ③ 横版剖面
        public static IExplorationSystem Exploration => Get<IExplorationSystem>();  // ④ 外出探险
        public static IHandCardSystem Hand => Get<IHandCardSystem>();              // ⑤ 手牌
        public static IFacilitySystem Facilities => Get<IFacilitySystem>();        // 车厢设施
        public static IEventSystem Events => Get<IEventSystem>();                  // ★ 事件（T10，独立一环）
        public static IUISystem UI => Get<IUISystem>();                            // ⑥ UI / UX
        public static ICameraDirector Director => Get<ICameraDirector>();          // ⭐ 运镜 / 转场

        // 说明：相机用 Director 而不是 Camera，避免与 UnityEngine.Camera 同名造成误读。
    }
}

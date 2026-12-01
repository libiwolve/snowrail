// =============================================================================
//  GameEvents.cs —— 事件总线（子系统之间、UI 与数据之间的解耦层）
//  归属：Core（公共骨架）。
//  用法：表现层 / UI 订阅（+=），持有写入权责的系统在改完状态后调用 Raise*。
//  规则：不要每帧轮询 GameState——订阅这里。
//  本文件刻意不依赖 UnityEngine。
// =============================================================================
using System;

namespace Snowrail.Core
{
    public static class GameEvents
    {
        // ---------------- 角色 ----------------
        /// <summary>某个角色的属性发生变化（生命/饱食/饥渴/体温…）。</summary>
        public static event Action<CharacterState> CharacterChanged;
        public static event Action<SurvivalSettlement> SurvivalSettled;
        /// <summary>有角色死亡（策划书 2.3：生命值或体温清零）。</summary>
        public static event Action<CharacterState> CharacterDied;

        // ---------------- 环境 ----------------
        /// <summary>世界状态整体变化（时间/天气/温度/区域）。</summary>
        public static event Action<WorldState> WorldChanged;
        /// <summary>时间推进（第几天, 当天小时数）。</summary>
        public static event Action<int, float> TimeAdvanced;
        /// <summary>自动推进开关变化（true = 自动 / false = 手动）。</summary>
        public static event Action<bool> AutoChanged;
        /// <summary>暂停开关变化（true = 暂停 / false = 恢复自动）。</summary>
        public static event Action<bool> TimePausedChanged;
        /// <summary>天气切换。</summary>
        public static event Action<WeatherType> WeatherChanged;

        // ---------------- 列车 ----------------
        public static event Action<TrainState> TrainChanged;
        /// <summary>★ 列车停稳在某一格。流程 A 的起点：地图系统据此判定地形与区域。</summary>
        public static event Action<HexCoord> TrainStopped;
        /// <summary>列车到达新的一格（未停稳，用于破雾与区域切换）。</summary>
        public static event Action<HexCoord> TrainEnteredHex;

        // ---------------- 资源 ----------------
        public static event Action<ResourceState> ResourcesChanged;

        // ---------------- 卡牌 ----------------
        /// <summary>某个卡牌分区发生变化（手牌/抽牌堆/弃牌堆/背包/临时区）。</summary>
        public static event Action<CardZone> CardsChanged;
        public static event Action<string, CardData> CardUsed;
        public static void RaiseCardUsed(string owner, CardData card) => CardUsed?.Invoke(owner, card);

        // ---------------- 场景 ----------------
        /// <summary>场景切换完成（from, to）。各子系统据此显示/隐藏、决定是否更新。</summary>
        public static event Action<GameSceneId, GameSceneId> SceneChanged;

        // ---------------- 进度 ----------------
        /// <summary>某格被探明（破雾用）。</summary>
        public static event Action<HexCoord> HexExplored;

        // =====================================================================
        //  Raise 方法：谁改了状态谁负责喊一声。
        //  约定：只有"持有该数据写入权责"的子系统才调用对应的 Raise。
        // =====================================================================

        public static void RaiseCharacterChanged(CharacterState c) { if (c != null) CharacterChanged?.Invoke(c); }
        public static void RaiseSurvivalSettled(SurvivalSettlement result) => SurvivalSettled?.Invoke(result);
        public static void RaiseCharacterDied(CharacterState c) { if (c != null) CharacterDied?.Invoke(c); }

        public static void RaiseWorldChanged(WorldState w) { if (w != null) WorldChanged?.Invoke(w); }
        public static void RaiseTimeAdvanced(int day, float hour) => TimeAdvanced?.Invoke(day, hour);
        public static void RaiseAutoChanged(bool isAuto) => AutoChanged?.Invoke(isAuto);
        public static void RaiseTimePausedChanged(bool paused) => TimePausedChanged?.Invoke(paused);
        public static void RaiseWeatherChanged(WeatherType w) => WeatherChanged?.Invoke(w);

        public static void RaiseTrainChanged(TrainState t) { if (t != null) TrainChanged?.Invoke(t); }
        public static void RaiseTrainStopped(HexCoord hex) => TrainStopped?.Invoke(hex);
        public static void RaiseTrainEnteredHex(HexCoord hex) => TrainEnteredHex?.Invoke(hex);

        public static void RaiseResourcesChanged(ResourceState r) { if (r != null) ResourcesChanged?.Invoke(r); }
        public static void RaiseCardsChanged(CardZone zone) => CardsChanged?.Invoke(zone);
        public static void RaiseSceneChanged(GameSceneId from, GameSceneId to) => SceneChanged?.Invoke(from, to);
        public static void RaiseHexExplored(HexCoord hex) => HexExplored?.Invoke(hex);

        /// <summary>切场景/重进 Play 时清空所有订阅，防止"6 个人各自 += 之后重载场景重复触发"。</summary>
        public static void ClearAll()
        {
            CharacterChanged = null; CharacterDied = null;
            SurvivalSettled = null;
            WorldChanged = null; TimeAdvanced = null; AutoChanged = null; TimePausedChanged = null; WeatherChanged = null;
            TrainChanged = null; TrainStopped = null; TrainEnteredHex = null;
            ResourcesChanged = null; CardsChanged = null;
            CardUsed = null;
            SceneChanged = null; HexExplored = null;
        }
    }
}

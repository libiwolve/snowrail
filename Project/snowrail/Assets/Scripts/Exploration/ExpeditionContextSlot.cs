using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Regions;

namespace Snowrail.Exploration
{
    /// <summary>
    /// 跨场景携带“这次在哪下车”的地图事实：地图场景写入 → 切到探险场景读取 → 离开时清空。
    /// 只保存数据对象，不保存 GameObject / Transform，切场景不会失效。
    /// </summary>
    public static class ExpeditionContextSlot
    {
        public static bool IsRoadside => HasContext && Station == null;
        public static ExpeditionAreaProfile ActiveProfile => Station != null ? Station.Profile :
            IsRoadside ? ExpeditionRoadsideProfile.Load() : null;
        public static ExpeditionStationMap Station { get; private set; }
        public static void SetStation(ExpeditionStationMap station, Vector3 landingWorld)
        {
            Set(station.Context, landingWorld, "opening-station");
            Station = station;
        }

        public static AtlasExplorationBundle Bundle { get; private set; }

        public static PcgExplorationContext Current =>
            Bundle != null ? Bundle.context : _legacyContext;

        private static PcgExplorationContext _legacyContext;

        public static Vector3 LandingWorld { get; private set; }
        public static string SourceNote { get; private set; }
        public static bool HasContext { get { return Current != null; } }

        public static void Set(AtlasExplorationBundle bundle, Vector3 landingWorld, string note = null)
        {
            Station = null;
            Bundle = bundle;
            _legacyContext = bundle != null ? bundle.context : null;
            LandingWorld = landingWorld;
            SourceNote = note;
        }

        /// <summary>兼容旧调用；不会保留 Bundle。</summary>
        public static void Set(PcgExplorationContext context, Vector3 landingWorld, string note = null)
        {
            Station = null;
            Bundle = null;
            _legacyContext = context;
            LandingWorld = landingWorld;
            SourceNote = note;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear()
        {
            Station = null;
            Bundle = null;
            _legacyContext = null;
            LandingWorld = Vector3.zero;
            SourceNote = null;
        }
    }
}

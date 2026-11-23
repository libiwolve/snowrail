using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Exploration
{
    /// <summary>
    /// 跨场景携带「这次在哪下车」的地图事实：地图场景写入 → 切到探险场景读取 → 离开时清空。
    /// 只保存数据对象，不保存 GameObject / Transform，切场景不会失效。
    /// </summary>
    public static class ExpeditionContextSlot
    {
        public static ExpeditionStationMap Station { get; private set; }
        public static void SetStation(ExpeditionStationMap station, Vector3 landingWorld)
        {
            Set(station.Context, landingWorld, "opening-station");
            Station = station;
        }

        public static PcgExplorationContext Current { get; private set; }
        public static Vector3 LandingWorld { get; private set; }
        public static string SourceNote { get; private set; }
        public static bool HasContext { get { return Current != null; } }

        public static void Set(PcgExplorationContext context, Vector3 landingWorld, string note = null)
        {
            Station = null;
            Current = context;
            LandingWorld = landingWorld;
            SourceNote = note;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear()
        {
            Station = null;
            Current = null;
            LandingWorld = Vector3.zero;
            SourceNote = null;
        }
    }
}

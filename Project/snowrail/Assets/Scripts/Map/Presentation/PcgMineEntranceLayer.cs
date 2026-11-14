using UnityEngine;
using Snowrail.Map.PCG;
namespace Snowrail.Map.Presentation
{
    public sealed class PcgMineEntranceLayer : MonoBehaviour
    {
        public PcgSiteAppearance appearance;
        public string revision;
        [Tooltip("资源证据仅指附近地表煤露头；没有地下矿体或可进入内部。")]
        public bool nearbySurfaceCoalOnly=true;
    }
}

using System;
using UnityEngine;

namespace Snowrail.Map.Presentation
{
    [Serializable]
    public sealed class PcgLandmarkRequest
    {
        public string id;
        public bool enabled=true;
        public GameObject prefab;
        [Tooltip("可选的固定遗址外观与占地。指定时使用它的位置和模型，生成前仍检查共同地表、铁路、水面及现有树林。")]
        public Snowrail.Map.PCG.PcgSiteAppearance fixedAppearance;
        [Range(0,1)] public float routeFraction;
        public bool leftSide;
        [Min(1)] public float preferredOffset=18;
    }

    /// <summary>Optional visual landmarks; no station, event or settlement ownership is generated.</summary>
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/荒野稀疏地标")]
    public sealed class PcgLandmarkProfile : ScriptableObject
    {
        public bool enabled=true;
        [Min(1)] public float routeSearchRadius=120;
        [Min(1)] public float maximumOffset=42;
        [Min(0)] public float minimumRailClearance=6;
        [Min(1)] public float minimumRouteSeparation=450;
        [Min(0)] public float maximumGroundRelief=.45f;
        [Min(0)] public float treeMargin=1;
        public PcgLandmarkRequest[] landmarks=new PcgLandmarkRequest[0];

        public void Validate()
        {
            if(routeSearchRadius<=0 || maximumOffset<=minimumRailClearance || minimumRailClearance<0 ||
                minimumRouteSeparation<=0 || maximumGroundRelief<0 || treeMargin<0 || landmarks==null)
                throw new InvalidOperationException("荒野地标配置缺失或无效。");
            var ids=new System.Collections.Generic.HashSet<string>();
            foreach(var entry in landmarks)
                if(entry==null || string.IsNullOrWhiteSpace(entry.id) || !ids.Add(entry.id) ||
                    (entry.enabled && (entry.fixedAppearance ? !entry.fixedAppearance.prefab || entry.fixedAppearance.reservedCells==null || entry.fixedAppearance.reservedCells.Length==0 :
                        !entry.prefab || entry.routeFraction<=0 || entry.routeFraction>=1 || entry.preferredOffset<=0)))
                    throw new InvalidOperationException("地标需要唯一ID、预制体和有效的沿线位置。");
        }
    }
}

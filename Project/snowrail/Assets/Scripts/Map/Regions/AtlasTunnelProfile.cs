using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/短山口铁路隧道")]
    public sealed class AtlasTunnelProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        [Min(1)] public int maximumCount=1;
        [Min(4)] public float halfLength=9;
        [Min(12)] public float rampLength=30;
        [Min(2)] public float lowering=3.2f;
        [Min(0)] public float minimumElevation=18;
        [Range(.04f,.25f)] public float maximumGrade=.20f;
        [Tooltip("旧线路已超过目标坡度时，允许沿用该局部坡度上限，但不能因隧道继续变陡。")]
        public bool preserveExistingGradeLimit=true;
        [Range(3,20)] public float maximumHorizontalBend=15;
        [Range(1,2)] public float halfWidth=1.4f;
        [Min(1.5f)] public float clearance=2.2f;
        [Min(.2f)] public float minimumCover=.4f;
        [Min(3)] public float shoulderWidth=5;
        public Material rock,snow,lining,portal;
        public void Validate(){
            if(!enabledLayer)return;
            if(maximumCount!=1||halfLength<4||rampLength<12||lowering<2||maximumGrade<=0||maximumGrade>.25f||halfWidth<1||clearance<1.5f||minimumCover<.2f||shoulderWidth<=halfWidth+1||!rock||!snow||!lining||!portal)
                throw new InvalidOperationException("短隧道配置不完整；当前阶段仅支持一处同区短隧道。");
        }
    }
    [Serializable] public sealed class AtlasTunnelCap
    {
        public int cellId;public Vector3 center;public float surface,floor,underside;public Vector3[] outline;
    }
    [Serializable] public sealed class AtlasRailTunnel
    {
        public string id,edgeId;public int regionIndex,lineIndex;public Vector3[] path;
        public float halfWidth,clearance,wallSpring;public AtlasTunnelCap[] caps;
        public Vector3 start,end;public int[] footprint;
    }
}

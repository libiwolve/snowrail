using System;
using System.Linq;
using System.Globalization;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/工业支线选址请求")]
    public sealed class PcgIndustrialSpurPlan : ScriptableObject
    {
        public PcgSiteAppearance destination;
        [Tooltip("终点相对聚落的位置。Y从共同地表取样。")]
        public Vector2 terminalOffset;
        [Tooltip("末端沿地图XZ平面的驶入方向。") ]
        public Vector2 terminalHeading = Vector2.left;
        [Tooltip("场外终点由可见路基支撑的抬高量，不修改地形；需与接坡及短桥相容。")]
        [Range(0,3)] public float terminalFill=.8f;
        [Tooltip("依次尝试的真实主线弧长；不是直线距离。")]
        public float[] junctionArcs=new[]{2220f,2260f,2300f,2340f};
        public string terrainRevision;
        public string ContentFingerprint
        {
            get
            {
                Validate();var c=CultureInfo.InvariantCulture;
                string F(float v)=>v.ToString("R",c);
                string text=terrainRevision+"|"+destination.centerCell+"|"+F(destination.position.x)+"|"+F(destination.position.z)+"|"+
                    F(terminalOffset.x)+"|"+F(terminalOffset.y)+"|"+F(terminalFill)+"|"+F(terminalHeading.x)+"|"+F(terminalHeading.y)+"|"+string.Join(",",junctionArcs.Select(F));
                return PcgPlaceSource.Hash(System.Text.Encoding.UTF8.GetBytes(text));
            }
        }
        public void Validate()
        {
            if(!destination||!destination.prefab||destination.rotation!=Vector3.zero||string.IsNullOrWhiteSpace(terrainRevision)||
                !float.IsFinite(terminalHeading.x)||!float.IsFinite(terminalHeading.y)||terminalHeading.sqrMagnitude<.001f||!float.IsFinite(terminalOffset.x)||!float.IsFinite(terminalOffset.y)||!float.IsFinite(terminalFill)||terminalFill<0||terminalFill>3||junctionArcs==null||junctionArcs.Length==0||junctionArcs.Any(a=>!float.IsFinite(a)||a<=0))
                throw new InvalidOperationException("工业支线需要已落位目的地、场外终点和有效岔位。");
        }
    }
}

using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/战后污染与取水")]
    public sealed class AtlasFalloutProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        [Tooltip("沉降发生时的风向（世界 X/Z），不是当前天气。")] public Vector2 depositionDirection=new Vector2(-.48f,-.88f);
        [Min(1)] public float downwindReach=40,crosswindRadius=16;
        [Range(0,24)] public int downstreamSteps=6;
        [Tooltip("受污染时不能作为补给的资源种类；保留地质与生态潜力。")] public string[] sensitiveResources={"fish","game","lichen"};
        public Material warningPaint;
        [Tooltip("在已有封闭取水口显示手摇泵、阀轮和封闭卡扣，不改变取水状态。")]
        public bool detailedIntake=true;
        public void Validate(){
            if(enabledLayer&&(!warningPaint||depositionDirection.sqrMagnitude<.001f||downwindReach<1||crosswindRadius<1||downstreamSteps<0||downstreamSteps>24||
                sensitiveResources==null||Array.Exists(sensitiveResources,string.IsNullOrWhiteSpace)))throw new InvalidOperationException("核污染配置的风向、范围、材质或资源种类无效");
        }
    }
    [Serializable] public sealed class AtlasFalloutZone
    {
        public string sourceId;public Vector3 origin;public Vector2 wind;
        public float coreRadius,reach,width;public int[] waterCells;
        public bool InPlume(Vector3 p){
            var v=new Vector2(p.x-origin.x,p.z-origin.z);
            if(v.sqrMagnitude<=coreRadius*coreRadius)return true;
            float along=Vector2.Dot(v,wind),across=v.x*wind.y-v.y*wind.x;
            return along>=0&&along*along/(reach*reach)+across*across/(width*width)<=1;
        }
        public bool InCore(Vector3 p)=>new Vector2(p.x-origin.x,p.z-origin.z).sqrMagnitude<=coreRadius*coreRadius;
        public bool Fouled(int source)=>source>=0&&Array.BinarySearch(waterCells,source)>=0;
    }
    [Serializable] public sealed class AtlasFallout
    {
        public AtlasFalloutZone[] zones;public int sensitiveMask;
        public AtlasSupplyClosure[] closures;
    }
    [Serializable] public sealed class AtlasSupplyClosure
    {
        public string siteId,sourceId;public int intake;public bool siteRestricted,waterUnsafe;
        public bool hasMarker;public int markerRegion;public Vector3 marker;public float yaw;
    }
}

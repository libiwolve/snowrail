using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/聚落旧损边缘")]
    public sealed class AtlasSettlementEdgeProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        [Tooltip("少量残迹留在已有聚落占地内；上限不是必须放满。")]
        public int cityCount=5,townCount=3,villageCount=3,dwellingCount=1;
        [Min(.2f)] public float footprintRadius=.9f;
        [Min(0)] public float buildingGap=.45f;
        [Min(0)] public float railClearance=3.2f;
        public GameObject[] fragments;
        [Header("干地入镇口，留在原聚落范围内")]
        public bool showEntrances;
        public GameObject[] entranceMarkers=Array.Empty<GameObject>();
        public int Count(string scale)=>scale=="City"?cityCount:scale=="Town"?townCount:scale=="Village"?villageCount:dwellingCount;
        public void Validate(){
            if(!enabledLayer)return;
            if(fragments==null||fragments.Length==0||cityCount<0||townCount<0||villageCount<0||dwellingCount<0||footprintRadius<.2f||buildingGap<0||railClearance<2.8f)
                throw new InvalidOperationException("聚落旧损边缘配置不完整。");
            foreach(var fragment in fragments)if(!fragment)throw new InvalidOperationException("聚落旧损模型缺失。");
            if(showEntrances){
                if(entranceMarkers==null||entranceMarkers.Length==0)throw new InvalidOperationException("入镇口缺少旧标记模型。");
                foreach(var marker in entranceMarkers)if(!marker)throw new InvalidOperationException("入镇口模型引用缺失。");
            }
        }
    }
    [Serializable] public sealed class AtlasSettlementEdge
    {
        public string id,siteId;
        public int regionIndex,variant;
        public bool entrance;
        public Vector3 position;
        public float yaw;
        public int[] footprint;
    }
}

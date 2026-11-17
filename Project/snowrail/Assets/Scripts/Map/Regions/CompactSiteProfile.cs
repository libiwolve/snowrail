using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [Serializable]
    public sealed class CompactSiteModule
    {
        public GameObject prefab;
        public Vector3 offset;
        public float yaw;
        [Min(.01f)] public float scale = 1;
    }

    [CreateAssetMenu(menuName="Snowrail/地区远征/聚落微缩组合")]
    public sealed class CompactSiteProfile : ScriptableObject
    {
        public string identity;
        [Min(1)] public float radius = 6;
        public CompactSiteModule[] modules = Array.Empty<CompactSiteModule>();
        public void Validate()
        {
            if(string.IsNullOrEmpty(identity)||radius<1||modules.Length==0)
                throw new InvalidOperationException("微缩聚落缺少身份、占地或模型："+name);
            foreach(var m in modules) if(!m.prefab||m.scale<=0)
                throw new InvalidOperationException("微缩聚落模型缺失："+name);
        }
    }

}

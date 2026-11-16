using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [Serializable] public sealed class AtlasBuildingWearEntry
    {
        public GameObject source;
        public GameObject[] variants;
    }
    [CreateAssetMenu(menuName="Snowrail/地区远征/建筑封窗配方")]
    public sealed class AtlasBuildingWearProfile:ScriptableObject
    {
        [Tooltip("编辑器生成独立外观Prefab；修改参数后使用生成工具更新，不运行时推算人口。")]
        public int seed=20261115;
        [Range(0,1)] public float warmFraction=.12f;
        [Range(0,1)] public float boardedFraction=.3f;
        [Min(.001f)] public float boardDepth=.025f;
        public Material darkGlass,warmGlass,boards;
        public string[] windowNames={"亮窗","楼梯间窄窗"};
        public AtlasBuildingWearEntry[] entries;
        public void Validate(){
            if(!darkGlass||!warmGlass||!boards||warmFraction<0||boardedFraction<0||warmFraction+boardedFraction>1||boardDepth<=0||windowNames==null||windowNames.Length==0||entries==null||entries.Length==0)
                throw new InvalidOperationException("建筑封窗配方不完整。");
            foreach(var entry in entries){if(!entry.source||entry.variants==null||entry.variants.Length!=2)throw new InvalidOperationException("缺少两份建筑外观变体。");
                foreach(var variant in entry.variants)if(!variant)throw new InvalidOperationException("封窗配方尚未生成独立Prefab。");}
        }
    }
}

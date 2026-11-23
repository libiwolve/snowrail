using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/小屋封窗配方")]
    public sealed class AtlasCottageWearProfile:ScriptableObject
    {
        [Tooltip("仅供编辑器生成独立外观，不作为入住或供给数据。")]
        public AtlasBuildingWearEntry[] entries;
        public Vector2 windowPaletteUV=new Vector2(.6875f,.3125f);
        [Range(.001f,.05f)] public float uvTolerance=.01f;
        [Min(0)] public int warmWindows=1;
        [Range(0,1)] public float boardedFraction=.5f;
        [Min(.001f)] public float plankDepth=.025f;
        public Material darkGlass,boards;
        public void Validate(){
            if(entries==null||entries.Length==0||!darkGlass||!boards||uvTolerance<=0||warmWindows<0||boardedFraction<0||boardedFraction>1||plankDepth<=0)
                throw new InvalidOperationException("小屋封窗配方缺少来源、材质或有效参数。");
            foreach(var e in entries)if(!e.source||e.variants==null||e.variants.Length!=2||!e.variants[0]||!e.variants[1])
                throw new InvalidOperationException("小屋封窗配方未完成两类外观接线。");
        }
    }
}

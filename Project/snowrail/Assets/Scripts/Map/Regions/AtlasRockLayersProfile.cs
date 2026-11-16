using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/裸露岩壁层次")]
    public sealed class AtlasRockLayersProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        public Material darkLayer,lightLayer;
        [Range(.8f,3)] public float minimumFace=1.25f;
        [Range(1,4)] public float spacing=2.4f;
        [Range(.08f,.4f)] public float thickness=.22f;
        [Range(0,1)] public float continuity=.7f;
        [Range(0,1)] public float waviness=.35f;
        public void Validate(){if(enabledLayer&&(!darkLayer||!lightLayer||minimumFace<.8f||minimumFace>3||spacing<1||spacing>4||
            thickness<.08f||thickness>.4f||continuity<0||continuity>1||waviness<0||waviness>1))throw new InvalidOperationException("裸露岩壁层次配置无效。");}
    }
}

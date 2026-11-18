using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/低河岸冬季枯草")]
    public sealed class AtlasBankGrassProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        [Tooltip("只在这些自然群落的干地岸格显示，不改变资源或群落。")] public int[] biomes={4,5,6,7,8,9};
        [Range(0,1)] public float minimumMoisture=.45f,maximumSlope=.35f,density=.65f;
        [Range(.1f,1)] public float maximumBankRise=.65f;
        [Min(4)] public float patchLength=16;
        [Range(.3f,1.2f)] public float height=.8f;
        public Material dryGrass;
        public void Validate(int biomeCount){
            if(enabledLayer&&(!dryGrass||biomes==null||biomes.Length==0||Array.Exists(biomes,b=>b<0||b>=biomeCount)||
                minimumMoisture<0||minimumMoisture>1||maximumSlope<0||maximumSlope>1||density<0||density>1||
                maximumBankRise<.1f||maximumBankRise>1||patchLength<4||height<.3f||height>1.2f))
                throw new InvalidOperationException("低河岸枯草缺少材质或自然范围无效。");
        }
    }
}

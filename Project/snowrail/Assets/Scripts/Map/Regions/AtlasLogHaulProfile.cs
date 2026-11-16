using System;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/木场到站口的雪橇印")]
    public sealed class AtlasLogHaulProfile : ScriptableObject
    {
        public bool enabledLayer=true;
        public GameObject[] timberYards;
        public Material compressedSnow,runnerSnow;
        [Range(8,24)] public float maximumLength=18;
        [Range(.1f,.7f)] public float maximumRise=.45f;
        [Range(.32f,.65f)] public float halfWidth=.5f;
        public void Validate(){
            if(enabledLayer&&(timberYards==null||timberYards.Length==0||Array.Exists(timberYards,g=>!g)||
                !compressedSnow||!runnerSnow||maximumLength<8||maximumLength>24||
                maximumRise<.1f||maximumRise>.7f||halfWidth<.32f||halfWidth>.65f))
                throw new InvalidOperationException("木场雪橇印缺少源模板、雪材质或有效长度/高差。");
        }
    }
}

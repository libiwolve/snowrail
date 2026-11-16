using System;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/作业场到站口的雪橇印")]
    public sealed class AtlasLogHaulProfile : ScriptableObject
    {
        public bool enabledLayer=true;
        public string settlementScale="Town",livelihood="forestry";
        public string label="木场至站旁雪橇印";
        [InspectorName("生产场地源模型")]
        public GameObject[] timberYards;
        public Material compressedSnow,runnerSnow;
        [Range(8,24)] public float maximumLength=18;
        [Range(.1f,.7f)] public float maximumRise=.45f;
        [Range(.32f,.65f)] public float halfWidth=.5f;
        public bool stationSteps;
        [Range(.65f,1.3f)] public float maximumLoadingRise=.65f;
        public void Validate(){
            if(enabledLayer&&(string.IsNullOrWhiteSpace(settlementScale)||string.IsNullOrWhiteSpace(livelihood)||string.IsNullOrWhiteSpace(label)||
                timberYards==null||timberYards.Length==0||Array.Exists(timberYards,g=>!g)||
                !compressedSnow||!runnerSnow||maximumLength<8||maximumLength>24||
                maximumRise<.1f||maximumRise>.7f||halfWidth<.32f||halfWidth>.65f||
                maximumLoadingRise<.65f||maximumLoadingRise>1.3f||!stationSteps&&maximumLoadingRise>.65f))
                throw new InvalidOperationException("作业场雪橇印缺少聚落类型、源模板、雪材质或有效长度/高差。");
        }
    }
}

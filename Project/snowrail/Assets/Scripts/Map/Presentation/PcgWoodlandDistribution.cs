using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Presentation
{
    // An optional visual study on the existing ecological input, not a replacement water or biome map.
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/成片雪林分布")]
    public sealed class PcgWoodlandDistribution : ScriptableObject
    {
        [Min(10)] public float forestWaterReachCells = 42;
        [Min(5)] public float standWidthMetres = 100;
        [Range(0,1)] public float groveStart = .38f, groveCore = .67f;
        [Range(0,1)] public float shoreFloor = .5f;
        [Tooltip("可选的独立长期降水林层，与已有林取较大权重后统一撒树；不受河距衰减。")]
        public PcgPrecipitationWoodland precipitation;
        [System.Serializable] public sealed class Grove
        {
            public string name;
            public Vector2 centre;
            public Vector2 radii = new Vector2(25,20);
            [Range(0,1)] public float weight = .82f;
        }
        [Tooltip("可选的美术林团。中心与半径以地图米数计；仍服从群落、坡度、河岸和站轨净空。")]
        public Grove[] groves = new Grove[0];
        public float Weight(MapCell cell)
        {
            if(cell.HasWater) return 0;
            float d=cell.WaterDist;
            // Widen only the forest-specific near-water component of the archived field.
            // Moisture itself is left alone (wetland and thermal-spring rules also read it).
            float extension=1.1f*(1/(1+d/forestWaterReachCells)-1/(1+d/10f));
            float x=cell.X/standWidthMetres,z=cell.Z/standWidthMetres;
            float n=.72f*Mathf.PerlinNoise(17.4f+x,41.9f+z)+.28f*Mathf.PerlinNoise(6.1f+x*2.7f,30.2f+z*2.7f);
            float grove=Mathf.SmoothStep(0,1,Mathf.InverseLerp(groveStart,groveCore,n));
            float result=Mathf.Clamp01((cell.Forest+extension)*Mathf.Lerp(shoreFloor,1.22f,grove));
            if(precipitation)result=Mathf.Max(result,precipitation.Weight(cell));
            foreach(var stand in groves){
                if(stand==null||stand.radii.x<=0||stand.radii.y<=0)continue;
                var delta=new Vector2((cell.X-stand.centre.x)/stand.radii.x,(cell.Z-stand.centre.y)/stand.radii.y);
                float edge=delta.magnitude+(Mathf.PerlinNoise(cell.X*.065f+13,cell.Z*.065f+7)-.5f)*.38f;
                float coverage=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.38f,1f,edge));
                result=Mathf.Max(result,coverage*stand.weight);
            }
            return result;
        }
    }
}

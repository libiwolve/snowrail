using UnityEngine;
using Snowrail.Map.PCG;
namespace Snowrail.Map.Presentation
{
    public static class PcgBiomeColor
    {
        public static Color Ground(Color basis,MapCell cell,PcgBiomeSettings biomes){
            var rule=biomes?biomes.RuleOf(cell.Biome):null;
            if(rule==null||cell.HasWater||rule.groundMix<=0)return basis;
            float Luma(Color c)=>.299f*c.r+.587f*c.g+.114f*c.b;
            float gain=Mathf.Clamp(Luma(basis)/Mathf.Max(1f/255,Luma(rule.groundColor)),.7f,1.15f);
            Color target=rule.groundColor*gain;
            float amount=Mathf.Clamp01(rule.groundNoise);
            if(amount>0){
                float n=MapUtils.GroundNoise(cell.X,cell.Z);
                target*=1+(n-.5f)*.1f*amount;
                target=Color.Lerp(target,rule.groundWarm*gain,Mathf.Clamp01((n-.40f)*2.4f)*amount);
            }
            var result=Color.Lerp(basis,target,Mathf.Clamp01(rule.groundMix));result.a=1;return result;
        }
    }
}

using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Presentation
{
    /// <summary>Saved exterior marker connecting the visible well to the place's natural resource.</summary>
    public sealed class PcgGeothermalWellExterior : MonoBehaviour
    {
        public PcgLocalGeothermalSource source;
        public PcgSteamSettings steam;
        public string sourceFingerprint;
        void Awake()
        {
            if(!source||!steam||!steam.steamMaterial||sourceFingerprint!=source.ContentFingerprint||
                !float.IsFinite(steam.steamLife)||steam.steamLife<=0||!float.IsFinite(steam.steamRate)||steam.steamRate<=0||
                !float.IsFinite(steam.steamSize)||steam.steamSize<=0||!float.IsFinite(steam.steamRise)||steam.steamRise<=0)
            {
                Debug.LogError("地热井外观与来源不符，请更新该地点的地热井外观。",this);
                gameObject.SetActive(false);
                return;
            }
            foreach(var ps in GetComponentsInChildren<ParticleSystem>())
            {
                var main=ps.main;main.startLifetime=steam.steamLife;main.startSpeed=steam.steamRise;
                main.startSize=new ParticleSystem.MinMaxCurve(steam.steamSize*.55f,steam.steamSize);
                main.maxParticles=Mathf.Max(40,Mathf.CeilToInt(steam.steamRate*steam.steamLife*2));
                var emission=ps.emission;emission.rateOverTime=steam.steamRate;
                var shape=ps.shape;shape.radius=steam.steamRadius;
                ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=steam.steamMaterial;
            }
        }
    }
}

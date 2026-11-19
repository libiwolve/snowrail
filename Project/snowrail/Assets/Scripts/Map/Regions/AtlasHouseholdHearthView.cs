using System;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    public static class AtlasHouseholdHearthView
    {
        public static void Build(RegionAtlasProfile profile,AtlasSite site,Transform yard){
            if(!site.inhabitedHousehold)return;
            var cfg=profile.wildHouseholds;
            if(!cfg)throw new InvalidOperationException("有人住户缺少生活表现配置。");
            cfg.ValidateHearth();if(!cfg.showHearthSmoke)return;
            int count=0;
            foreach(var module in profile.Modules(site)){
                var outlet=cfg.hearthOutlets.FirstOrDefault(o=>o.prefab==module.prefab);if(outlet==null)continue;
                var go=new GameObject("住户炉烟");go.SetActive(false);go.transform.SetParent(yard,false);
                go.transform.localPosition=module.offset+Quaternion.Euler(0,module.yaw,0)*(outlet.localPosition*module.scale);
                var ps=go.AddComponent<ParticleSystem>();ps.useAutoRandomSeed=false;ps.randomSeed=(uint)(site.natureCell+1+count++);
                var main=ps.main;main.loop=true;main.prewarm=true;main.duration=cfg.smokeLifetime;
                main.startLifetime=cfg.smokeLifetime;main.startSpeed=0;main.startSize=cfg.smokeSize;
                main.maxParticles=Mathf.CeilToInt(cfg.smokeRate*cfg.smokeLifetime)+3;
                var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=.035f;
                var emission=ps.emission;emission.rateOverTime=cfg.smokeRate;
                var drift=ps.velocityOverLifetime;drift.enabled=true;drift.space=ParticleSystemSimulationSpace.World;
                drift.x=cfg.smokeDrift.x;drift.y=cfg.smokeDrift.y;drift.z=cfg.smokeDrift.z;
                var fade=ps.colorOverLifetime;fade.enabled=true;var gradient=new Gradient();
                gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{
                    new GradientAlphaKey(0,0),new GradientAlphaKey(cfg.smokeOpacity,.15f),new GradientAlphaKey(cfg.smokeOpacity*.6f,.6f),new GradientAlphaKey(0,1)});
                fade.color=gradient;var size=ps.sizeOverLifetime;size.enabled=true;
                size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.6f,1,2.4f));
                go.GetComponent<ParticleSystemRenderer>().sharedMaterial=cfg.hearthSmoke;go.SetActive(true);
            }
            if(count==0)throw new InvalidOperationException("有人住户没有已配置的小屋烟口："+site.id);
        }
    }
}

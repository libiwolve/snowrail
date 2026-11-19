using UnityEngine;
using System.Collections.Generic;
using System.Linq;

namespace Snowrail.Map.Regions
{
    public static class AtlasSpringView
    {
        public static Vector3[] Outlets(RegionAtlasPlan plan,AtlasSpringProfile profile,AtlasSpring spring){
            int width=plan.regionColumns*plan.cellColumns;var chosen=new List<Vector3>();
            var wet=spring.waterCells.Select(id=>plan.CellPosition(spring.regionIndex,id%width%plan.cellColumns,id/width%plan.cellRows,spring.position.y+.15f)).ToList();
            // Farthest-point distribution over actual warm cells. Stable ties preserve save/reload appearance.
            while(wet.Count>0&&chosen.Count<profile.maximumPlumes){
                var next=chosen.Count==0?wet.OrderBy(p=>(p-spring.position).sqrMagnitude).First():wet.OrderByDescending(p=>chosen.Min(q=>(p-q).sqrMagnitude)).First();
                if(chosen.Count>0&&chosen.Min(q=>(q-next).sqrMagnitude)<profile.plumeSpacing*profile.plumeSpacing)break;
                chosen.Add(next);wet.Remove(next);
            }return chosen.ToArray();
        }
        public static void Build(RegionAtlasPlan plan,AtlasSpringProfile profile,int region,Transform parent){
            foreach(var s in plan.springs){
                if(s.regionIndex!=region)continue;
                var root=new GameObject("温泉泉气 ["+s.id+"]").transform;root.SetParent(parent,false);
                int i=0;foreach(var p in Outlets(plan,profile,s)){
                    var go=new GameObject("大温泉 · 泉气 "+i);go.SetActive(false);go.transform.SetParent(root,false);go.transform.position=p;
                    var ps=go.AddComponent<ParticleSystem>();ps.useAutoRandomSeed=false;ps.randomSeed=(uint)(s.sourceCell+1+i++);
                    var main=ps.main;main.loop=true;main.prewarm=true;main.duration=6;main.startLifetime=new ParticleSystem.MinMaxCurve(profile.steamLifetime.x,profile.steamLifetime.y);
                    main.startSpeed=0;main.startSize3D=true;
                    main.startSizeX=new ParticleSystem.MinMaxCurve(profile.steamSize.x,profile.steamSize.y);
                    main.startSizeY=new ParticleSystem.MinMaxCurve(profile.steamSize.x*.65f,profile.steamSize.y*.85f);main.startSizeZ=main.startSizeX;
                    main.maxParticles=Mathf.CeilToInt(profile.steamRate*profile.steamLifetime.y)+4;main.startRotation=new ParticleSystem.MinMaxCurve(-.6f,.6f);
                    var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=.4f;
                    var emission=ps.emission;emission.rateOverTime=profile.steamRate;
                    var velocity=ps.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;
                    velocity.x=profile.steamDrift.x;velocity.y=profile.steamDrift.y;velocity.z=profile.steamDrift.z;
                    var fade=ps.colorOverLifetime;fade.enabled=true;var g=new Gradient();
                    g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{
                        new GradientAlphaKey(0,0),new GradientAlphaKey(profile.steamOpacity,.23f),new GradientAlphaKey(profile.steamOpacity*.65f,.66f),new GradientAlphaKey(0,1)});
                    fade.color=g;var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.55f,1,1.9f));
                    go.GetComponent<ParticleSystemRenderer>().sharedMaterial=profile.vapour;go.SetActive(true);
                }
            }
        }
    }
}

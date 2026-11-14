using UnityEngine;

namespace Snowrail.Map.Regions
{
    public static class AtlasSpringView
    {
        public static void Build(RegionAtlasPlan plan,AtlasSpringProfile profile,int region,Transform root){
            foreach(var s in plan.springs){
                if(s.regionIndex!=region)continue;
                // Three distinct outlets on the saved open-water footprint.
                var picks=new[]{s.centerCell,s.waterCells[s.waterCells.Length/4],s.waterCells[3*s.waterCells.Length/4]};
                int i=0;foreach(int cell in picks){
                    int width=plan.regionColumns*plan.cellColumns;
                    var p=plan.CellPosition(region,cell%width%plan.cellColumns,cell/width%plan.cellRows,s.position.y+.15f);
                    var go=new GameObject("大温泉 · 泉气 "+i);go.SetActive(false);go.transform.SetParent(root,false);go.transform.position=p;
                    var ps=go.AddComponent<ParticleSystem>();ps.useAutoRandomSeed=false;ps.randomSeed=(uint)(s.sourceCell+1+i++);
                    var main=ps.main;main.loop=true;main.prewarm=true;main.duration=6;main.startLifetime=new ParticleSystem.MinMaxCurve(3.5f,5.3f);
                    main.startSpeed=0;main.startSize=new ParticleSystem.MinMaxCurve(1.7f,3f);main.maxParticles=45;main.startRotation=new ParticleSystem.MinMaxCurve(-1f,1f);
                    var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=.6f;
                    var emission=ps.emission;emission.rateOverTime=3.6f;
                    var velocity=ps.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;
                    velocity.x=.32f;velocity.y=.73f;velocity.z=.11f;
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

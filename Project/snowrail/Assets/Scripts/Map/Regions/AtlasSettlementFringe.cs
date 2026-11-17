using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    // Terrain and vegetation share this mask; the settlement's semantic footprint stays intact.
    internal sealed class AtlasSettlementFringe
    {
        sealed class Margin {public AtlasSite site;public Vector2 towardStation;public Bounds[] supports;public float phase;}
        readonly List<Margin> margins=new List<Margin>();
        readonly RegionAtlasPlan plan;readonly AtlasSettlementFringeSettings cfg;
        public AtlasSettlementFringe(RegionAtlasPlan plan,RegionAtlasProfile profile){
            this.plan=plan;cfg=plan.settlementFringe;
            foreach(var s in plan.sites){
                if(s.scale!="Town"&&s.scale!="City"&&(!cfg.includeSmallSettlements||(s.scale!="Village"&&s.scale!="Dwelling")))continue;
                var bounds=profile.Modules(s).Select(AtlasSettlementEdges.ModuleBounds).ToList();
                foreach(var e in plan.settlementEdges)if(e.siteId==s.id)bounds.Add(new Bounds(e.position-s.position,Vector3.one*profile.settlementEdges.footprintRadius*2));
                foreach(var t in plan.turnouts)bounds.Add(new Bounds(t.position-s.position,Vector3.one*3));
                var direction=s.railPosition-s.position;
                margins.Add(new Margin{site=s,towardStation=new Vector2(direction.x,direction.z).normalized,supports=bounds.ToArray(),phase=RegionExpeditionGenerator.Random01(plan.seed,s.natureCell,0,621)*Mathf.PI*2});
            }
        }
        public float Weight(Vector3 p,float rail,bool forTree=false){
            if(rail<4*plan.hexRadius)return 0;
            foreach(var m in margins){
                var d=new Vector2(p.x-m.site.position.x,p.z-m.site.position.z);float distance=d.magnitude;
                if(distance<=m.site.radius*.5f||distance>=m.site.radius+5)continue;
                float forward=Vector2.Dot(d,m.towardStation);
                float side=Mathf.Abs(d.x*m.towardStation.y-d.y*m.towardStation.x);
                // Keep the full station-facing opening, not merely the rail centerline.
                float station=forward>0?Fade(side-2.5f,2.5f):1;
                float lobe=.5f+.5f*Mathf.Cos(Mathf.Atan2(d.y,d.x)*3+m.phase);
                float start=m.site.radius+1-cfg.inwardReach*(.25f+.75f*lobe);
                float w=Fade(distance-start,2)*Fade(m.site.radius+5-distance,3)*station;
                foreach(var b in m.supports){
                    float dx=Mathf.Max(0,Mathf.Abs(d.x-b.center.x)-b.extents.x);
                    float dz=Mathf.Max(0,Mathf.Abs(d.y-b.center.z)-b.extents.z);
                    w*=Fade(Mathf.Sqrt(dx*dx+dz*dz)-cfg.supportGap-(forTree?1.2f:0),plan.hexRadius);
                    if(w<=0)break;
                }
                return w;
            }
            return 0;
        }
        public float Grade(Vector3 p,float rail,float natural,float current){
            if(cfg.maximumRelief<=0)return current;
            float delta=natural-current;return current+Weight(p,rail)*cfg.maximumRelief*delta/(cfg.maximumRelief+Mathf.Abs(delta));
        }
        public float TreeFactor(Vector3 p,float rail)=>cfg.treeDensity*Weight(p,rail,true);
        static float Fade(float x,float width)=>Mathf.SmoothStep(0,1,x/width);
    }
}

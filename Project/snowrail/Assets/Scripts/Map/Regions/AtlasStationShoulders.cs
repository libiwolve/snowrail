using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    // Blend the station-facing apron back to its actual hillside. All footprints use plan space.
    internal sealed class AtlasStationShoulders
    {
        sealed class Margin
        {
            public AtlasSite site;
            public Vector2 forward;
            public float stationDistance;
            public Bounds[] foundations;
        }
        readonly List<Margin> margins=new List<Margin>();
        readonly float relief,hex;
        public AtlasStationShoulders(RegionAtlasPlan plan,RegionAtlasProfile profile){
            relief=plan.stationShoulderRelief;hex=plan.hexRadius;
            foreach(var s in plan.sites){
                if(s.scale!="City"&&s.scale!="Town")continue;
                var axis=new Vector2(s.railPosition.x-s.position.x,s.railPosition.z-s.position.z);
                if(axis.magnitude<hex)continue;
                var supports=profile.Template(s.scale,s.livelihood,s.natureCell).modules.Select(AtlasSettlementEdges.ModuleBounds).ToList();
                foreach(var edge in plan.settlementEdges)if(edge.siteId==s.id){
                    var extent=profile.settlementEdges.footprintRadius;
                    supports.Add(new Bounds(edge.position-s.position,new Vector3(2*extent,0,2*extent)));
                }
                margins.Add(new Margin{site=s,forward=axis.normalized,stationDistance=axis.magnitude,foundations=supports.ToArray()});
            }
        }
        public float Grade(Vector3 p,float rail,float natural,float graded){
            if(rail<=3.5f*hex)return graded;
            foreach(var m in margins){
                var s=m.site;var local=new Vector2(p.x-s.position.x,p.z-s.position.z);
                float along=Vector2.Dot(local,m.forward),sideways=local.x*m.forward.y-local.y*m.forward.x,across=Mathf.Abs(sideways);
                float outer=m.stationDistance-2*hex;
                if(along<=s.radius*.45f||along>=outer||across>=s.radius+6*hex)continue;
                float w=Fade(along-s.radius*.45f,4*hex)*Fade(outer-along,4*hex)*
                    Fade(s.radius+6*hex-across,4*hex)*Fade(rail-3.5f*hex,3*hex);
                // Keep the way out from town open; taper each flank from a separate small oval
                // instead of capping the original hillside at one height across the entire apron.
                float offset=sideways<0?-.73f:.86f;
                float dxFlank=(sideways-offset*s.radius)/(.53f*s.radius);
                float dzFlank=(along-s.radius*(sideways<0?.9f:1.12f))/(.63f*s.radius);
                w*=Fade(1-dxFlank*dxFlank-dzFlank*dzFlank,1);
                foreach(var b in m.foundations){
                    float dx=Mathf.Max(0,Mathf.Abs(local.x-b.center.x)-b.extents.x);
                    float dz=Mathf.Max(0,Mathf.Abs(local.y-b.center.z)-b.extents.z);
                    w*=Fade(Mathf.Sqrt(dx*dx+dz*dz)-hex,2*hex);
                    if(w<=0)break;
                }
                float delta=natural-graded;
                return graded+w*relief*delta/(relief+Mathf.Abs(delta));
            }
            return graded;
        }
        static float Fade(float distance,float width)=>Mathf.SmoothStep(0,1,distance/width);
    }
}

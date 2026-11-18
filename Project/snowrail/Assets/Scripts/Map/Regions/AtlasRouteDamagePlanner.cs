using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasRouteDamagePlanner
    {
        // Explain existing closures; never create an extra closure or move a stop.
        public static AtlasRouteDamage[] Select(RegionAtlasPlan plan)
        {
            var result=new List<AtlasRouteDamage>();
            for(int index=0;index<plan.legs.Length;index++)for(int choice=0;choice<3;choice++){
                var leg=plan.legs[index];float arc=leg.BreakArc(choice);if(arc<=0)continue;
                var center=AtlasRailGeometry.At(leg.Branch(choice),arc);
                if(!plan.Coordinates(center,out int region,out int col,out int row))throw new InvalidOperationException("断轨中心越出地区。");
                var impact=(plan.impacts??Array.Empty<AtlasImpact>()).FirstOrDefault(i=>choice==2&&i.legIndex==index&&AtlasTracePlanner.Horizontal(i.position,center)<i.radius+leg.gapLength*.5f);
                var tangent=AtlasRailGeometry.At(leg.Branch(choice),arc+1)-AtlasRailGeometry.At(leg.Branch(choice),arc-1);tangent.y=0;
                var footprint=new List<int>();int span=Mathf.CeilToInt(leg.gapLength/plan.hexRadius)+2;
                for(int dr=-span;dr<=span;dr++)for(int dc=-span;dc<=span;dc++){
                    var p=plan.CellPosition(region,col+dc,row+dr,0);
                    if(AtlasTracePlanner.Horizontal(p,center)>=leg.gapLength*.5f||!plan.Coordinates(p,out int ri,out int c,out int r))continue;
                    footprint.Add(Global(plan,ri,c,r));
                }
                result.Add(new AtlasRouteDamage{id="route-damage-"+leg.id+"-"+choice,kind=impact!=null?AtlasRouteDamageKind.MilitaryBlast:AtlasRouteDamageKind.EmbankmentFailure,
                    relatedImpactId=impact?.id??"",legIndex=index,choice=choice,regionIndex=region,natureCell=plan.nature.At(center).id,
                    centerCell=Global(plan,region,col,row),position=center,stopPosition=leg.DriveLine(choice).Last(),
                    yaw=Quaternion.LookRotation(tangent).eulerAngles.y,radius=leg.gapLength*.5f,footprint=footprint.Distinct().OrderBy(i=>i).ToArray()});
            }
            return result.ToArray();
        }
        static int Global(RegionAtlasPlan p,int region,int col,int row)=>(p.regions[region].z*p.cellRows+row)*p.regionColumns*p.cellColumns+p.regions[region].x*p.cellColumns+col;
        public static AtlasRouteDamage Find(RegionAtlasPlan p,int leg,int choice)=>(p.routeDamage??Array.Empty<AtlasRouteDamage>()).FirstOrDefault(d=>d.legIndex==leg&&d.choice==choice);
    }
}

using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor.SceneManagement;
using Snowrail.Map.Regions;

namespace Snowrail.ArtTools.Regions
{
    public static class StationHeadingCheck
    {
        internal static System.Collections.Generic.List<string> Validate(RegionAtlasPlan plan,float reversalAngle){
            var notes=new System.Collections.Generic.List<string>();
            foreach(var leg in plan.legs){
                foreach(int choice in new[]{0,1}){
                    var line=leg.Branch(choice);var id=choice==0?leg.northSiteId:leg.southSiteId;var station=plan.sites.Single(s=>s.id==id);
                    int index=Enumerable.Range(0,line.Length).OrderBy(i=>(line[i]-station.railPosition).sqrMagnitude).First();
                    if(index==0||index==line.Length-1||Vector3.Distance(line[index],station.railPosition)>.01f)throw new InvalidDataException("路线未穿过原站口："+id);
                    float angle=Turn(line[index]-line[index-1],line[index+1]-line[index]);
                    if(angle>=reversalAngle)throw new InvalidDataException("通过站口仍有转折："+id+" "+angle);

                    for(int i=1;i<line.Length;i++)if(!AtlasTransportPlanner.ClearsSettlements(plan,line[i-1],line[i]))throw new InvalidDataException("线路侵入聚落");
                    notes.Add(leg.id+" choice="+choice+" station="+id+" turn="+angle+" length="+RegionAtlasPlan.Length(line));
                }

                if(leg.connector.Length>1){CheckJoin(leg.departure,leg.connector,reversalAngle);CheckJoin(leg.connector,plan.legs[leg.order+1].approach,reversalAngle);}
            }
            return notes;
        }
        static float Turn(Vector3 a,Vector3 b){a.y=b.y=0;return Vector3.Angle(a,b);}
        static void CheckJoin(Vector3[] a,Vector3[] b,float limit){
            if(Vector3.Distance(a[a.Length-1],b[0])>.001f||Turn(a[a.Length-1]-a[a.Length-2],b[1]-b[0])>=limit)
                throw new InvalidDataException("线路接头方向不连续");
        }
    }
}

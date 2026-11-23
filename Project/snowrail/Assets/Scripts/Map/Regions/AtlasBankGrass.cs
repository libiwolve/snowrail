using System;
using System.Linq;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    // Decorative overwintered blades on moist low dry banks; no harvest or ice permission.
    public static class AtlasBankGrass
    {
        public const string Name="低河岸冬季枯草";
        public static bool At(RegionAtlasPlan plan,RegionAtlasProfile p,AtlasRegionData data,RegionAtlasField field,RegionCell c){
            var s=p.bankGrass;
            if(!s||!s.enabledLayer||Array.IndexOf(s.biomes,c.biome)<0||c.water||c.tree||c.sanctuaryRoad||c.sanctuaryRidge||
               !string.IsNullOrEmpty(c.siteId)||!string.IsNullOrEmpty(c.traceId)||!string.IsNullOrEmpty(c.reportId)||
               !string.IsNullOrEmpty(c.springId)||!string.IsNullOrEmpty(c.impactId)||!string.IsNullOrEmpty(c.sanctuaryId)||!string.IsNullOrEmpty(c.routeDamageId))return false;
            var n=plan.nature.cells[c.natureCell];if(n.moisture<s.minimumMoisture||n.slope>s.maximumSlope)return false;
            var reg=plan.regions[data.index];int x=reg.x*plan.cellColumns+c.column,z=reg.z*plan.cellRows+c.row;
            if(RegionExpeditionGenerator.Random01(plan.seed,x,z,2441)>s.density)return false;
            var pos=plan.CellPosition(data.index,c.column,c.row,c.height);
            if(Mathf.PerlinNoise(pos.x/s.patchLength+plan.seed%997+17,pos.z/s.patchLength+plan.seed%1009+83)<.42f)return false;
            bool lowBank=false;
            for(int k=0;k<6;k++){
                float a=k*Mathf.PI/3;var q=pos+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*plan.hexRadius*Mathf.Sqrt(3);
                if(!plan.Coordinates(q,out int ri,out int col,out int row))continue;
                var near=ri==data.index?data.cells[row*plan.cellColumns+col]:field.Sample(ri,col,row);
                float rise=c.height-near.height;
                if(near.water&&near.river&&rise>=0&&rise<=s.maximumBankRise)lowBank=true;
            }
            if(!lowBank||field.RailDistance(pos)<4.3f||plan.InRailGap(pos)||!AtlasLateTraceSpace.Available(plan,pos,.85f))return false;
            if(plan.sites.Any(t=>AtlasTracePlanner.Horizontal(t.position,pos)<t.radius+2)||plan.traces.Any(t=>AtlasTracePlanner.Horizontal(t.position,pos)<t.radius+2))return false;
            return AtlasSceneryView.At(plan,p,data,field,c)==AtlasAccent.None&&!AtlasTundraScrub.At(plan,p,data,field,c);
        }
        public static GameObject Build(RegionAtlasPlan plan,RegionAtlasProfile p,AtlasRegionData data,RegionAtlasField field,Transform parent){
            GameObject result=null;var task=BuildIncremental(plan,p,data,field,parent,root=>result=root);
            while(task.MoveNext()){}return result;
        }
        public static System.Collections.IEnumerator BuildIncremental(RegionAtlasPlan plan,RegionAtlasProfile p,AtlasRegionData data,RegionAtlasField field,Transform parent,Action<GameObject> completed=null){
            if(!p.bankGrass||!p.bankGrass.enabledLayer){completed?.Invoke(null);yield break;}
            var timer=System.Diagnostics.Stopwatch.StartNew();int scanned=0;
            var blades=new AtlasMesh();var seeds=new AtlasMesh();int count=0;
            foreach(var c in data.cells){
                if((scanned++&31)==0&&timer.Elapsed.TotalMilliseconds>=3){yield return null;timer.Restart();}
                if(!At(plan,p,data,field,c))continue;count++;
                var center=plan.CellPosition(data.index,c.column,c.row,c.height);var reg=plan.regions[data.index];
                int x=reg.x*plan.cellColumns+c.column,z=reg.z*plan.cellRows+c.row;
                float u=RegionExpeditionGenerator.Random01(plan.seed,x,z,2442),v=RegionExpeditionGenerator.Random01(plan.seed,x,z,2443);
                for(int k=0;k<8;k++){
                    float angle=(k*2.39996f+v*6.28f);var outward=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));
                    var across=Vector3.Cross(Vector3.up,outward)*(.025f+.013f*(k%3))*plan.hexRadius;
                    float height=p.bankGrass.height*(.55f+.45f*Mathf.Repeat(u+k*.37f,1))*plan.hexRadius;
                    var foot=center+outward*(.08f+.045f*(k%3))*plan.hexRadius-Vector3.up*.02f;
                    var knee=foot+Vector3.up*height*.68f+outward*.13f*plan.hexRadius;
                    var tip=foot+Vector3.up*height+outward*(.30f+.10f*u)*plan.hexRadius;
                    blades.Quad(foot-across,knee-across*.7f,knee+across*.7f,foot+across);
                    blades.Quad(foot+across,knee+across*.7f,knee-across*.7f,foot-across);
                    blades.Triangle(knee-across*.7f,tip,knee+across*.7f);blades.Triangle(knee+across*.7f,tip,knee-across*.7f);
                    if(k%3==0){var along=(tip-knee).normalized;
                        seeds.Box(tip-along*.055f*plan.hexRadius,new Vector3(.045f,.12f,.04f)*plan.hexRadius,Quaternion.FromToRotation(Vector3.up,along));}
                }
            }
            if(count==0){completed?.Invoke(null);yield break;}
            var root=new GameObject(Name);root.transform.SetParent(parent,false);
            yield return null;
            blades.Build("折弯枯草叶",root.transform,p.bankGrass.dryGrass);yield return null;
            seeds.Build("零星残穗",root.transform,p.landscape.timber);completed?.Invoke(root);
        }
    }
}

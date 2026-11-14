using System;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    // Decorative rock debris on already-classified scree; no new geological or resource facts.
    public static class AtlasScreeView
    {
        public static bool At(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasRegionData data,RegionAtlasField field,RegionCell cell){
            var cfg=profile.scenery;
            if(!cfg.screePatches||Array.IndexOf(cfg.screeBiomes,cell.biome)<0||cell.water||cell.tree||cell.sanctuaryRoad||cell.sanctuaryRidge||
                !string.IsNullOrEmpty(cell.siteId)||!string.IsNullOrEmpty(cell.traceId)||!string.IsNullOrEmpty(cell.reportId)||
                !string.IsNullOrEmpty(cell.impactId)||!string.IsNullOrEmpty(cell.sanctuaryId)||!string.IsNullOrEmpty(cell.routeDamageId))return false;
            var region=plan.regions[data.index];int x=region.x*plan.cellColumns+cell.column,z=region.z*plan.cellRows+cell.row;
            if(RegionExpeditionGenerator.Random01(plan.seed,x,z,1701)>=cfg.screeDensity)return false;
            var p=plan.CellPosition(data.index,cell.column,cell.row,cell.height);
            if(Mathf.PerlinNoise(p.x/cfg.screePatchLength+plan.seed%997+91,p.z/cfg.screePatchLength+plan.seed%1009+47)<cfg.screeThreshold)return false;
            if(plan.InRailGap(p)||field.RailDistance(p)<3.8f||AtlasGlacierView.At(plan,profile,data,field,cell))return false;
            foreach(var pole in plan.linePoles)
                if(pole.regionIndex==data.index&&(new Vector2(p.x-pole.foot.x,p.z-pole.foot.z).sqrMagnitude<plan.hexRadius*plan.hexRadius*2))return false;
            return true;
        }
        public static void Build(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasRegionData data,RegionAtlasField field,Transform root){
            var rock=new AtlasMesh();var snow=new AtlasMesh();
            foreach(var cell in data.cells){
                if(!At(plan,profile,data,field,cell))continue;
                var p=plan.CellPosition(data.index,cell.column,cell.row,cell.height);var source=plan.nature.cells[cell.natureCell];
                var direction=source.downstream>=0?plan.nature.cells[source.downstream].position-source.position:Vector3.forward;direction.y=0;
                float yaw=direction.sqrMagnitude>.001f?Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg:0;
                var region=plan.regions[data.index];int x=region.x*plan.cellColumns+cell.column,z=region.z*plan.cellRows+cell.row;
                float draw=RegionExpeditionGenerator.Random01(plan.seed,x,z,1702);
                float size=RegionExpeditionGenerator.Random01(plan.seed,x,z,1703);
                float turn=RegionExpeditionGenerator.Random01(plan.seed,x,z,1704);
                var rotation=Quaternion.Euler(0,Mathf.Round(yaw/60)*60+Mathf.Floor(turn*3)*60,0);
                float r=plan.hexRadius,scale=Mathf.Lerp(.65f,1,size);
                if(draw<.34f){
                    // A broad, low plate with a partly buried toe.
                    Shard(rock,snow,p+rotation*new Vector3(-.06f*r,0,.05f*r),rotation,.70f*r*scale,.42f*r*scale,(.12f+.13f*size)*r,true);
                    Shard(rock,snow,p+rotation*new Vector3(.30f*r,0,-.42f*r),rotation,.21f*r,.13f*r,.07f*r,false);
                }else if(draw<.68f){
                    // Two split plates, with a visible strip of snow between them.
                    Shard(rock,snow,p+rotation*new Vector3(-.27f*r,0,.08f*r),rotation,.34f*r*scale,.48f*r*scale,(.17f+.19f*size)*r,true);
                    Shard(rock,snow,p+rotation*new Vector3(.34f*r,0,-.13f*r),rotation,.24f*r,.30f*r,.13f*r,true);
                }else{
                    // Smaller debris, spread irregularly rather than a repeated central boulder.
                    Shard(rock,snow,p+rotation*new Vector3(.12f*r,0,.29f*r),rotation,.36f*r*scale,.25f*r*scale,(.11f+.14f*size)*r,true);
                    Shard(rock,snow,p+rotation*new Vector3(.29f*r,0,-.35f*r),rotation,.24f*r,.16f*r,.10f*r,false);
                    if(size>.35f)Shard(rock,snow,p+rotation*new Vector3(-.40f*r,0,-.24f*r),rotation,.19f*r,.13f*r,.07f*r,false);
                }
            }
            rock.Build("碎石坡岩屑",root,profile.scenery.exposedRock);
            snow.Build("碎石坡残雪",root,profile.landscape.snow);
        }
        static void Shard(AtlasMesh rock,AtlasMesh snow,Vector3 p,Quaternion rotation,float rx,float rz,float height,bool capped){
            var top=p+Vector3.up*height;
            for(int k=0;k<6;k++){
                Vector3 V(int i){float a=(30+i*60)*Mathf.Deg2Rad;return rotation*new Vector3(Mathf.Cos(a)*rx,0,Mathf.Sin(a)*rz);}
                var a=V(k);var b=V(k+1);var ta=top+a*.58f;var tb=top+b*.58f;
                rock.Quad(p+a,ta,tb,p+b);rock.Triangle(top,tb,ta);
                // A small upper cap leaves the broken side faces exposed.
                if(capped)snow.Triangle(top+Vector3.up*.006f,top+b*.61f+Vector3.up*.006f,top+a*.61f+Vector3.up*.006f);
            }
        }
    }
}

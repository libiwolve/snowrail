using UnityEngine;
using System.Collections.Generic;
namespace Snowrail.Map.Regions
{
    // Exposes existing melt-source facts, without creating water, resources or a new traversability rule.
    public static class AtlasGlacierView
    {
        public static bool At(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasRegionData data,RegionAtlasField field,RegionCell cell){
            var cfg=profile.glacier;if(!cfg||!cfg.enabledLayer)return false;
            if(cell.water||cell.tree||cell.ice<2||cell.sanctuaryRoad||cell.sanctuaryRidge||!string.IsNullOrEmpty(cell.siteId)||!string.IsNullOrEmpty(cell.traceId)||
                !string.IsNullOrEmpty(cell.reportId)||!string.IsNullOrEmpty(cell.impactId)||!string.IsNullOrEmpty(cell.sanctuaryId)||!string.IsNullOrEmpty(cell.routeDamageId))return false;
            var source=plan.nature.cells[cell.natureCell];
            if(source.glacierCover<cfg.minimumCover||source.glacierMelt<=0||source.lake||source.river||source.downstream<0)return false;
            var p=plan.CellPosition(data.index,cell.column,cell.row,cell.height);
            var d=Downhill(plan,source);var delta=p-source.position;delta.y=0;
            // A connected shoulder patch inside its real coarse source cell, offset toward drainage.
            if((delta-d*plan.nature.radius*.16f).magnitude>plan.nature.radius*cfg.patchRadius)return false;
            if(field.RailDistance(p)<4||plan.InRailGap(p))return false;
            foreach(var t in plan.turnouts)if(AtlasTracePlanner.Horizontal(t.position,p)<2.5f)return false;
            return true;
        }
        public static void Build(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasRegionData data,RegionAtlasField field,Transform root){
            var task=BuildIncremental(plan,profile,data,field,root);while(task.MoveNext()){}
        }
        public static System.Collections.IEnumerator BuildIncremental(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasRegionData data,RegionAtlasField field,Transform root){
            if(!profile.glacier||!profile.glacier.enabledLayer)yield break;
            var timer=System.Diagnostics.Stopwatch.StartNew();int scanned=0;
            var ice=new AtlasMesh();var face=new AtlasMesh();var snow=new AtlasMesh();var cracks=new AtlasMesh();
            foreach(var cell in data.cells){
                if((scanned++&31)==0&&timer.Elapsed.TotalMilliseconds>=3){yield return null;timer.Restart();}
                if(!At(plan,profile,data,field,cell))continue;
                var p=plan.CellPosition(data.index,cell.column,cell.row,cell.height);float r=plan.hexRadius;
                var source=plan.nature.cells[cell.natureCell];var down=Downhill(plan,source);
                Vector3 Corner(int k){float a=(30+k*60)*Mathf.Deg2Rad;return new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*r;}
                for(int k=0;k<6;k++){
                    var a=Corner(k);var b=Corner(k+1);var top=p+Vector3.up*.018f;
                    ice.Triangle(top,top+b*.98f,top+a*.98f);
                    var neighbor=p+(a+b).normalized*Mathf.Sqrt(3)*r;
                    if(plan.Coordinates(neighbor,out int ri,out int col,out int row)){
                        var n=ri==data.index?data.cells[row*plan.cellColumns+col]:field.Sample(ri,col,row);
                        float depth=Mathf.Min(profile.glacier.iceBandDepth,cell.height-n.height);
                        if(depth>.06f){
                            // Follow an existing exposed hex cliff; never cover a higher neighbour or add a cliff.
                            var outward=(a+b).normalized*.008f;var aa=top+a+outward;var bb=top+b+outward;
                            face.Quad(aa,bb,bb-Vector3.up*depth,aa-Vector3.up*depth);
                        }
                    }
                }
                var region=plan.regions[data.index];int x=region.x*plan.cellColumns+cell.column,z=region.z*plan.cellRows+cell.row;
                float u=RegionExpeditionGenerator.Random01(plan.seed,x,z,651);
                // Snow touches the uphill hex edges, exposing a downslope band rather than six-sided dots.
                float snowLine=r*(.05f+.35f*u);
                if(profile.glacier.sharedSnowShoulder){
                    var offset=p-source.position;offset.y=0;var across=Vector3.Cross(Vector3.up,down);
                    snowLine=plan.nature.radius*profile.glacier.shoulderOffset-Vector3.Dot(offset,down)
                        +Mathf.Sin(Vector3.Dot(offset,across)/plan.nature.radius*2.2f+source.id*.19f)*plan.nature.radius*profile.glacier.shoulderWave;
                }
                var cover=new List<Vector3>();
                for(int k=0;k<6;k++){
                    var a=Corner(k)*.99f;var b=Corner(k+1)*.99f;
                    float da=Vector3.Dot(a,down)-snowLine,db=Vector3.Dot(b,down)-snowLine;
                    if(da<=0)cover.Add(a);
                    if((da<=0)!=(db<=0))cover.Add(Vector3.Lerp(a,b,da/(da-db)));
                }
                var snowBase=p+Vector3.up*.035f;
                for(int k=1;k+1<cover.Count;k++)snow.Triangle(snowBase+cover[0],snowBase+cover[k+1],snowBase+cover[k]);
                if(u<profile.glacier.crackChance){
                    var side=Vector3.Cross(Vector3.up,down);var start=p+down*r*.42f-side*r*.49f+Vector3.up*.027f;
                    var mid=p+down*r*.29f+Vector3.up*.027f;var end=p+down*r*.46f+side*r*.48f+Vector3.up*.027f;
                    Seam(cracks,start,mid,r*.025f);Seam(cracks,mid,end,r*.025f);
                }
            }
            ice.Build("冰川来源 · 露冰面",root,profile.glacier.surface);yield return null;
            face.Build("冰川来源 · 断面冰层",root,profile.glacier.edge);yield return null;
            snow.Build("冰川来源 · 残留雪被",root,profile.landscape.snow);yield return null;
            cracks.Build("冰川来源 · 短冰纹",root,profile.glacier.crack);
        }
        static Vector3 Downhill(RegionAtlasPlan plan,AtlasNaturalCell c){var d=plan.nature.cells[c.downstream].position-c.position;d.y=0;return d.sqrMagnitude>.001f?d.normalized:Vector3.forward;}
        static void Seam(AtlasMesh m,Vector3 a,Vector3 b,float w){var side=Vector3.Cross(Vector3.up,(b-a).normalized)*w*.5f;m.Quad(a+side,a-side,b-side,b+side);}
    }
}

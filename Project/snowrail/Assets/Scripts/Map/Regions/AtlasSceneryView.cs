using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public enum AtlasAccent { None, LakeIce, RiverGravel, RidgeStone }
    public static class AtlasSceneryView
    {
        public static AtlasAccent At(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasRegionData data,RegionAtlasField field,RegionCell cell){
            var s=profile.scenery;
            if(!s.showAccents||cell.tree||cell.sanctuaryRoad||cell.sanctuaryRidge||!string.IsNullOrEmpty(cell.siteId)||!string.IsNullOrEmpty(cell.traceId)||
                !string.IsNullOrEmpty(cell.reportId)||!string.IsNullOrEmpty(cell.impactId)||!string.IsNullOrEmpty(cell.sanctuaryId)||!string.IsNullOrEmpty(cell.routeDamageId))return AtlasAccent.None;
            var region=plan.regions[data.index];int x=region.x*plan.cellColumns+cell.column,z=region.z*plan.cellRows+cell.row;
            float draw=RegionExpeditionGenerator.Random01(plan.seed,x,z,407);
            var source=plan.nature.cells[cell.natureCell];
            if(cell.water&&(!cell.frozen||cell.river||!source.lake||draw>=s.lakeChance))return AtlasAccent.None;
            if(!cell.water&&draw>=Mathf.Max(s.bankChance,s.ridgeChance))return AtlasAccent.None;
            var p=plan.CellPosition(data.index,cell.column,cell.row,cell.height);
            if(field.RailDistance(p)<3.8f||plan.InRailGap(p))return AtlasAccent.None;
            if(cell.water)return AtlasIceFishView.At(plan,data.index,cell.column,cell.row)==null?AtlasAccent.LakeIce:AtlasAccent.None;
            if(draw<s.bankChance){
                // Inspect six actual fine neighbours, including the cell across a region seam.
                for(int k=0;k<6;k++){
                    float ang=k*60*Mathf.Deg2Rad;
                    var q=p+new Vector3(Mathf.Cos(ang),0,Mathf.Sin(ang))*plan.hexRadius*Mathf.Sqrt(3);
                    if(!plan.Coordinates(q,out int ri,out int c,out int r))continue;
                    var next=ri==data.index?data.cells[r*plan.cellColumns+c]:field.Sample(ri,c,r);
                    if(next.water&&next.river&&Mathf.Abs(next.height-cell.height)<=plan.hexRadius*1.2f)return AtlasAccent.RiverGravel;
                }
            }
            if(draw>=s.ridgeChance||source.slope<s.ridgeSlope)return AtlasAccent.None;
            if(s.ridgeClusters&&(Mathf.PerlinNoise(p.x/s.ridgeClusterSize+plan.seed%997+53,p.z/s.ridgeClusterSize+79)<s.ridgeClusterThreshold||
                AtlasGlacierView.At(plan,profile,data,field,cell)))return AtlasAccent.None;
            return AtlasAccent.RidgeStone;
        }
        public static void Build(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasRegionData data,RegionAtlasField field,Transform root){
            var task=BuildIncremental(plan,profile,data,field,root);while(task.MoveNext()){}
        }
        public static System.Collections.IEnumerator BuildIncremental(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasRegionData data,RegionAtlasField field,Transform root){
            if(!profile.scenery.showAccents||plan.regions[data.index].landscapeFacts==null)yield break;
            var timer=System.Diagnostics.Stopwatch.StartNew();int scanned=0;
            var ice=new AtlasMesh();var gravel=new AtlasMesh();var crags=new AtlasMesh();var snow=new AtlasMesh();
            foreach(var cell in data.cells){
                if((scanned++&31)==0&&timer.Elapsed.TotalMilliseconds>=3){yield return null;timer.Restart();}
                var kind=At(plan,profile,data,field,cell);if(kind==AtlasAccent.None)continue;
                var p=plan.CellPosition(data.index,cell.column,cell.row,cell.height);var region=plan.regions[data.index];
                int x=region.x*plan.cellColumns+cell.column,z=region.z*plan.cellRows+cell.row;
                float u=RegionExpeditionGenerator.Random01(plan.seed,x,z,408);
                var rotation=Quaternion.Euler(0,60*Mathf.Floor(6*u),0);float r=plan.hexRadius;
                // Shapes remain within the inscribed circle of their supporting hex.
                if(kind==AtlasAccent.LakeIce){
                    for(int i=0;i<3;i++){
                        var a=p+rotation*new Vector3((i-1)*.32f,.014f,(i%2)*.08f)*r;
                        Lens(ice,a,rotation,r*.23f,r*.105f,r*(.18f+i*.045f),.36f);
                    }
                }else if(kind==AtlasAccent.RiverGravel){
                    for(int i=0;i<4;i++){
                        var a=p+rotation*new Vector3((i%2-.5f)*.48f,0,(i/2-.5f)*.45f)*r;
                        Lens(gravel,a,rotation,r*(.19f+.04f*i),r*.16f,r*(.13f+.025f*i),.67f);
                    }
                }else{
                    var art=profile.scenery.ridgeRockArt;
                    if(art&&art.enabledLayer){
                        var source=plan.nature.cells[cell.natureCell];
                        var direction=source.downstream>=0?plan.nature.cells[source.downstream].position-source.position:Vector3.forward;
                        direction.y=0;
                        if(direction.sqrMagnitude>.001f)rotation=Quaternion.Euler(0,Mathf.Round(Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg/60)*60,0);
                        AtlasRidgeRockGeometry.Add(crags,snow,p,r,u,rotation,art);
                    }else{
                        Lens(crags,p,rotation,r*.71f,r*.43f,r*(.55f+.25f*u),.7f);
                        Lens(snow,p+Vector3.up*r*(.55f+.25f*u),rotation,r*.49f,r*.295f,r*.065f,.82f);
                    }
                }
            }
            ice.Build("湖冰挤压脊",root,profile.scenery.iceEdge);yield return null;
            gravel.Build("冷河岸砾",root,profile.scenery.exposedRock);yield return null;
            crags.Build("坡地露岩",root,profile.scenery.exposedRock);yield return null;
            snow.Build("露岩积雪",root,profile.landscape.snow);
        }
        static void Lens(AtlasMesh mesh,Vector3 p,Quaternion rotation,float rx,float rz,float height,float topScale){
            for(int k=0;k<6;k++){
                Vector3 Vertex(int i){float a=(30+60*i)*Mathf.Deg2Rad;return rotation*new Vector3(Mathf.Cos(a)*rx,0,Mathf.Sin(a)*rz);}
                var a=Vertex(k);var b=Vertex(k+1);var top=p+Vector3.up*height;
                mesh.Quad(p+a,top+a*topScale,top+b*topScale,p+b);
                mesh.Triangle(top,top+b*topScale,top+a*topScale);
            }
        }
    }
}

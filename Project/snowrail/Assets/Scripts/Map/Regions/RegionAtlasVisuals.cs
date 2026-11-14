using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Train;

namespace Snowrail.Map.Regions
{
    public static class RegionAtlasVisuals
    {
        public static IEnumerator Build(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasRegionData data,RegionAtlasField field,Transform root)
        {
            var region=plan.regions[data.index];var art=profile.landscape;
            for(int first=0;first<plan.cellRows;first+=16){var top=new AtlasMesh();var path=new AtlasMesh();var ash=new AtlasMesh();var side=new AtlasMesh();var water=new AtlasMesh();var openWater=new AtlasMesh();var warm=new AtlasMesh();var lakeSnow=new AtlasMesh();var riverBed=new AtlasMesh();
                for(int row=first;row<Mathf.Min(first+16,plan.cellRows);row++)for(int col=0;col<plan.cellColumns;col++){
                    var cell=data.cells[row*plan.cellColumns+col];var center=plan.CellPosition(data.index,col,row,cell.height);var corners=new Vector3[6];
                    for(int k=0;k<6;k++){float angle=(30+k*60)*Mathf.Deg2Rad;corners[k]=center+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*plan.hexRadius;}
                    for(int k=0;k<6;k++){int n=(k+1)%6;(cell.water?(cell.frozen?water:!string.IsNullOrEmpty(cell.springId)?warm:openWater):cell.impactFloor?ash:cell.sanctuaryRoad?path:top).Triangle(center,corners[n],corners[k]);
                        var sample=center+((corners[k]+corners[n])*.5f-center).normalized*(Mathf.Sqrt(3)*plan.hexRadius);
                        float height=-1;if(plan.Coordinates(sample,out var ni,out var nc,out var nr))height=(ni==data.index?data.cells[nr*plan.cellColumns+nc]:field.Sample(ni,nc,nr)).groundHeight;
                        if(cell.water){var offset=Vector3.up*(cell.groundHeight-cell.height);riverBed.Triangle(center+offset,corners[n]+offset,corners[k]+offset);}
                        if(height<cell.groundHeight-.001f){var a=corners[k];var b=corners[n];a.y=b.y=cell.groundHeight;var c=b;var d=a;c.y=d.y=height;side.Quad(a,b,c,d);}
                    }
                    if(cell.frozen&&!cell.river){float patch=Mathf.PerlinNoise(center.x*.12f+13,center.z*.12f+31);
                        if(patch>.45f){float scale=Mathf.Clamp01((patch-.4f)*2.8f);var snowCenter=center+Vector3.up*.012f;
                            for(int k=0;k<6;k++)lakeSnow.Triangle(snowCenter,snowCenter+(corners[(k+1)%6]-center)*scale,snowCenter+(corners[k]-center)*scale);}}
                }
                var pool=warm.Build("大温泉 · 活水",root,profile.spring.current);
                if(pool){var m=pool.GetComponent<MeshFilter>().sharedMesh;var colors=new Color32[m.vertexCount];for(int i=0;i<colors.Length;i++)colors[i]=new Color32(255,255,255,255);m.colors32=colors;}
                ash.Build("核爆坑底",root,profile.impact.ash);
                path.Build("旧运粮山道",root,profile.sanctuary.path);
                riverBed.Build("水下河床 "+first,root,art.rock);top.Build("雪地 "+first,root,art.snow);side.Build("山体 "+first,root,art.rock);water.Build("冻结水面 "+first,root,profile.lakeIce);openWater.Build("未冻水面 "+first,root,art.water);lakeSnow.Build("冰上风积雪 "+first,root,art.snow);yield return null;
            }
            if(plan.springs!=null)AtlasSpringView.Build(plan,profile.spring,data.index,root);
            AtlasSanctuaryView.Build(plan,profile,data.index,root);
            AtlasImpactView.Build(plan,profile,data.index,field,root);
            AtlasRouteIntel.Build(plan,profile,data.index,root);
            Rails(plan,profile,data.index,root,field);RouteRemains(plan,profile,data.index,root);Sites(plan,profile,data.index,root);AtlasTraceView.Build(plan,profile,data.index,root);yield return null;
            for(int first=0;first<plan.cellRows;first+=16){Forest(plan,profile,data,first,root);yield return null;}
        }
        static bool Owner(RegionAtlasPlan p,int index,Vector3 position)=>p.Coordinates(position,out int found,out _,out _)&&found==index;
        static void Rails(RegionAtlasPlan plan,RegionAtlasProfile profile,int index,Transform root,RegionAtlasField fieldForPiers)
        {
            var bed=new AtlasMesh();var steel=new AtlasMesh();var ties=new AtlasMesh();var poles=new AtlasMesh();var piers=new AtlasMesh();
            foreach(var points in plan.RailLines()){
                for(int i=1;i<points.Length;i++){
                    var a=points[i-1];var b=points[i];if(!Owner(plan,index,(a+b)*.5f)||plan.InRailGap((a+b)*.5f))continue;
                    var right=Vector3.Cross(Vector3.up,(b-a).normalized);a.y+=.015f;b.y+=.015f;
                    bed.Quad(a-right*.64f,b-right*.64f,b+right*.64f,a+right*.64f);
                    bed.Quad(a-right*.64f,a-right*.64f-Vector3.up*.7f,b-right*.64f-Vector3.up*.7f,b-right*.64f);
                    bed.Quad(b+right*.64f,b+right*.64f-Vector3.up*.7f,a+right*.64f-Vector3.up*.7f,a+right*.64f);
                    foreach(float offset in new[]{-.38f,.38f}){var x=a+right*offset+Vector3.up*.045f;var y=b+right*offset+Vector3.up*.045f;steel.Quad(x-right*.045f,y-right*.045f,y+right*.045f,x+right*.045f);}
                }
                var spline=new TrainRailSpline(points,1,1,0,0,0);
                for(float arc=0;arc<spline.Length;arc+=5){spline.Sample(arc,out var p,out var tangent);if(!Owner(plan,index,p)||plan.InRailGap(p))continue;
                    var source=plan.nature.At(p);if(source.Wet){float bottom=source.bed-.4f;if(plan.Coordinates(p,out var ri,out var col,out var row))bottom=fieldForPiers.Sample(ri,col,row).groundHeight-.4f;float height=Mathf.Max(.3f,p.y-bottom);piers.Box(new Vector3(p.x,bottom+height*.5f,p.z),new Vector3(.4f,height,.4f),Quaternion.identity);}}
                for(float arc=0;arc<spline.Length;arc+=1.1f){spline.Sample(arc,out var p,out var tangent);if(Owner(plan,index,p)&&!plan.InRailGap(p))ties.Box(p+Vector3.up*.025f,new Vector3(1.12f,.04f,.16f),Quaternion.LookRotation(tangent));}
                for(float arc=14;arc<spline.Length;arc+=22){spline.Sample(arc,out var p,out var tangent);if(!Owner(plan,index,p)||plan.InRailGap(p))continue;p+=Vector3.Cross(Vector3.up,tangent).normalized*2.1f;
                    poles.Box(p+Vector3.up*1.65f,new Vector3(.12f,3.3f,.12f),Quaternion.identity);poles.Box(p+Vector3.up*3,new Vector3(1,.1f,.12f),Quaternion.LookRotation(tangent));}
            }
            bed.Build("路基",root,profile.landscape.railBed);steel.Build("钢轨",root,profile.landscape.railSteel);ties.Build("枕木",root,profile.landscape.sleepers);poles.Build("电线杆",root,profile.landscape.timber);
            piers.Build("跨水桥墩",root,profile.landscape.rock);
        }
        static void RouteRemains(RegionAtlasPlan plan,RegionAtlasProfile profile,int index,Transform root)
        {
            var wood=new AtlasMesh();var iron=new AtlasMesh();
            foreach(var leg in plan.legs){var end=leg.spur[leg.spur.Length-1];
                if(leg.End(2)==AtlasRouteEnd.Terminus&&Owner(plan,index,end)){var rotation=Quaternion.LookRotation(end-leg.spur[leg.spur.Length-2]);
                    wood.Box(end+Vector3.up*.4f,new Vector3(1.7f,.2f,.2f),rotation);
                    foreach(float x in new[]{-.6f,.6f})wood.Box(end+rotation*new Vector3(x,.3f,0),new Vector3(.16f,.6f,.2f),rotation);}
                for(int choice=0;choice<3;choice++){float arc=leg.BreakArc(choice);if(arc<0)continue;var line=leg.Branch(choice);
                    var center=AtlasRailGeometry.At(line,arc);if(!Owner(plan,index,center))continue;
                    var tangent=(AtlasRailGeometry.At(line,arc+1)-AtlasRailGeometry.At(line,arc-1)).normalized;var rotation=Quaternion.LookRotation(tangent);
                    for(int i=0;i<6;i++){var p=center+rotation*new Vector3((i%2==0?-1:1)*1.3f,-3.6f,(i-2.5f)*1.7f);
                        wood.Box(p,new Vector3(1.7f,.18f,.25f),rotation*Quaternion.Euler(14,i*31,0));}
                    foreach(float sign in new[]{-1f,1f}){var p=center+tangent*sign*(leg.gapLength*.5f-1.3f);
                        iron.Box(p+Vector3.down*.3f,new Vector3(.13f,.13f,2.8f),rotation*Quaternion.Euler(sign*22,sign*18,0));}
                    wood.Box(center+rotation*new Vector3(2.6f,-.3f,0),new Vector3(.16f,4,.16f),rotation*Quaternion.Euler(0,0,65));
                }}
            wood.Build("断轨残骸与货场挡车木",root,profile.landscape.timber);iron.Build("弯折断轨",root,profile.landscape.railSteel);
        }
        static void Sites(RegionAtlasPlan plan,RegionAtlasProfile p,int index,Transform root)
        {
            foreach(var site in plan.sites){if(site.regionIndex!=index)continue;var template=p.Template(site.scale,site.livelihood);
                var holder=new GameObject(site.name+" · "+site.scale+" ["+site.id+"]").transform;holder.SetParent(root,false);holder.position=site.position;
                foreach(var m in template.modules){var go=UnityEngine.Object.Instantiate(m.prefab,holder);go.transform.localPosition=m.offset;go.transform.localRotation=Quaternion.Euler(0,m.yaw,0);go.transform.localScale=Vector3.one*m.scale;}
            }
        }
        static void Forest(RegionAtlasPlan plan,RegionAtlasProfile p,AtlasRegionData data,int first,Transform root)
        {
            var batches=new Dictionary<Material,List<CombineInstance>>();var region=plan.regions[data.index];
            for(int row=first;row<Mathf.Min(first+16,plan.cellRows);row++)for(int col=0;col<plan.cellColumns;col++){
                var cell=data.cells[row*plan.cellColumns+col];if(!cell.tree)continue;
                float r=RegionExpeditionGenerator.Random01(plan.seed,region.x*plan.cellColumns+col,region.z*plan.cellRows+row,8);
                var templates=p.landscape.treeTemplates;var prefab=templates[Mathf.Min(templates.Length-1,(int)(r*templates.Length))];
                var filters=prefab.GetComponentsInChildren<MeshFilter>();Bounds bounds=default;bool has=false;
                foreach(var f in filters){var b=f.GetComponent<Renderer>().bounds;if(has)bounds.Encapsulate(b);else{bounds=b;has=true;}}
                float scale=(3.2f+r*2)/Mathf.Max(.1f,bounds.size.y);var position=plan.CellPosition(data.index,col,row,cell.height);
                var matrix=Matrix4x4.TRS(position,Quaternion.Euler(0,r*360,0),Vector3.one*scale)*Matrix4x4.Translate(new Vector3(0,-bounds.min.y,0));
                foreach(var f in filters){var materials=f.GetComponent<Renderer>().sharedMaterials;for(int sub=0;sub<f.sharedMesh.subMeshCount;sub++){
                    var mat=materials[Mathf.Min(sub,materials.Length-1)];if(!batches.TryGetValue(mat,out var list)){list=new List<CombineInstance>();batches[mat]=list;}
                    list.Add(new CombineInstance{mesh=f.sharedMesh,subMeshIndex=sub,transform=matrix*prefab.transform.worldToLocalMatrix*f.transform.localToWorldMatrix});}}
            }
            foreach(var b in batches){var mesh=new Mesh{name="地区林带 "+first,indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(b.Value.ToArray(),true,true);mesh.RecalculateBounds();AtlasMesh.Attach("地区林带 "+first,root,b.Key,mesh);}
        }
    }
}

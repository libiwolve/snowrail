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
            for(int first=0;first<plan.cellRows;first+=16){var top=new AtlasMesh();var side=new AtlasMesh();var water=new AtlasMesh();
                for(int row=first;row<Mathf.Min(first+16,plan.cellRows);row++)for(int col=0;col<plan.cellColumns;col++){
                    var cell=data.cells[row*plan.cellColumns+col];var center=plan.CellPosition(data.index,col,row,cell.height);var corners=new Vector3[6];
                    for(int k=0;k<6;k++){float angle=(30+k*60)*Mathf.Deg2Rad;corners[k]=center+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*plan.hexRadius;}
                    for(int k=0;k<6;k++){int n=(k+1)%6;(cell.water?water:top).Triangle(center,corners[n],corners[k]);
                        var sample=center+((corners[k]+corners[n])*.5f-center).normalized*(Mathf.Sqrt(3)*plan.hexRadius);
                        float height=-1;if(plan.Coordinates(sample,out var ni,out var nc,out var nr))height=ni==data.index?data.cells[nr*plan.cellColumns+nc].height:field.Sample(ni,nc,nr).height;
                        if(height<cell.height-.001f){var a=corners[k];var b=corners[n];var c=b;var d=a;c.y=d.y=height;side.Quad(a,b,c,d);}
                    }
                }
                top.Build("雪地 "+first,root,art.snow);side.Build("山体 "+first,root,art.rock);water.Build("冰湖 "+first,root,art.water);yield return null;
            }
            Rails(plan,profile,data.index,root);Sites(plan,profile,data.index,root);yield return null;
            for(int first=0;first<plan.cellRows;first+=16){Forest(plan,profile,data,first,root);yield return null;}
        }
        static bool Owner(RegionAtlasPlan p,int index,Vector3 position)=>p.Coordinates(position,out int found,out _,out _)&&found==index;
        static void Rails(RegionAtlasPlan plan,RegionAtlasProfile profile,int index,Transform root)
        {
            var bed=new AtlasMesh();var steel=new AtlasMesh();var ties=new AtlasMesh();var poles=new AtlasMesh();
            foreach(var points in plan.RailLines()){
                for(int i=1;i<points.Length;i++){
                    var a=points[i-1];var b=points[i];if(!Owner(plan,index,(a+b)*.5f))continue;
                    var right=Vector3.Cross(Vector3.up,(b-a).normalized);a.y+=.015f;b.y+=.015f;
                    bed.Quad(a-right*.64f,b-right*.64f,b+right*.64f,a+right*.64f);
                    foreach(float offset in new[]{-.38f,.38f}){var x=a+right*offset+Vector3.up*.045f;var y=b+right*offset+Vector3.up*.045f;steel.Quad(x-right*.045f,y-right*.045f,y+right*.045f,x+right*.045f);}
                }
                var spline=new TrainRailSpline(points,1,1,0,0,0);
                for(float arc=0;arc<spline.Length;arc+=1.1f){spline.Sample(arc,out var p,out var tangent);if(Owner(plan,index,p))ties.Box(p+Vector3.up*.025f,new Vector3(1.12f,.04f,.16f),Quaternion.LookRotation(tangent));}
                for(float arc=14;arc<spline.Length;arc+=22){spline.Sample(arc,out var p,out var tangent);if(!Owner(plan,index,p))continue;p+=Vector3.Cross(Vector3.up,tangent).normalized*2.1f;
                    poles.Box(p+Vector3.up*1.65f,new Vector3(.12f,3.3f,.12f),Quaternion.identity);poles.Box(p+Vector3.up*3,new Vector3(1,.1f,.12f),Quaternion.LookRotation(tangent));}
            }
            bed.Build("路基",root,profile.landscape.railBed);steel.Build("钢轨",root,profile.landscape.railSteel);ties.Build("枕木",root,profile.landscape.sleepers);poles.Build("电线杆",root,profile.landscape.timber);
        }
        static void Sites(RegionAtlasPlan plan,RegionAtlasProfile p,int index,Transform root)
        {
            foreach(var site in plan.sites){if(site.regionIndex!=index)continue;var template=p.Template(site.scale);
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

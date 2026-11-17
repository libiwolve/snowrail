using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.Regions;
using Snowrail.Train;

namespace Snowrail.ArtTools.Regions
{
    // Mesh assembly only; terrain, occupancy and rail decisions belong to the saved plan.
    internal sealed class RegionMesh
    {
        readonly List<Vector3> vertices=new List<Vector3>();
        readonly List<int> triangles=new List<int>();
        public void Triangle(Vector3 a,Vector3 b,Vector3 c){int i=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);triangles.Add(i);triangles.Add(i+1);triangles.Add(i+2);}
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d){Triangle(a,b,c);Triangle(a,c,d);}
        public void Box(Vector3 p,Vector3 size,Quaternion rotation)
        {
            var v=new Vector3[8];for(int i=0;i<8;i++)v[i]=p+rotation*Vector3.Scale(size*.5f,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
            Quad(v[0],v[4],v[6],v[2]);Quad(v[1],v[3],v[7],v[5]);Quad(v[0],v[1],v[5],v[4]);
            Quad(v[2],v[6],v[7],v[3]);Quad(v[0],v[2],v[3],v[1]);Quad(v[4],v[5],v[7],v[6]);
        }
        public GameObject Save(string name,Transform parent,Material material,string path)
        {
            if(vertices.Count==0)return null;
            var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh,path);var go=new GameObject(name);go.transform.SetParent(parent,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=material;return go;
        }
    }

    internal static class RegionSceneGeometry
    {
        internal static void Terrain(RegionExpeditionPlan plan,RegionExpeditionProfile profile,Transform root,string folder)
        {
            foreach(var region in plan.regions){var parent=new GameObject(region.id+" · "+region.kind).transform;parent.SetParent(root,false);
                for(int row0=0;row0<plan.rows;row0+=28){var top=new RegionMesh();var sides=new RegionMesh();var water=new RegionMesh();
                    for(int row=row0;row<Mathf.Min(row0+28,plan.rows);row++)for(int col=0;col<plan.columns;col++){
                        var cell=region.cells[row*plan.columns+col];var center=plan.CellPosition(region.index,col,row,cell.height);var corners=new Vector3[6];
                        for(int k=0;k<6;k++){float angle=(30+60*k)*Mathf.Deg2Rad;corners[k]=center+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*plan.radius;}
                        for(int k=0;k<6;k++){
                            int n=(k+1)%6;(cell.water?water:top).Triangle(center,corners[n],corners[k]);
                            var direction=((corners[k]+corners[n])*.5f-center).normalized;
                            float neighbor=plan.TryCell(center+direction*(Mathf.Sqrt(3)*plan.radius),out _,out var other)?other.height:-1;
                            if(neighbor<center.y-.001f){var a=corners[k];var b=corners[n];var c=b;var d=a;c.y=d.y=neighbor;sides.Quad(a,b,c,d);}
                        }
                    }
                    string stem=folder+"/"+region.id+"-"+row0;
                    top.Save("六边雪地 "+row0,parent,profile.snow,stem+"-snow.asset");sides.Save("山体阶面 "+row0,parent,profile.rock,stem+"-rock.asset");water.Save("六边冰湖 "+row0,parent,profile.water,stem+"-water.asset");
                }
            }
        }
        internal static void Rails(RegionExpeditionPlan plan,RegionExpeditionProfile profile,Transform parent,string folder)
        {
            foreach(var edge in plan.edges){var bed=new RegionMesh();var steel=new RegionMesh();var ties=new RegionMesh();var poles=new RegionMesh();
                var spline=new TrainRailSpline(edge.points,1,1,0,0,0);
                for(int i=1;i<edge.points.Length;i++){
                    var a=edge.points[i-1];var b=edge.points[i];var right=Vector3.Cross(Vector3.up,(b-a).normalized);
                    a.y+=.015f;b.y+=.015f;bed.Quad(a-right*.72f,b-right*.72f,b+right*.72f,a+right*.72f);
                    foreach(float offset in new[]{-.38f,.38f}){var x=a+right*offset+Vector3.up*.045f;var y=b+right*offset+Vector3.up*.045f;
                        steel.Quad(x-right*.045f,y-right*.045f,y+right*.045f,x+right*.045f);}
                }
                for(float s=0;s<spline.Length;s+=1.1f){spline.Sample(s,out var p,out var tangent);ties.Box(p+Vector3.up*.025f,new Vector3(1.14f,.04f,.16f),Quaternion.LookRotation(tangent));}
                for(float s=12;s<spline.Length;s+=20){spline.Sample(s,out var p,out var tangent);var right=Vector3.Cross(Vector3.up,tangent).normalized;p+=right*2.1f;
                    poles.Box(p+Vector3.up*1.75f,new Vector3(.13f,3.5f,.13f),Quaternion.identity);
                    poles.Box(p+Vector3.up*3.2f,new Vector3(1.1f,.1f,.12f),Quaternion.LookRotation(tangent));}
                bed.Save(edge.id+" 路基",parent,profile.railBed,folder+"/"+edge.id+"-bed.asset");steel.Save(edge.id+" 钢轨",parent,profile.railSteel,folder+"/"+edge.id+"-steel.asset");
                ties.Save(edge.id+" 枕木",parent,profile.sleepers,folder+"/"+edge.id+"-ties.asset");poles.Save(edge.id+" 电线杆",parent,profile.timber,folder+"/"+edge.id+"-poles.asset");
            }
        }
        internal static CompactSiteProfile SiteProfile(RegionExpeditionProfile p,string key)
        {
            switch(key){case "departure":return p.departure;case "timberTown":return p.timberTown;case "miningTown":return p.miningTown;case "destination":return p.destination;
                default:throw new InvalidOperationException("未知聚落模板 "+key);}
        }
        internal static void Sites(RegionExpeditionPlan plan,RegionExpeditionProfile profile,Transform parent)
        {
            foreach(var site in plan.sites){var source=SiteProfile(profile,site.template);var root=new GameObject(site.name+" ["+site.id+"]").transform;root.SetParent(parent,false);root.position=site.position;
                foreach(var m in source.modules){var go=(GameObject)PrefabUtility.InstantiatePrefab(m.prefab,root);go.transform.localPosition=m.offset;go.transform.localRotation=Quaternion.Euler(0,m.yaw,0);go.transform.localScale=Vector3.one*m.scale;}
            }
        }
        internal static int Forest(RegionExpeditionPlan plan,RegionExpeditionProfile profile,Transform parent,string folder)
        {
            int count=0;
            foreach(var region in plan.regions)for(int row0=0;row0<plan.rows;row0+=28){
                var batches=new Dictionary<Material,List<CombineInstance>>();
                foreach(var cell in region.cells){if(!cell.tree||cell.row<row0||cell.row>=row0+28)continue;
                    int column=region.index*plan.columns+cell.column;float r=RegionExpeditionGenerator.Random01(plan.seed,column,cell.row,8);
                    var prefab=profile.treeTemplates[Mathf.Min(profile.treeTemplates.Length-1,(int)(r*profile.treeTemplates.Length))];
                    var filters=prefab.GetComponentsInChildren<MeshFilter>();var bounds=new Bounds();bool first=true;
                    foreach(var f in filters){var b=f.GetComponent<Renderer>().bounds;if(first){bounds=b;first=false;}else bounds.Encapsulate(b);}
                    float scale=(3.3f+r*2.2f)/Mathf.Max(.1f,bounds.size.y);var position=plan.CellPosition(region.index,cell.column,cell.row,cell.height);
                    var matrix=Matrix4x4.TRS(position,Quaternion.Euler(0,r*360,0),Vector3.one*scale)*Matrix4x4.Translate(new Vector3(0,-bounds.min.y,0));
                    foreach(var f in filters){var mats=f.GetComponent<Renderer>().sharedMaterials;for(int sub=0;sub<f.sharedMesh.subMeshCount;sub++){
                        var material=mats[Mathf.Min(sub,mats.Length-1)];if(!batches.TryGetValue(material,out var list)){list=new List<CombineInstance>();batches[material]=list;}
                        list.Add(new CombineInstance{mesh=f.sharedMesh,subMeshIndex=sub,transform=matrix*prefab.transform.worldToLocalMatrix*f.transform.localToWorldMatrix});}}
                    count++;
                }
                int batch=0;foreach(var entry in batches){var mesh=new Mesh{name="地区林带",indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(entry.Value.ToArray(),true,true);mesh.RecalculateBounds();
                    string name=region.id+"-forest-"+row0+"-"+batch++;AssetDatabase.CreateAsset(mesh,folder+"/"+name+".asset");var go=new GameObject(name);go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=entry.Key;}
            }
            return count;
        }
    }
}

using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools {
    internal static class WinterTownYardArt {
        sealed class Placement { public Vector3 centre;public Vector2 size;public string type;}
        public static void Apply(PcgWorldPresentation p,string kit,string output){
            var map=p.world.LoadMapData();p.world.LoadFinalRail(map);var ground=new MapProtectedSurface(map,p.sharedSurface);
            var report=new List<string>();
            foreach(var a in p.world.settings.siteAppearances){
                var path=AssetDatabase.GetAssetPath(a.prefab);var root=PrefabUtility.LoadPrefabContents(path);
                try{
                    if(root.transform.Find("院落与作业")){report.Add(a.centerCell+" existing dressing retained");continue;}
                    root.transform.SetPositionAndRotation(a.position,Quaternion.Euler(a.rotation));
                    var reserved=new HashSet<int>(a.reservedCells);
                    var existing=root.GetComponentsInChildren<MeshRenderer>().Select(r=>r.bounds).ToList();
                    var group=new GameObject("院落与作业");group.transform.SetParent(root.transform,false);
                    Material iron=AssetDatabase.LoadAssetAtPath<Material>(kit+"/炉铁.mat"),wood=AssetDatabase.LoadAssetAtPath<Material>(kit+"/油木.mat"),snow=AssetDatabase.LoadAssetAtPath<Material>(kit+"/薄雪.mat");
                    var coalPath=kit+"/煤块.mat";var coal=AssetDatabase.LoadAssetAtPath<Material>(coalPath);if(!coal){coal=new Material(iron);coal.SetColor("_BaseColor",new Color(.065f,.08f,.085f));AssetDatabase.CreateAsset(coal,coalPath);}
                    var zones=new List<PcgSiteZone>(a.zones);var plans=new List<Placement>();
                    var anchors=root.GetComponentsInChildren<Transform>(true);
                    var depot=anchors.Single(t=>t.name=="depot/0").position;var heat=anchors.Single(t=>t.name=="heat/0").position;
                    var home=anchors.Where(t=>System.Text.RegularExpressions.Regex.IsMatch(t.name,@"^(west|east|south|streetWest|streetEast)/[0-9]+$")).Select(t=>t.position).ToArray();
                    void Put(string type,Vector3 near,Vector2 size,float radius){
                        Placement chosen=null;float score=float.PositiveInfinity;
                        for(float dx=-radius;dx<=radius;dx+=.35f)for(float dz=-radius;dz<=radius;dz+=.35f){
                            var c=near+new Vector3(dx,0,dz);float dist=dx*dx+dz*dz;if(dist>=score)continue;
                            var min=c-new Vector3(size.x*.5f,0,size.y*.5f);var max=c+new Vector3(size.x*.5f,0,size.y*.5f);
                            bool blocked=existing.Any(b=>max.x+.27f>b.min.x&&min.x-.27f<b.max.x&&max.z+.27f>b.min.z&&min.z-.27f<b.max.z);if(blocked)continue;
                            var hs=new List<float>();bool allowed=true;
                            for(int ix=0;ix<=2;ix++)for(int iz=0;iz<=2;iz++){
                                float x=Mathf.Lerp(min.x,max.x,ix/2f),z=Mathf.Lerp(min.z,max.z,iz/2f);
                                var cell=PcgWorldTerrainGeometry.SampleCell(map,x,z);
                                if(!reserved.Contains(cell.Index)||cell.HasWater||!ground.TrySample(x,z,out float y)){allowed=false;continue;}hs.Add(y);
                            }
                            if(!allowed||hs.Max()-hs.Min()>.32f)continue;
                            chosen=new Placement{centre=new Vector3(c.x,hs.Max()+.04f,c.z),size=size,type=type};score=dist;
                        }
                        if(chosen==null){report.Add(a.centerCell+" no free reserved space for "+type);return;}
                        plans.Add(chosen);var box=new Bounds(chosen.centre+Vector3.up*.5f,new Vector3(size.x,1,size.y));existing.Add(box);
                    }
                    Put("货箱组",depot,new Vector2(1.4f,.8f),4.5f);Put("货箱组",depot,new Vector2(1.1f,.75f),5f);
                    Put("煤仓",heat,new Vector2(1.6f,1.0f),4.5f);
                    foreach(var homeAt in home.Take(4))Put("柴垛",homeAt,new Vector2(.9f,.7f),2.7f);
                    if(plans.Count<3)throw new Exception("现有占地内可用作业空间不足 "+a.centerCell+"："+plans.Count);
                    foreach(var plan in plans){
                        var g=new GameObject(plan.type);g.transform.SetParent(group.transform,false);g.transform.position=plan.centre;
                        GameObject Shape(string name,PrimitiveType type,Vector3 at,Vector3 scale,Material mat){
                            var t=GameObject.CreatePrimitive(type);t.name=name;t.transform.SetParent(g.transform,false);t.transform.localPosition=at;t.transform.localScale=scale;Object.DestroyImmediate(t.GetComponent<Collider>());t.GetComponent<Renderer>().sharedMaterial=mat;return t;}
                        void Box(string name,Vector3 at,Vector3 size,Material mat)=>Shape(name,PrimitiveType.Cube,at,size,mat);
                        var s=plan.size;
                        Box("底架",new Vector3(0,.04f,0),new Vector3(s.x,.08f,s.y),wood);
                        if(plan.type=="煤仓"){
                            foreach(int side in new[]{-1,1})Box("煤仓板",new Vector3(side*(s.x/2-.04f),.34f,0),new Vector3(.08f,.6f,s.y),wood);
                            Box("后挡板",new Vector3(0,.34f,s.y/2-.04f),new Vector3(s.x,.6f,.08f),wood);
                            for(int j=0;j<3;j++)for(int i=0;i<5;i++){var t=Shape("煤石",PrimitiveType.Cube,new Vector3((i-2)*.255f,.18f+(i%2)*.07f,(j-1)*.25f),new Vector3(.30f,.27f,.28f),coal);t.transform.localRotation=Quaternion.Euler(15+i*7,20+j*21,13+j*9);}
                            Box("墙头积雪",new Vector3(0,.66f,s.y/2-.04f),new Vector3(s.x,.055f,.11f),snow);
                        }else if(plan.type=="柴垛"){
                            for(int j=0;j<3;j++)for(int i=0;i<4-j%2;i++){var t=Shape("劈柴",PrimitiveType.Cylinder,new Vector3((i-1.5f+j%2*.5f)*.21f,.18f+j*.16f,0),new Vector3(.18f,.26f,.18f),wood);t.transform.localRotation=Quaternion.Euler(90,0,0);}
                            Box("柴垛雪片",new Vector3(-.05f,.61f,0),new Vector3(.62f,.055f,.50f),snow);
                        }else{
                            for(int i=0;i<2;i++){float w=(s.x-.16f)/2;var at=new Vector3((i==0?-1:1)*(w/2+.035f),.3f,0);Box("木货箱",at,new Vector3(w,.5f,s.y-.12f),wood);
                                foreach(float sign in new[]{-1f,1f})Box("铁皮束带",at+new Vector3(sign*w*.28f,0,0),new Vector3(.055f,.51f,s.y-.10f),iron);
                                Box("盖上薄雪",at+Vector3.up*.265f,new Vector3(w-.06f,.035f,s.y-.18f),snow);}
                        }
                        var renderers=g.GetComponentsInChildren<Renderer>();var b=renderers[0].bounds;foreach(var r in renderers)b.Encapsulate(r.bounds);
                        zones.Add(new PcgSiteZone{purpose="Town/yard/"+plan.type,bounds=b});report.Add(a.centerCell+" "+plan.type+" "+plan.centre);
                    }
                    a.zones=zones.ToArray();EditorUtility.SetDirty(a);
                    root.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                    PrefabUtility.SaveAsPrefabAsset(root,path);AssetDatabase.SaveAssets();
                }finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            File.WriteAllLines(Path.Combine(output,"yard-placements.txt"),report);
        }
    }
}
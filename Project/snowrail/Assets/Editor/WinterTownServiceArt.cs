using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools {
    // Authors replaceable service-building prefabs inside the existing building envelope.
    internal static class WinterTownServiceArt {
        const string Marker="公共建筑外观";
        static Material MaterialAt(string kit,string name,Color color) {
            string path=kit+"/"+name+".mat";
            var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(m)return m;
            m=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",.14f);
            AssetDatabase.CreateAsset(m,path);return m;
        }
        static Bounds LocalBounds(Transform host) {
            var points=host.GetComponentsInChildren<MeshFilter>().Where(f=>f.sharedMesh)
                .SelectMany(f=>f.sharedMesh.vertices.Select(v=>host.InverseTransformPoint(f.transform.TransformPoint(v)))).ToArray();
            if(points.Length==0)throw new InvalidOperationException("建筑没有网格："+host.name);
            var b=new Bounds(points[0],Vector3.zero);foreach(var p in points)b.Encapsulate(p);return b;
        }
        public static void Apply(PcgWorldPresentation p,string kit,string output) {
            var iron=AssetDatabase.LoadAssetAtPath<Material>(kit+"/炉铁.mat");
            var wood=AssetDatabase.LoadAssetAtPath<Material>(kit+"/油木.mat");
            var snow=AssetDatabase.LoadAssetAtPath<Material>(kit+"/薄雪.mat");
            var amber=AssetDatabase.LoadAssetAtPath<Material>(kit+"/灯晶.mat");
            var wall=MaterialAt(kit,"工房灰墙",new Color(.43f,.47f,.45f));
            var road=MaterialAt(kit,"压实雪路",new Color(.51f,.56f,.55f));
            var report=new List<string>();
            foreach(var appearance in p.world.settings.siteAppearances) {
                string path=AssetDatabase.GetAssetPath(appearance.prefab);
                var town=PrefabUtility.LoadPrefabContents(path);
                try {
                    bool west=appearance.centerCell==76851;
                    var accent=AssetDatabase.LoadAssetAtPath<Material>(kit+(west?"/铁锈红.mat":"/前哨灰绿.mat"));
                    var anchors=town.GetComponentsInChildren<Transform>(true);
                    foreach(string role in new[]{"depot/0","heat/0","workshop/0"}) {
                        var host=anchors.Single(t=>t.name==role);
                        if(host.Find(Marker))continue;
                        var b=LocalBounds(host);var original=host.GetComponentsInChildren<MeshRenderer>();
                        var model=new GameObject(Marker);model.transform.SetParent(host,false);
                        float w=b.size.x*.96f,d=b.size.z*.96f,h=b.size.y;
                        string folder=Path.GetDirectoryName(path).Replace('\\','/')+"/ServiceModels";
                        Directory.CreateDirectory(folder);AssetDatabase.Refresh();
                        float eave=h*.72f,rise=h*.28f;
                        var origin=b.center;origin.y=b.min.y;
                        void Box(string n,float x,float y,float z,float sx,float sy,float sz,Material mat,float tilt=0) {
                            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=n;
                            go.transform.SetParent(model.transform,false);go.transform.localPosition=origin+new Vector3(x,y,z);
                            go.transform.localRotation=Quaternion.Euler(0,0,tilt);go.transform.localScale=new Vector3(sx,sy,sz);
                            Object.DestroyImmediate(go.GetComponent<Collider>());go.GetComponent<Renderer>().sharedMaterial=mat;
                        }
                        bool depot=role=="depot/0",heat=role=="heat/0";
                        Box("砌石底座",0,h*.06f,0,w,.12f*h,d,iron);
                        Box(depot?"木板货仓":heat?"保温锅炉房":"铁皮检修房",0,eave*.5f,0,w*.91f,eave,d*.91f,depot?wood:wall);
                        var attic=new GameObject("封闭山墙");attic.transform.SetParent(model.transform,false);
                        var roofMesh=new Mesh{name=role.Split('/')[0]+"Gable"};float ax=w*.455f,az=d*.455f;
                        roofMesh.vertices=new[]{origin+new Vector3(-ax,eave,-az),origin+new Vector3(ax,eave,-az),origin+new Vector3(0,h*.98f,-az),origin+new Vector3(-ax,eave,az),origin+new Vector3(ax,eave,az),origin+new Vector3(0,h*.98f,az)};
                        roofMesh.triangles=new[]{0,2,1,3,4,5,0,3,5,0,5,2,1,2,5,1,5,4,0,1,4,0,4,3};roofMesh.RecalculateNormals();roofMesh.RecalculateBounds();
                        AssetDatabase.CreateAsset(roofMesh,folder+"/"+role.Split('/')[0]+"Gable.asset");
                        attic.AddComponent<MeshFilter>().sharedMesh=roofMesh;attic.AddComponent<MeshRenderer>().sharedMaterial=depot?wood:wall;
                        float thick=.035f*h,half=w*.5f;
                        float slope=Mathf.Atan2(rise-thick,half)*Mathf.Rad2Deg,length=Mathf.Sqrt(half*half+(rise-thick)*(rise-thick));
                        // Both roof halves terminate at the original envelope, retaining the roof fixture height.
                        foreach(int sign in new[]{-1,1}) {
                            Box("折坡雪屋顶",sign*w*.25f,eave+rise*.5f-thick*.5f,0,length,thick,d,snow,-sign*slope);
                            Box("檐口铁边",sign*w*.475f,eave-.025f*h,0,.045f*w,.06f*h,d,accent);
                            Box("山墙",0,eave*.5f,sign*d*.455f,w*.91f,eave,.025f*d,depot?wood:wall);
                            for(int j=-2;j<=2;j++) {
                                Box("墙面竖肋",j*w*.17f,eave*.5f,sign*d*.472f,.027f*w,eave*.95f,.028f*d,accent);
                            }
                            // Front and back remain usable with the original approach orientation.
                            float gateW=w*(depot?.55f:heat?.27f:.50f),gateH=eave*(depot?.84f:.77f);
                            Box(depot?"双开装卸门":heat?"锅炉检修门":"检修卷门",0,gateH*.5f+.04f*h,sign*d*.485f,gateW,gateH,.025f*d,iron);
                            for(int j=1;j<=4;j++)Box("门板横档",0,.06f*h+j*gateH/5,sign*d*.499f,gateW*.94f,.025f*h,.006f*d,accent);
                            if(!heat)foreach(int side in new[]{-1,1})Box("高窗",side*w*.35f,eave*.69f,sign*d*.48f,w*.12f,eave*.18f,.035f*d,amber);
                            Box("用途标牌",0,eave*.91f,sign*d*.48f,w*.48f,eave*.09f,.025f*d,accent);
                        }
                        if(heat)foreach(int side in new[]{-1,1})for(int j=0;j<4;j++)
                            Box("锅炉通风百叶",side*w*.465f,eave*(.40f+j*.1f),0,.025f*w,.035f*h,d*.48f,iron);
                        var meshes=model.GetComponentsInChildren<MeshFilter>();
                        var actual=new Bounds();bool first=true;
                        foreach(var f in meshes)foreach(var v in f.sharedMesh.vertices) {
                            var q=host.InverseTransformPoint(f.transform.TransformPoint(v));
                            if(first){actual=new Bounds(q,Vector3.zero);first=false;}else actual.Encapsulate(q);
                        }
                        if(actual.min.x<b.min.x-.02f||actual.max.x>b.max.x+.02f||actual.min.z<b.min.z-.02f||actual.max.z>b.max.z+.02f)
                            throw new InvalidOperationException("新建筑越出原占地："+role);
                        string assetPath=folder+"/"+role.Split('/')[0]+".prefab";
                        var source=PrefabUtility.SaveAsPrefabAsset(model,assetPath);
                        if(!source)throw new IOException("公共建筑保存失败");
                        Object.DestroyImmediate(model);
                        var instance=(GameObject)PrefabUtility.InstantiatePrefab(source,host);instance.name=Marker;
                        foreach(var r in original)r.enabled=false;
                        report.Add(appearance.centerCell+" "+role+" replaced inside "+b+" => "+actual);
                    }
                    var lane=town.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="Paths and stepped approaches");
                    if(lane)foreach(var r in lane.GetComponentsInChildren<MeshRenderer>())if(!r.name.Contains("support"))r.sharedMaterial=road;
                    // Roof fittings are resampled onto the new roof, never left floating at the old height.
                    string[] fixtures=west?new[]{"货仓架高水塔","供暖双烟囱"}:new[]{"前哨通信塔","检修房收讯架"};
                    foreach(string n in fixtures){var old=town.transform.Find(n);if(old)Object.DestroyImmediate(old.gameObject);}
                    var mats=new[]{iron,wood,accent,snow,amber};
                    if(west){new WinterTownRoofArt(town,"depot/0",fixtures[0],mats).WaterTower();new WinterTownRoofArt(town,"heat/0",fixtures[1],mats).Boiler();}
                    else{new WinterTownRoofArt(town,"station/0",fixtures[0],mats).Beacon();new WinterTownRoofArt(town,"workshop/0",fixtures[1],mats).Receivers();}
                    PrefabUtility.SaveAsPrefabAsset(town,path);AssetDatabase.SaveAssets();
                }finally{PrefabUtility.UnloadPrefabContents(town);}
            }
            File.WriteAllLines(Path.Combine(output,"service-buildings.txt"),report);
        }
    }
}

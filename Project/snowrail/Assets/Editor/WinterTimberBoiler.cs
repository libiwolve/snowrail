using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class WinterTimberBoiler
    {
        const string Folder="Assets/Art/WinterTimberBoiler";
        const string Town="Assets/Art/WinterAdditionalTowns/Timber";
        [MenuItem("Snowrail/聚落/查看林材镇中央锅炉")]
        public static void Capture()=>WinterRegionalCityViews.CaptureSites(
            new[]{("Timber",Town+"/Site/Appearance.asset")},"timber-boiler");
        public static GameObject EnsureModel()
        {
            string path=Folder+"/中央六边锅炉.prefab";var saved=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(saved)return saved;
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var shader=Shader.Find("Snowrail/Journey Art");if(!shader)throw new InvalidOperationException("缺少沙盘顶点色材质。");
            var material=new Material(shader){name="中央锅炉旧铁与积雪"};AssetDatabase.CreateAsset(material,Folder+"/Boiler.mat");
            var b=new JourneyArtGeometry.Builder();
            var iron=new Color(.22f,.27f,.27f);var rust=new Color(.48f,.25f,.18f);var snow=new Color(.87f,.91f,.91f);var pipe=new Color(.46f,.53f,.48f);
            void Ring(float low,float high,float r0,float r1,Color color)
            {
                for(int i=0;i<6;i++)
                {
                    float a=i*Mathf.PI/3,c=(i+1)*Mathf.PI/3;
                    var p=new Vector3(Mathf.Cos(a)*r0,low,Mathf.Sin(a)*r0);var q=new Vector3(Mathf.Cos(c)*r0,low,Mathf.Sin(c)*r0);
                    var r=new Vector3(Mathf.Cos(c)*r1,high,Mathf.Sin(c)*r1);var s=new Vector3(Mathf.Cos(a)*r1,high,Mathf.Sin(a)*r1);
                    b.Triangle(p,s,r,color);b.Triangle(p,r,q,color);b.Triangle(new Vector3(0,high,0),r,s,color);
                }
            }
            Ring(0,.25f,2.3f,2.3f,iron);Ring(.25f,2.7f,1.85f,1.85f,rust);
            Ring(.55f,.7f,1.93f,1.93f,iron);Ring(2.25f,2.4f,1.94f,1.94f,iron);
            Ring(2.7f,3.25f,1.96f,.75f,iron);Ring(2.73f,2.84f,1.95f,1.72f,snow);
            Ring(3.25f,4.5f,.48f,.48f,iron);Ring(4.5f,4.7f,.62f,.62f,iron);
            // A sheltered fire-door and three insulated main outlets explain the radial streets.
            PcgRailSurfaceGeometry.Prism(b,new Vector3(-.62f,1.45f,-1.64f),new Vector3(.62f,1.45f,-1.64f),new Vector3(.62f,1.45f,-1.91f),new Vector3(-.62f,1.45f,-1.91f),1.12f,iron);
            for(int i=0;i<3;i++)
            {
                float a=i*Mathf.PI*2/3;var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                b.Beam(d*1.75f+Vector3.up*.9f,d*2.45f+Vector3.up*.9f,.17f,pipe);
                b.Beam(d*2.45f+Vector3.up*.9f,d*2.45f+Vector3.up*.4f,.17f,pipe);
                b.Beam(d*2.45f+Vector3.up*.4f,d*3.05f+Vector3.up*.4f,.17f,pipe);
            }
            var mesh=b.Mesh("中央六边锅炉");AssetDatabase.CreateAsset(mesh,Folder+"/Boiler.asset");
            var go=new GameObject("中央六边锅炉");
            try{go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=material;saved=PrefabUtility.SaveAsPrefabAsset(go,path);AssetDatabase.SaveAssets();return saved;}
            finally{Object.DestroyImmediate(go);}
        }

        public static void Configure(SettlementComposition recipe)
        {
            var heat=recipe.modules.Single(m=>m.name=="heat/0");heat.prefab=EnsureModel();heat.offset=Vector3.zero;heat.yaw=0;heat.scale=Vector3.one;heat.foundation=false;
            heat.group="中央公共供暖";
            var lanes=recipe.lanes.Where(l=>!l.name.StartsWith("锅炉环街",StringComparison.Ordinal)&&l.name!="heat/0短接路").ToList();
            foreach(var lane in lanes.Where(l=>l.name.StartsWith("分向雪街",StringComparison.Ordinal)))
                lane.points[0]=lane.points[1].normalized*5.2f;
            var ring=Enumerable.Range(0,7).Select(i=>new Vector2(Mathf.Cos(i*Mathf.PI/3),Mathf.Sin(i*Mathf.PI/3))*5.2f).ToArray();
            lanes.Add(new SettlementLane{name="锅炉环街",width=1.15f,points=ring});recipe.lanes=lanes.ToArray();
            recipe.openCourts=Array.Empty<Bounds>();
            CompactLayout(recipe);
            recipe.designNotes+=" 中央六边公共锅炉取代外围heat/0，三向街道围绕锅炉环街展开；供暖数量不变，仅外观，不新增热力玩法。";
        }

        // Move the buildings, never scale them: doors and service aprons follow the same layout.
        static void CompactLayout(SettlementComposition recipe)
        {
            var lanes=recipe.lanes.Where(l=>!l.name.StartsWith("作业折街",StringComparison.Ordinal)).ToList();
            float[] ends={30f,27f,24f};
            float[] along={9f,10.2f,16f,17.5f,23f};
            Vector2 Direction(int arm)=>new Vector2(Mathf.Cos(arm*Mathf.PI*2/3),Mathf.Sin(arm*Mathf.PI*2/3));
            for(int i=0;i<14;i++)
            {
                int arm=i/5,index=i%5,side=index%2==0?-1:1;
                var d=Direction(arm);var n=new Vector2(-d.y,d.x);
                var m=recipe.modules.Single(m=>m.name=="home/"+i);
                var at=d*along[index]+n*(side*4.6f);
                m.offset=new Vector3(at.x,0,at.y);
                var entry=recipe.entrances.Single(e=>e.moduleName==m.name);
                var door=m.offset+Quaternion.Euler(0,m.yaw,0)*Vector3.Scale(entry.threshold,m.scale);
                entry.laneJoin=d*Vector2.Dot(new Vector2(door.x,door.z),d);
            }
            for(int arm=0;arm<3;arm++)
            {
                var d=Direction(arm);
                var lane=lanes.Single(l=>l.name=="分向雪街"+(arm+1));
                lane.points=new[]{d*5.2f,d*ends[arm]};
            }
            void Service(string name,int arm,int side)
            {
                var m=recipe.modules.Single(m=>m.name==name);
                var d=Direction(arm);var n=new Vector2(-d.y,d.x);
                var b=WinterAdditionalTownTemplates.LocalBounds(m.prefab);
                var target=d*ends[arm]+n*(side*4.6f);
                var pivot=Quaternion.Euler(0,m.yaw,0)*Vector3.Scale(new Vector3(b.center.x,0,b.center.z),m.scale);
                m.offset=new Vector3(target.x-pivot.x,0,target.y-pivot.z);
                var near=target-n*side*(b.size.z*m.scale.z*.5f+.65f);
                lanes.Single(l=>l.name==name+"短接路").points=new[]{d*ends[arm],near};
            }
            Service("timberStore/0",0,-1);Service("saw/0",0,1);
            Service("boards/0",1,-1);Service("station/0",2,-1);Service("water/0",2,1);
            recipe.lanes=lanes.ToArray();
        }

        [MenuItem("Snowrail/聚落/将林材镇炉房改为中央锅炉")]
        public static void Apply()=>WinterTownLayoutBaker.Apply(Town,Configure,
            "林材镇紧凑布局已接入源外观，保留14户与中央锅炉。","timber-boiler");
    }
}

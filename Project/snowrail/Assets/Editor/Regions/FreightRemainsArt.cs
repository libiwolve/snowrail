using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class FreightRemainsArt
    {
        const string Folder=AtlasTraceAssets.Folder+"/FreightTerminus",Id="freight-terminus";
        public static bool Capturing{get;private set;}
        public static void RefreshHoistsAndCapture(){
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt").Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            string folder="../../美术/地区远征-旧货场尽头/"+plan.worldId;
            Capture(world,plan,Camera.main);
            foreach(string file in Directory.GetFiles(folder,"*-近处.png"))File.Copy(file,file.Replace("-近处.png","-改前.png"),true);
            var rule=world.profile.traces.rules.Single(r=>r.id==Id);
            for(int i=0;i<rule.variants.Length;i++)rule.variants[i]=Make(world.profile,i);
            EditorUtility.SetDirty(rule);AssetDatabase.SaveAssets();
            Capture(world,plan,Camera.main);
            Debug.Log("FREIGHT_HOIST_PASS world="+plan.worldId+" places="+plan.traces.Count(t=>t.ruleId==Id)+" sourceVariants="+rule.variants.Length);
        }
        public static void CaptureLatest(){
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            var world=Object.FindObjectOfType<RegionAtlasWorld>();Capture(world,JsonUtility.FromJson<RegionAtlasPlan>(world.document.text),Camera.main);
        }
        public static void InstallAndBuild(){
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var rule=AssetDatabase.LoadAssetAtPath<AtlasTraceRule>(Folder+"/Rule.asset");
            if(!rule){
                rule=ScriptableObject.CreateInstance<AtlasTraceRule>();rule.id=Id;rule.displayName="停用的支线装卸台";
                rule.condition=AtlasTraceCondition.FreightTerminus;rule.useRemainingSpace=true;rule.radius=3.4f;
                rule.maximumSlope=1.2f;rule.maximumFootprintRelief=1.4f;rule.maximumTerminalDistance=26;rule.probability=1;
                rule.settlementDistance=new Vector2(14,180);rule.railDistance=new Vector2(6,16);
                rule.scenario="这里曾把沿途物资转上铁路。装卸台已停用，棚顶缺了一半，吊链垂在空台面上；轨道在附近止步。";
                rule.explorationHooks=new[]{"faded-freight-label","loading-ledger-fragment","abandoned-weighing-scale"};
                rule.variants=new[]{Make(p,0),Make(p,1)};AssetDatabase.CreateAsset(rule,Folder+"/Rule.asset");
            }
            if(!p.traces.rules.Contains(rule)){p.traces.rules=p.traces.rules.Concat(new[]{rule}).ToArray();EditorUtility.SetDirty(p.traces);}
            AssetDatabase.SaveAssets();Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}
        }
        static GameObject Make(RegionAtlasProfile p,int variant){
            var root=new GameObject("旧装卸台-"+variant);var timber=new AtlasMesh();var iron=new AtlasMesh();var slab=new AtlasMesh();var snow=new AtlasMesh();
            void Box(AtlasMesh m,Vector3 c,Vector3 s,float yaw=0)=>m.Box(c,s,Quaternion.Euler(0,yaw,0));
            void Beam(AtlasMesh m,Vector3 a,Vector3 b,float w)=>m.Box((a+b)*.5f,new Vector3(w,w,(b-a).magnitude),Quaternion.LookRotation(b-a));
            try{
                // Empty loading platform; the missing corner and step are contained within the shared footprint.
                Box(slab,new Vector3(-.4f,.25f,-.25f),new Vector3(2.6f,.5f,2.9f));
                Box(slab,new Vector3(1.23f,.25f,-.75f),new Vector3(.65f,.5f,1.9f));
                Box(slab,new Vector3(-.65f,.12f,1.48f),new Vector3(1.4f,.24f,.55f));
                for(int i=0;i<6;i++){
                    if(i==4)continue;
                    Box(timber,new Vector3(-1.45f+i*.48f,.54f,-.2f),new Vector3(.38f,.08f,2.72f));
                }
                foreach(float x in new[]{-1.55f,1.3f}){
                    Beam(timber,new Vector3(x,.5f,-1.4f),new Vector3(x,3.1f,-1.4f),.16f);
                    Beam(timber,new Vector3(x,.5f,.8f),new Vector3(x+.1f,variant==0?1.7f:2.4f,.8f),.13f);
                }
                Beam(timber,new Vector3(-1.65f,3.12f,-1.4f),new Vector3(1.4f,3.12f,-1.4f),.19f);
                Beam(timber,new Vector3(-1.55f,2.35f,-1.4f),new Vector3(-.8f,3.1f,-1.4f),.11f);
                // A surviving half-roof, with open rafters above the rest.
                for(int i=0;i<3;i++){
                    float x=-1.35f+i*.44f;
                    Beam(timber,new Vector3(x,3.1f,-1.6f),new Vector3(x,2.85f,.6f),.09f);
                    if(i<2){Box(iron,new Vector3(x,3.12f,-.95f),new Vector3(.4f,.07f,1.15f));Box(snow,new Vector3(x,3.17f,-1),new Vector3(.36f,.045f,1.02f));}
                }
                FreightHoistGeometry.Add(iron,timber,snow,variant);
                // Old platform scale and a fallen trolley frame; neither carries cargo.
                Box(iron,new Vector3(1.75f,.1f,1.15f),new Vector3(.85f,.2f,1.15f));
                Beam(iron,new Vector3(1.85f,.2f,1.45f),new Vector3(1.85f,1.13f,1.45f),.07f);
                Box(iron,new Vector3(1.85f,1.18f,1.45f),new Vector3(.46f,.28f,.12f));
                foreach(float x in new[]{-2.25f,-1.7f})Beam(iron,new Vector3(x,.13f,-.55f),new Vector3(x,.13f,.75f),.055f);
                foreach(float z in new[]{-.4f,.2f,.65f})Beam(timber,new Vector3(-2.25f,.16f,z),new Vector3(-1.7f,.16f,z),.08f);
                Box(timber,new Vector3(.35f,.1f,2.2f),new Vector3(1.55f,.14f,.16f),variant==0?25:-18);
                Box(snow,new Vector3(-.8f,.61f,-.2f),new Vector3(.65f,.07f,1.6f));
                Box(snow,new Vector3(.8f,.55f,-1),new Vector3(.7f,.08f,.65f));
                Save(timber,"残木",AssetDatabase.LoadAssetAtPath<Material>(AtlasTraceAssets.Folder+"/WeatheredWood.mat"));
                Save(iron,"铁架",p.impact.rust);Save(slab,"旧台基",p.impact.concrete);Save(snow,"薄雪",p.landscape.snow);
                return PrefabUtility.SaveAsPrefabAsset(root,Folder+"/Freight-"+variant+".prefab");
                void Save(AtlasMesh m,string name,Material material){
                    var go=m.Build(name,root.transform,material);var mesh=go.GetComponent<MeshFilter>().sharedMesh;
                    if(mesh.vertices.Any(v=>new Vector2(v.x,v.z).magnitude>3.4f||v.y<-.001f))throw new InvalidDataException("装卸台超出占地："+name);
                    string path=Folder+"/"+variant+"-"+name+".asset";var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if(saved){
                        saved.Clear();saved.indexFormat=mesh.indexFormat;saved.vertices=mesh.vertices;saved.triangles=mesh.triangles;
                        saved.normals=mesh.normals;saved.bounds=mesh.bounds;Object.DestroyImmediate(mesh);
                        go.GetComponent<MeshFilter>().sharedMesh=saved;EditorUtility.SetDirty(saved);
                    }else AssetDatabase.CreateAsset(mesh,path);
                    var owner=go.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                }
            }finally{Object.DestroyImmediate(root);}
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            string folder="../../美术/地区远征-旧货场尽头/"+plan.worldId;Directory.CreateDirectory(folder);
            var hits=plan.traces.Where(t=>t.ruleId==Id).ToArray();File.WriteAllText(folder+"/count.txt",hits.Length.ToString());
            if(hits.Length==0)return;
            world.persist=false;world.Initialize();camera.cullingMask&=~(1<<31);
            var notes=new List<string>{plan.worldId};var roots=new Dictionary<int,GameObject>();
            try{foreach(var hit in hits){
                var leg=plan.legs.Single(l=>l.id==hit.relatedLegId);var end=leg.spur.Last();
                if(leg.End(2)!=AtlasRouteEnd.Terminus)throw new InvalidDataException("装卸台误关联断轨");
                int width=plan.cellColumns*plan.regionColumns;
                foreach(int id in hit.footprintCells){
                    int col=id%width%plan.cellColumns,row=id/width%plan.cellRows;var c=world.LoadFacts(hit.regionIndex).cells[row*plan.cellColumns+col];
                    if(c.water||c.tree||c.traceId!=hit.id||world.Field.RailDistance(plan.CellPosition(hit.regionIndex,col,row,c.height))<3)
                        throw new InvalidDataException("货场占地或铁路净空不符");
                }
                if(!RegionAtlasExploration.TryCapture(world,hit.position,5,Vector2.zero,Vector2.up,1,"freight",0,out var context,out var error))throw new InvalidDataException(error);
                var extra=AtlasTraceContext.Capture(world,context);if(extra.traces.Single(t=>t.id==hit.id).relatedLegId!=leg.id)throw new InvalidDataException("探险丢失货场线路关联");
                File.WriteAllText(folder+"/"+hit.id+"-hooks.json",JsonUtility.ToJson(extra,true));
                foreach(var region in plan.regions){
                    if(roots.ContainsKey(region.index)||world.initialRegions.Any(b=>b.index==region.index)||hit.position.x+55<region.origin.x||hit.position.x-55>region.origin.x+plan.Width||
                        hit.position.z+55<region.origin.z||hit.position.z-55>region.origin.z+plan.Depth)continue;
                    var root=new GameObject("货场取景 "+region.id);roots.Add(region.index,root);
                    var task=RegionAtlasVisuals.Build(plan,world.profile,world.LoadFacts(region.index),world.Field,root.transform);while(task.MoveNext()){}
                }
                camera.GetComponent<RegionAtlasView>().FrameSandbox(plan,world.Field,(hit.position+end)*.5f,23,true);
                RegionSceneCapture.Capture(camera,folder+"/"+leg.id+"-尽头环境.png");
                var focus=hit.position+Vector3.up;camera.orthographicSize=4.5f;camera.transform.position=focus+Quaternion.Euler(0,hit.yaw,0)*new Vector3(5,6,8);camera.transform.LookAt(focus);
                RegionSceneCapture.Capture(camera,folder+"/"+leg.id+"-近处.png");
                notes.Add(hit.id+" region="+hit.regionIndex+" rail="+hit.railDistance+" end="+AtlasTracePlanner.Horizontal(hit.position,end)+" cells="+hit.footprintCells.Length);
            }}finally{foreach(var root in roots.Values){foreach(var o in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){o.transient=false;Object.DestroyImmediate(o.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(root);}}
            File.WriteAllLines(folder+"/result.txt",notes);
        }
    }
}

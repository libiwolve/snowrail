using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
namespace Snowrail.ArtTools.Regions
{
    public static class ReportSceneCapture
    {
        public static bool OnlyReports{get;private set;}
        const string Folder=RegionAtlasScene.Art+"/RouteReports";
        public static void InstallAndBuild(){
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var cfg=AssetDatabase.LoadAssetAtPath<AtlasReportProfile>(Folder+"/Settings.asset");
            if(!cfg){
                cfg=ScriptableObject.CreateInstance<AtlasReportProfile>();var root=new GameObject("旧养路记录亭");
                try{
                    var wood=new AtlasMesh();var metal=new AtlasMesh();var snow=new AtlasMesh();var paper=new AtlasMesh();
                    foreach(float x in new[]{-1.1f,1.1f})wood.Box(new Vector3(x,1,-.35f),new Vector3(.14f,2,.14f),Quaternion.identity);
                    wood.Box(new Vector3(0,1.2f,-.35f),new Vector3(2.3f,1.25f,.14f),Quaternion.identity);
                    wood.Box(new Vector3(0,2.1f,-.25f),new Vector3(2.65f,.12f,1.2f),Quaternion.Euler(-9,0,0));
                    snow.Box(new Vector3(.15f,2.18f,-.28f),new Vector3(2.1f,.08f,1.05f),Quaternion.Euler(-9,0,0));
                    paper.Box(new Vector3(-.2f,1.3f,-.255f),new Vector3(1.55f,.83f,.025f),Quaternion.identity);
                    // A simple fork sketch on a sheet, no global route state exposed before reading.
                    metal.Box(new Vector3(-.45f,1.2f,-.23f),new Vector3(.035f,.55f,.02f),Quaternion.identity);
                    foreach(float side in new[]{-1f,1f})metal.Box(new Vector3(-.45f+side*.18f,1.53f,-.23f),new Vector3(.035f,.43f,.02f),Quaternion.Euler(0,0,-side*45));
                    metal.Box(new Vector3(.8f,.4f,.25f),new Vector3(.6f,.75f,.55f),Quaternion.identity);
                    wood.Box(new Vector3(-.7f,.23f,.45f),new Vector3(.7f,.4f,.65f),Quaternion.Euler(0,15,0));
                    snow.Box(new Vector3(-.7f,.47f,.45f),new Vector3(.62f,.05f,.6f),Quaternion.Euler(0,15,0));
                    var note=new Material(Shader.Find("Universal Render Pipeline/Lit"));note.SetColor("_BaseColor",new Color(.63f,.60f,.48f));AssetDatabase.CreateAsset(note,Folder+"/OldPaper.mat");
                    Save(wood,"Timber",p.landscape.timber);Save(metal,"Iron",p.landscape.railSteel);Save(snow,"Snow",p.landscape.snow);Save(paper,"Paper",note);
                    cfg.shelter=PrefabUtility.SaveAsPrefabAsset(root,Folder+"/MaintenanceRecord.prefab");
                    void Save(AtlasMesh mesh,string name,Material mat){var g=mesh.Build(name,root.transform,mat);AssetDatabase.CreateAsset(g.GetComponent<MeshFilter>().sharedMesh,Folder+"/"+name+".asset");UnityEngine.Object.DestroyImmediate(g.GetComponent<AtlasGeneratedMeshOwner>());}
                }finally{UnityEngine.Object.DestroyImmediate(root);}
                AssetDatabase.CreateAsset(cfg,Folder+"/Settings.asset");
            }
            p.reports=cfg;EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
            OnlyReports=true;try{RegionAtlasScene.Build();}finally{OnlyReports=false;}
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            if(plan.reports.Length==0)throw new InvalidOperationException("没有可安全摆放的养路记录亭。");
            var report=plan.reports.FirstOrDefault(r=>world.initialRegions.Any(b=>b.index==r.regionIndex))??plan.reports[0];
            GameObject preview=null;
            if(!world.initialRegions.Any(b=>b.index==report.regionIndex)){
                var field=new RegionAtlasField(plan,world.profile);preview=new GameObject("记录亭后续地区预览");
                var build=RegionAtlasVisuals.Build(plan,world.profile,field.Generate(report.regionIndex),field,preview.transform);while(build.MoveNext()){}
            }
            string folder="../../美术/地区远征-路况记录/"+plan.worldId;Directory.CreateDirectory(folder);
            var position=camera.transform.position;var rotation=camera.transform.rotation;float size=camera.orthographicSize;
            try{
                RegionSceneCapture.Frame(camera,report.position,6);RegionSceneCapture.Capture(camera,Path.Combine(folder,"01-养路记录亭.png"));
                RegionSceneCapture.Frame(camera,Vector3.Lerp(plan.legs[report.legIndex].fork,report.position,.5f),24);RegionSceneCapture.Capture(camera,Path.Combine(folder,"02-岔口前的线索.png"));
            }finally{camera.transform.SetPositionAndRotation(position,rotation);camera.orthographicSize=size;if(preview)UnityEngine.Object.DestroyImmediate(preview);}
            world.persist=false;world.Initialize();world.Memory.knownRoutes.Clear();
            foreach(var r in plan.reports){
                Require(AtlasRouteIntel.Nearby(world,r.railPosition,true,false)?.id==r.id,"停车读取范围没有覆盖实际铁路");
                Require(!AtlasRouteIntel.Read(world,r.id,r.railPosition,false,false),"行车中不应读取记录");
                Require(!AtlasRouteIntel.Read(world,r.id,r.railPosition,true,true),"折返条件错误");
                Require(!AtlasRouteIntel.Read(world,r.id,r.railPosition+Vector3.up*100,true,false),"远程读取未拒绝");
                int count=world.Memory.knownRoutes.Count;
                Require(AtlasRouteIntel.Read(world,r.id,r.railPosition,true,false),"本地读取失败");
                Require(world.Memory.knownRoutes.Count==count+1&&world.KnowsRoute(r.legIndex,r.choice),"记录不应一次揭晓全部方向");
                Require(AtlasRouteIntel.Read(world,r.id,r.railPosition,true,false)&&world.Memory.knownRoutes.Count==count+1,"重复阅读改变知识");
                var field=world.Field;foreach(int id in r.footprint){int width=plan.regionColumns*plan.cellColumns;int rr=id/width,cc=id%width;
                    var cell=field.Sample(r.regionIndex,cc%plan.cellColumns,rr%plan.cellRows);
                    Require(!cell.water&&!cell.tree&&cell.reportId==r.id,"记录亭占地/水树冲突");}
            }
            var memory=JsonUtility.FromJson<AtlasJourneyMemory>(JsonUtility.ToJson(world.Memory));Require(memory.knownRoutes.SequenceEqual(world.Memory.knownRoutes),"记录知识JSON保存不一致");
            Require(RegionAtlasExploration.TryCapture(world,report.position,4,Vector2.zero,Vector2.up,1,"route-report",0,out var area,out var error),error);
            Require(area.Area.Places.Any(p=>p.PlaceId==plan.worldId+"/"+report.id),"探索快照缺记录亭");
            File.WriteAllText(Path.Combine(folder,"area.json"),area.ToJson(true));
            File.WriteAllText(Path.Combine(folder,"reports.txt"),string.Join("\n\n",plan.reports.Select(r=>r.id+" @ "+r.position+"\n"+AtlasRouteIntel.Text(plan,r))));
            File.WriteAllText(Path.Combine(folder,"result.txt"),$"world={plan.worldId}; reportCount={plan.reports.Length}; PASS: paused/local/forward read gate, one-branch knowledge, repeat read, memory JSON, shared footprint and exploration context. No convoy run or NPC/occupation implementation.");
        }
        static void Require(bool pass,string reason){if(!pass)throw new InvalidDataException(reason);}
    }
}

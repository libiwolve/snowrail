using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class OverpassCapture
    {
        public static bool Capturing{get;private set;}
        public static void CaptureLatest(){
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            var world=Object.FindObjectOfType<RegionAtlasWorld>();
            Capture(world,JsonUtility.FromJson<RegionAtlasPlan>(world.document.text),Camera.main);
        }
        public static void InstallAndBuild(){
            const string folder=RegionAtlasScene.Art+"/Overpasses";
            Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);
            var cfg=AssetDatabase.LoadAssetAtPath<AtlasOverpassProfile>(folder+"/Settings.asset");
            if(!cfg){cfg=ScriptableObject.CreateInstance<AtlasOverpassProfile>();cfg.steel=p.bridges.steel;cfg.concrete=p.bridges.concrete;AssetDatabase.CreateAsset(cfg,folder+"/Settings.asset");}
            p.overpasses=cfg;EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
            Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            world.persist=false;world.Initialize();camera.cullingMask&=~(1<<31);
            string folder="../../美术/地区远征-跨线桥/"+plan.worldId;Directory.CreateDirectory(folder);
            var lines=plan.RailLines().ToArray();
            var notes=new System.Collections.Generic.List<string>{plan.worldId,"count="+plan.overpasses.Length};
            foreach(var crossing in plan.overpasses){
                if(crossing.clearance<world.profile.overpasses.minimumClearance)throw new InvalidDataException("跨线桥净空不足");
                if(!RegionAtlasExploration.TryCapture(world,crossing.upperCenter,1,Vector2.zero,Vector2.up,1,"overpass",0,out var upper,out string error)||
                    !upper.Area.Rejection.Contains("Bridge")||upper.Area.RequestedWorld!=crossing.upperCenter)throw new InvalidDataException("桥上请求未拒绝或被移动："+error);
                if(!RegionAtlasExploration.TryCapture(world,crossing.lowerCenter,1,Vector2.zero,Vector2.up,1,"overpass",0,out var lower,out error)||
                    lower.Area.Rejection.Contains("Bridge"))throw new InvalidDataException("桥下被误认为桥面："+error);
                foreach(var p in crossing.upperPath){
                    var actual=AtlasRailGeometry.At(lines[crossing.upperLine],RegionAtlasPlan.ClosestArc(lines[crossing.upperLine],p));
                    if(Vector3.Distance(p,actual)>.01f)throw new InvalidDataException("桥面脱离权威铁路");
                }
                GameObject temp=null;
                try{
                    var root=world.initialRegions.FirstOrDefault(r=>r.index==crossing.regionIndex)?.visual;
                    if(!root){root=temp=new GameObject("跨线桥临时地区");var build=RegionAtlasVisuals.Build(plan,world.profile,world.LoadFacts(crossing.regionIndex),world.Field,root.transform);while(build.MoveNext()){}}
                    if(!root.transform.Find("跨线桥 ["+crossing.id+"]"))throw new InvalidDataException("跨线桥未落地");
                    camera.GetComponent<RegionAtlasView>().FrameSandbox(plan,world.Field,crossing.upperCenter,20,true);
                    RegionSceneCapture.Capture(camera,folder+"/"+crossing.id+"-环境.png");
                    var p=crossing.lowerCenter+Vector3.up*.35f;
                    var direction=crossing.upperPath.Last()-crossing.upperPath.First();direction.y=0;direction.Normalize();
                    camera.orthographic=true;camera.orthographicSize=4;
                    camera.transform.position=p+Vector3.Cross(Vector3.up,direction)*9+direction*4+Vector3.up*4.5f;camera.transform.LookAt(p);
                    RegionSceneCapture.Capture(camera,folder+"/"+crossing.id+"-近处.png");
                    notes.Add(crossing.id+" region="+crossing.regionIndex+" conservativeClearance="+crossing.clearance+" deckDepth="+crossing.deckDepth);
                }finally{if(temp){foreach(var owner in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(temp);}}
            }
            notes.Add("Existing route geometry unchanged; static in-world capture, deck/lower-track clearance samples and height-aware exploration rejection. No new junction, route, collision system or full train replay.");
            File.WriteAllLines(folder+"/result.txt",notes);Debug.Log("OVERPASS_SCENE_PASS "+folder+" count="+plan.overpasses.Length);
        }
    }
}

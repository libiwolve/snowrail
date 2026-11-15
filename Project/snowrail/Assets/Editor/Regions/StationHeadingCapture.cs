using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class StationHeadingCapture
    {
        public static bool Capturing{get;private set;}
        const string Folder="../../美术/地区远征-站口方向";
        public static void Build(){
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var old=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            Take(world,old,Camera.main,Folder+"/之前");
            BuildCurrent();
        }
        public static void BuildCurrent(){
            Capturing=true;try{RegionAtlasScene.Build();}finally{Capturing=false;}
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            var notes=StationHeadingCheck.Validate(plan,world.profile.routeRules.reversalAngle);
            if(!plan.legs.Any(l=>l.northBreak>=0||l.southBreak>=0)||plan.impacts.Length==0||plan.sanctuaries.Length==0||plan.springs.Length==0)
                throw new InvalidDataException("新线路丢失既有阻断/稀有地标");
            string folder=Folder+"/"+plan.worldId;Take(world,plan,camera,folder);
            notes.Add("Actual regenerated map; station/junction heading continuity and settlement clearance passed. Existing blocked routes and three landmark categories retained. Static images, not a full journey replay.");
            File.WriteAllLines(folder+"/result.txt",notes);Debug.Log("STATION_HEADING_SCENE_PASS "+folder);
        }
        static void Take(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera,string folder){
            Directory.CreateDirectory(folder);world.persist=false;world.Initialize();camera.cullingMask&=~(1<<31);
            var stops=new[]{plan.sites.Single(s=>s.id==plan.legs[1].northSiteId).railPosition,plan.legs[2].fork};
            for(int k=0;k<stops.Length;k++){
                var roots=new List<GameObject>();var focus=stops[k];
                try{
                    foreach(var r in plan.regions){
                        if(world.initialRegions.Any(b=>b.index==r.index)||focus.x+90<r.origin.x||focus.x-90>r.origin.x+plan.Width||focus.z+90<r.origin.z||focus.z-90>r.origin.z+plan.Depth)continue;
                        var root=new GameObject("站口方向临时取景 "+r.id);roots.Add(root);
                        var build=RegionAtlasVisuals.Build(plan,world.profile,world.LoadFacts(r.index),world.Field,root.transform);while(build.MoveNext()){}
                    }
                    RegionSceneCapture.Frame(camera,focus,k==0?23:27);
                    RegionSceneCapture.Capture(camera,folder+"/"+(k==0?"途经站口":"第三段岔口")+".png");
                }finally{
                    foreach(var root in roots){foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                        owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);
                    }Object.DestroyImmediate(root);}
                }
            }
        }
    }
}

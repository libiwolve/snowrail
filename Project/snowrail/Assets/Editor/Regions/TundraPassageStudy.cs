using System;
using System.IO;
using Snowrail.Map.Regions;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class TundraPassageStudy
    {
        public const string Output="../../美术/地区远征-苔原到雪松林";
        public static void Before()=>Capture("before");
        public static void After()=>Capture("after");
        public static void Install(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台接入。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            world.profile.scenery.Validate(plan.nature.biomeNames.Length);
            var field=new RegionAtlasField(plan,world.profile);var lines=new System.Collections.Generic.List<string>{plan.worldId};
            string scene=UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().path;
            foreach(var entry in world.initialRegions){
                if(entry.visual.transform.Find(AtlasTundraScrub.Name))throw new InvalidOperationException("已保存过低枝："+entry.index);
                var data=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);int count=0;
                foreach(var c in data.cells)if(AtlasTundraScrub.At(plan,world.profile,data,field,c))count++;
                var root=AtlasTundraScrub.Build(plan,world.profile,data,field,entry.visual.transform);lines.Add(entry.index+" clusters="+count);
                if(!root)continue;
                foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                    var mesh=owner.GetComponent<MeshFilter>().sharedMesh;
                    string path=System.IO.Path.GetDirectoryName(scene)+"/tundra-"+entry.index+"-"+owner.name+".asset";
                    if(UnityEditor.AssetDatabase.LoadMainAssetAtPath(path))throw new IOException("已有网格："+path);
                    UnityEditor.AssetDatabase.CreateAsset(mesh,path);owner.transient=false;
                }
            }
            UnityEditor.AssetDatabase.SaveAssets();
            if(!UnityEditor.SceneManagement.EditorSceneManager.SaveScene(UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene()))throw new IOException("低枝保存失败。");
            File.WriteAllLines(Output+"/installed.txt",lines);
            Capture("after");Debug.Log("TUNDRA_SCRUB_INSTALLED "+plan.worldId);
        }
        public static void Review(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台核对。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var field=new RegionAtlasField(plan,world.profile);var notes=new System.Collections.Generic.List<string>{plan.worldId};
            foreach(var entry in world.initialRegions){
                var data=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);var saved=entry.visual.transform.Find(AtlasTundraScrub.Name);
                var temp=new GameObject("低枝源检查");try{
                    var fresh=AtlasTundraScrub.Build(plan,world.profile,data,field,temp.transform);
                    if((saved==null)!=(fresh==null))throw new InvalidDataException("低枝源与场景存在性不符。");
                    if(!fresh)continue;
                    foreach(var mf in fresh.GetComponentsInChildren<MeshFilter>()){
                        var original=saved.Find(mf.name).GetComponent<MeshFilter>().sharedMesh;
                        if(!UnityEditor.AssetDatabase.Contains(original)||!System.Linq.Enumerable.SequenceEqual(original.vertices,mf.sharedMesh.vertices)||
                           !System.Linq.Enumerable.SequenceEqual(original.triangles,mf.sharedMesh.triangles))throw new InvalidDataException("保存的低枝与源网格不一致。");
                    }
                    notes.Add(entry.index+" saved meshes equal source");
                }finally{foreach(var o in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){o.transient=false;Object.DestroyImmediate(o.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(temp);}
            }
            File.WriteAllLines(Output+"/review.txt",notes);Debug.Log("TUNDRA_SCRUB_SOURCE_VERIFIED");
        }
        static void Capture(string prefix){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供局部取景。");
            Directory.CreateDirectory(Output);CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var profile=world.profile;
            var route=AtlasNetworkNavigation.Build(plan.railNetwork,WaysidePassageRide.ForestryPass(plan,profile),profile.routeRules.stopBeforeGap).points;
            var journey=Object.FindObjectOfType<RegionAtlasJourney>();var view=Object.FindObjectOfType<RegionAtlasView>();
            var map=view.mapCamera;var window=view.windowCamera;map.cullingMask&=~(1<<31);window.aspect=16f/9;
            var spline=new Snowrail.Train.TrainRailSpline(route,1,1,0,0,0);
            float[] arcs={340.55f,356.89f,374.55f,408.34f};
            for(int i=0;i<arcs.Length;i++){
                for(int c=0;c<journey.cars.Length;c++){var arc=arcs[i]-c*journey.spacing;
                    var front=spline.PositionAt(arc+journey.bogieHalf);var back=spline.PositionAt(arc-journey.bogieHalf);
                    var dir=front-back;
                    journey.cars[c].SetPositionAndRotation((front+back)*.5f,Quaternion.LookRotation(dir));}
                var head=journey.cars[0];RegionSceneCapture.Frame(map,head.position,view.nearSize);RegionAtlasView.WindowPose(head.position,head.rotation,out var eye,out var look);
                window.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look));
                if(i==0){RegionSceneCapture.Capture(map,Output+"/warm-map.png");RegionSceneCapture.Capture(window,Output+"/warm-window.png");}
                RegionSceneCapture.Capture(map,Output+"/"+prefix+"-map-"+i+".png");RegionSceneCapture.Capture(window,Output+"/"+prefix+"-window-"+i+".png");
            }
            Debug.Log("TUNDRA_PASSAGE_CAPTURE "+prefix+" "+plan.worldId);
        }
    }
}

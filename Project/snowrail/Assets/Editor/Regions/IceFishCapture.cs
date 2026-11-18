using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class IceFishCapture
    {
        public static void RepairSavedIceWalls(){
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt").Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);int fixedFaces=0;
            // Update just the saved ice-hole walls after correcting their inward-facing winding.
            foreach(var mf in world.GetComponentsInChildren<MeshFilter>(true)){
                if(mf.name!="六边凿冰断面")continue;
                var mesh=mf.sharedMesh;var triangles=mesh.triangles;var vertices=mesh.vertices;
                for(int i=0;i<triangles.Length;i+=3){
                    var a=vertices[triangles[i]];var b=vertices[triangles[i+1]];var c=vertices[triangles[i+2]];var mid=(a+b+c)/3;
                    var hole=plan.iceFishing.OrderBy(f=>AtlasTracePlanner.Horizontal(f.position,mid)).First();
                    if(Vector3.Dot(Vector3.Cross(b-a,c-a),hole.position-mid)>=0)continue;
                    int tmp=triangles[i];triangles[i]=triangles[i+1];triangles[i+1]=tmp;fixedFaces++;
                }
                mesh.triangles=triangles;mesh.RecalculateNormals();UnityEditor.EditorUtility.SetDirty(mesh);
            }
            UnityEditor.AssetDatabase.SaveAssets();Debug.Log("ICE_WALL_REFRESH faces="+fixedFaces);
            Capture(world,plan,Camera.main);
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            world.persist=false;world.Initialize();camera.cullingMask&=~(1<<31);
            if(plan.iceFishing.Length==0)throw new InvalidDataException("本次没有合适的冰岸作业点。");
            string folder="../../美术/地区远征-冰岸捕鱼/"+plan.worldId;Directory.CreateDirectory(folder);
            var roots=new Dictionary<int,GameObject>();
            try{foreach(var f in plan.iceFishing){
                int width=plan.regionColumns*plan.cellColumns;
                var cell=world.LoadFacts(f.regionIndex).cells[f.centerCell/width%plan.cellRows*plan.cellColumns+f.centerCell%width%plan.cellColumns];
                if(!cell.frozen||!cell.water||cell.river||cell.natureCell!=f.sourceCell||
                    AtlasFalloutRules.Closure(plan,f.siteId)!=null)throw new InvalidDataException("捕鱼位置不符合冻结湖水或聚落供给状态。");
                var site=plan.sites.Single(s=>s.id==f.siteId);
                if(!site.resourceSources.Contains(f.fishSource))throw new InvalidDataException("捕鱼工具未关联已有资源潜力。");
                if(!AtlasExplorationBundle.TryCapture(world,f.position,4,Vector2.zero,Vector2.up,1,"ice-fishing",0,out var bundle,out string error)||
                    bundle.context.MapEntrySuitable||!bundle.context.Area.Places.Any(v=>v.PlaceId==plan.worldId+"/"+f.id))
                    throw new InvalidDataException("凿冰孔的探险地点或拒绝下车语义不一致："+error);
                File.WriteAllText(folder+"/"+f.id+"-context.json",bundle.ToJson(true));
                foreach(var region in plan.regions){
                    if(roots.ContainsKey(region.index)||world.initialRegions.Any(v=>v.index==region.index)||
                        f.position.x+50<region.origin.x||f.position.x-50>region.origin.x+plan.Width||
                        f.position.z+50<region.origin.z||f.position.z-50>region.origin.z+plan.Depth)continue;
                    var root=new GameObject("冰岸临时取景");roots.Add(region.index,root);
                    var build=RegionAtlasVisuals.Build(plan,world.profile,world.LoadFacts(region.index),world.Field,root.transform);while(build.MoveNext()){}
                }
                var q=Quaternion.Euler(0,f.yaw,0);var focus=f.position+Vector3.up*.16f;camera.orthographic=true;camera.orthographicSize=2.7f;
                camera.transform.position=focus+q*new Vector3(-4,6,-6);camera.transform.LookAt(focus);
                RegionSceneCapture.Capture(camera,folder+"/"+f.id+"-冰孔.png");
                camera.GetComponent<RegionAtlasView>().FrameSandbox(plan,world.Field,(f.position+site.position)*.5f,Mathf.Max(12,Vector3.Distance(f.position,site.position)*.65f),true);
                RegionSceneCapture.Capture(camera,folder+"/"+f.id+"-聚落冰岸.png");
            }}finally{foreach(var root in roots.Values){foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(root);}}
            Debug.Log("ICE_FISH_PASS "+plan.worldId+" places="+plan.iceFishing.Length);
            File.WriteAllText(folder+"/result.txt",plan.worldId+"\n"+string.Join("\n",plan.iceFishing.Select(f=>f.id+" site="+f.siteId+" region="+f.regionIndex+" fishSource="+f.fishSource)));
        }
    }
}

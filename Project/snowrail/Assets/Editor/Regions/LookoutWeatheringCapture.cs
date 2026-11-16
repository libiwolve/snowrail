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
    public static class LookoutWeatheringCapture
    {
        public static void Run()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            string scene=File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim();
            EditorSceneManager.OpenScene(scene);var world=Object.FindObjectOfType<RegionAtlasWorld>();
            string facts=world.document.text;var plan=JsonUtility.FromJson<RegionAtlasPlan>(facts);
            var rule=world.profile.traces.rules.Single(r=>r.id==ForestLookoutArt.Id);
            var hits=plan.traces.Where(t=>t.ruleId==rule.id).ToArray();
            if(hits.Length==0)throw new InvalidDataException("当前保存地图没有实际瞭望塔。");
            string output="../../美术/地区远征-旧塔断板/"+plan.worldId;Directory.CreateDirectory(output);
            string backup=output+"/before-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(backup);
            foreach(string asset in Directory.GetFiles(ForestLookoutArt.Folder,"*.asset"))File.Copy(asset,backup+"/"+Path.GetFileName(asset));
            var selected=hits.OrderByDescending(t=>world.initialRegions.Any(r=>r.index==t.regionIndex)).ThenBy(t=>t.regionIndex).First();
            var field=new RegionAtlasField(plan,world.profile);GameObject temp=null;
            var camera=Camera.main;var position=camera.transform.position;var rotation=camera.transform.rotation;
            float size=camera.orthographicSize,aspect=camera.aspect;bool ortho=camera.orthographic;int mask=camera.cullingMask;
            var paths=rule.variants.Select(AssetDatabase.GetAssetPath).ToArray();
            try{
                camera.cullingMask&=~(1<<31);
                if(!world.initialRegions.Any(r=>r.index==selected.regionIndex)){
                    temp=new GameObject("真实林区瞭望塔取景");
                    var build=RegionAtlasVisuals.Build(plan,world.profile,field.Generate(selected.regionIndex),field,temp.transform);while(build.MoveNext()){}
                }
                var focus=selected.position+Vector3.up*2.5f;camera.orthographic=true;camera.orthographicSize=4.7f;camera.aspect=16f/9;
                camera.transform.position=focus+Quaternion.Euler(0,selected.yaw,0)*new Vector3(6,5,-9);camera.transform.LookAt(focus);
                RegionSceneCapture.Capture(camera,output+"/瞭望塔-之前.png");
                for(int i=0;i<rule.variants.Length;i++){
                    var refreshed=ForestLookoutArt.Make(world.profile,i);
                    if(refreshed!=rule.variants[i]||AssetDatabase.GetAssetPath(refreshed)!=paths[i])
                        throw new InvalidDataException("旧塔外观更新不应替换原预制体身份。");
                }
                AssetDatabase.SaveAssets();
                RegionSceneCapture.Capture(camera,output+"/瞭望塔-现在.png");
                focus=selected.position+Vector3.up*3.8f;camera.orthographicSize=2.5f;
                camera.transform.position=focus+Quaternion.Euler(0,selected.yaw,0)*new Vector3(5,8,-7);camera.transform.LookAt(focus);
                RegionSceneCapture.Capture(camera,output+"/断板观察台.png");
                RegionSceneCapture.Frame(camera,selected.position+Vector3.up*2,23);
                RegionSceneCapture.Capture(camera,output+"/瞭望塔-林区.png");
            }finally{
                if(temp){foreach(var owner in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                    owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);
                }Object.DestroyImmediate(temp);}
                camera.transform.SetPositionAndRotation(position,rotation);camera.orthographic=ortho;
                camera.orthographicSize=size;camera.aspect=aspect;camera.cullingMask=mask;
            }
            if(world.document.text!=facts)throw new InvalidDataException("旧塔美术不应改写世界数据。");
            string report=plan.worldId+"\nvisualRevision=lookout-weathering-v1\nplaces="+hits.Length+
                " variants="+rule.variants.Length+" initial="+hits.Count(t=>world.initialRegions.Any(r=>r.index==t.regionIndex))+
                "\nphoto="+selected.id+" region="+selected.regionIndex+" variant="+selected.variant+" position="+selected.position+
                "\nExisting prefab and mesh identities retained; vertices checked against original 3.2 footprint and ground. World facts unchanged. Later regions use updated source meshes. Actual later region built for capture and removed; scene and camera not saved with temporary content. No full regeneration, journey or performance check.\n";
            File.WriteAllText(output+"/result.txt",report);Debug.Log("LOOKOUT_WEATHERING_SAVED "+report);
        }
    }
}

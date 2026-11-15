using System;
using System.IO;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class SealedPumpCapture
    {
        public static void CaptureLatest()
        {
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt").Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;world.Initialize();
            var plan=world.Plan;string original=JsonUtility.ToJson(plan),memory=JsonUtility.ToJson(world.Memory);
            var closure=plan.fallout.closures.Single(c=>c.hasMarker&&c.waterUnsafe);
            if(world.initialRegions.Any(r=>r.index==closure.markerRegion))throw new InvalidDataException("取水口已在保存场景内，需要明确更新本地模型。");
            var root=new GameObject("封闭手泵地区临时取景");var previous=new GameObject("原简易取水口");
            bool detailed=world.profile.fallout.detailedIntake;
            try{
                var build=RegionAtlasVisuals.Build(plan,world.profile,world.LoadFacts(closure.markerRegion),world.Field,root.transform);while(build.MoveNext()){}
                var pump=root.transform.Find("封闭的取水口 ["+closure.siteId+"]");
                if(!pump)throw new InvalidDataException("实际地区缺少封闭取水口。");
                foreach(var mesh in pump.GetComponentsInChildren<MeshFilter>())foreach(var v in mesh.sharedMesh.vertices)
                    if(new Vector2(v.x,v.z).magnitude>.87f)throw new InvalidDataException("取水模型越出原单格干岸范围。");
                world.profile.fallout.detailedIntake=false;AtlasFalloutView.Build(plan,world.profile,closure.markerRegion,previous.transform);world.profile.fallout.detailedIntake=detailed;
                previous.SetActive(false);
                var camera=Camera.main;camera.cullingMask&=~(1<<31);camera.orthographic=true;camera.orthographicSize=1.25f;
                var focus=closure.marker+Vector3.up*.6f;
                camera.transform.position=focus+Quaternion.Euler(0,closure.yaw,0)*new Vector3(2.4f,2.5f,-4);camera.transform.LookAt(focus);
                string folder="../../美术/地区远征-封闭手泵/"+plan.worldId;Directory.CreateDirectory(folder);
                RegionSceneCapture.Capture(camera,folder+"/01-手摇泵-之后.png");
                pump.gameObject.SetActive(false);previous.SetActive(true);RegionSceneCapture.Capture(camera,folder+"/01-手摇泵-之前.png");
                pump.gameObject.SetActive(true);previous.SetActive(false);
                RegionSceneCapture.Frame(camera,closure.marker,16);RegionSceneCapture.Capture(camera,folder+"/02-冰岸取水口.png");
                if(!AtlasExplorationBundle.TryCapture(world,closure.marker,8,Vector2.zero,Vector2.up,1,"sealed-pump",0,out var bundle,out string error))throw new InvalidDataException(error);
                if(!bundle.fallout.supplyClosures.Any(c=>c.siteId==closure.siteId&&c.waterUnsafe))throw new InvalidDataException("取水口没有同源供给失效记录。");
                if(original!=JsonUtility.ToJson(plan)||memory!=JsonUtility.ToJson(world.Memory))throw new InvalidDataException("外观取景修改了世界/探索知识。");
                File.WriteAllText(folder+"/fallout-context.json",JsonUtility.ToJson(bundle.fallout,true));
                File.WriteAllText(folder+"/result.txt",plan.worldId+"\n"+closure.siteId+" region="+closure.markerRegion+" waterSource="+closure.intake+
                    "\nPASS: four meshes within original dry-bank cell; actual closure and supply status captured; world and exploration memory unchanged; no new place, water source or reward.");
                Debug.Log("SEALED_PUMP_PASS "+folder);
            }finally{
                world.profile.fallout.detailedIntake=detailed;
                foreach(var container in new[]{root,previous}){
                    foreach(var owner in container.GetComponentsInChildren<AtlasGeneratedMeshOwner>(true)){
                        owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);
                    }
                    Object.DestroyImmediate(container);
                }
            }
        }
    }
}

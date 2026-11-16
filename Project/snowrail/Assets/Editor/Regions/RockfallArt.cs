using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class RockfallArt
    {
        const string Output="../../美术/地区远征-山坡落石";
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台制作。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var hazard=plan.railNetwork.hazards.Single(h=>h.kind==AtlasNetworkHazardKind.Landslide);
            if(world.initialRegions.Any(r=>r.index==hazard.regionIndex))throw new InvalidDataException("本工具用于后续地区塌方，不能冒充已保存实例更新。");
            var root=new GameObject("塌方现场取景");Directory.CreateDirectory(Output);
            try{
                var field=new RegionAtlasField(plan,p);var data=field.Generate(hazard.regionIndex);
                p.routeDamage.irregularRockfall=false;
                var build=RegionAtlasVisuals.Build(plan,p,data,field,root.transform);while(build.MoveNext()){}
                var camera=Camera.main;camera.cullingMask&=~(1<<31);camera.aspect=16f/9;
                RegionSceneCapture.Frame(camera,hazard.position,17);RegionSceneCapture.Capture(camera,Output+"/before.png");
                foreach(string name in new[]{"运输网络 · 断口两侧撕裂钢轨","运输网络 · 断枕残片","运输网络 · 坍塌岩块与残桥墩","塌方石上的残雪"}){
                    var old=root.transform.Find(name);if(!old)continue;
                    foreach(var owner in old.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}
                    Object.DestroyImmediate(old.gameObject);
                }
                p.routeDamage.irregularRockfall=true;AtlasNetworkRemains.Build(plan,p,hazard.regionIndex,field,root.transform);
                RegionSceneCapture.Capture(camera,Output+"/after.png");
                var edge=plan.railNetwork.edges.Single(e=>e.id==hazard.edgeId);
                var a=AtlasRailGeometry.At(edge.points,hazard.fromArc);var b=AtlasRailGeometry.At(edge.points,hazard.toArc);
                var along=(b-a).normalized;var right=Vector3.Cross(Vector3.up,along).normalized;
                camera.orthographicSize=12;camera.transform.position=hazard.position+right*18-along*18+Vector3.up*18;
                camera.transform.LookAt(hazard.position+Vector3.up*.3f);RegionSceneCapture.Capture(camera,Output+"/close.png");
                EditorUtility.SetDirty(p.routeDamage);AssetDatabase.SaveAssets();
                File.WriteAllText(Output+"/result.txt",plan.worldId+"\n"+AssetDatabase.GetAssetPath(p.routeDamage)+"\n"+hazard.id+" "+hazard.edgeId+" region="+hazard.regionIndex+
                    "\nOriginal gap="+(hazard.toArc-hazard.fromArc)+". Saved facts and current scene untouched. One later region built for pictures; source rockfall appearance enabled. No vehicle or gameplay changes.");
                Debug.Log("ROCKFALL_ART_SAVED "+plan.worldId);
            }finally{
                foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}
                Object.DestroyImmediate(root);
            }
        }
    }
}

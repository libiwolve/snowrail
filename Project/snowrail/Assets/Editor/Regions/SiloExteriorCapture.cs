using System;
using System.IO;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class SiloExteriorCapture
    {
        public static void RefreshAndCapture()
        {
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt").Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var impact=plan.impacts.Single();
            if(world.initialRegions.Any(r=>r.index==impact.regionIndex))
                throw new InvalidDataException("军事遗址已在保存场景内，需要显式同步保存模型。");
            world.persist=false;world.Initialize();
            var facts=world.LoadFacts(impact.regionIndex);
            var camera=Camera.main;var position=camera.transform.position;var rotation=camera.transform.rotation;
            float size=camera.orthographicSize;int mask=camera.cullingMask;
            string folder="../../美术/地区远征-井盖辨识/"+plan.worldId;Directory.CreateDirectory(folder);
            string originalFacts=JsonUtility.ToJson(facts),originalPlan=world.document.text;
            camera.cullingMask&=~(1<<31);
            try{
                Capture("之前");SiloExteriorArt.RefreshExterior();Capture("之后");
                if(originalFacts!=JsonUtility.ToJson(facts)||originalPlan!=world.document.text)
                    throw new InvalidDataException("纯模型更新意外改写世界事实。");
                var meshes=world.profile.impact.siloExterior.GetComponentsInChildren<MeshFilter>();
                if(meshes.Length!=5)throw new InvalidDataException("军事井口源模型缺件。");
                foreach(var filter in meshes)foreach(var vertex in filter.sharedMesh.vertices)
                    if(new Vector2(vertex.x,vertex.z).magnitude>4.8f)
                        throw new InvalidDataException("井口外观超出原占地。");
                File.WriteAllText(folder+"/result.txt",plan.worldId+"\n"+impact.id+
                    "\nPASS: same saved facts and camera; five source meshes; original 4.8 radius retained. Source art only, no regeneration or saved scene changes.");
                Debug.Log("SILO_EXTERIOR_PASS "+folder);
            }finally{camera.transform.SetPositionAndRotation(position,rotation);camera.orthographicSize=size;camera.cullingMask=mask;}

            void Capture(string suffix)
            {
                var root=new GameObject("军事井口临时取景");
                try{
                    var build=RegionAtlasVisuals.Build(plan,world.profile,facts,world.Field,root.transform);
                    while(build.MoveNext()){}
                    RegionSceneCapture.Frame(camera,impact.basePosition+Vector3.up,5);
                    RegionSceneCapture.Capture(camera,folder+"/01-井口-"+suffix+".png");
                    RegionSceneCapture.Frame(camera,impact.basePosition,25);
                    RegionSceneCapture.Capture(camera,folder+"/02-沙盘距离-"+suffix+".png");
                }finally{
                    foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                        owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);
                    }
                    Object.DestroyImmediate(root);
                }
            }
        }
    }
}

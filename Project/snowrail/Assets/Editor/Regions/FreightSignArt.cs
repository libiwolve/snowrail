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
    public static class FreightSignArt
    {
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台美术接入。");
            string output=RailNetworkCandidate.Output(),scene=File.ReadAllText(output+"/candidate.txt").Trim();
            string photos=output+"/freight-signs";Directory.CreateDirectory(photos);
            EditorSceneManager.OpenScene(scene);var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            if(!world.profile.turnouts.showFreightSymbols)throw new InvalidOperationException("未接入货运图案配置。");
            string meshFolder=Path.GetDirectoryName(scene)+"/FreightSigns";Directory.CreateDirectory(meshFolder);AssetDatabase.Refresh();
            int number=0;
            foreach(var entry in world.initialRegions){
                foreach(var prior in entry.visual.GetComponentsInChildren<Transform>().Where(t=>t.name=="旧货运方向牌").ToArray()){
                    foreach(var owner in prior.GetComponentsInChildren<AtlasGeneratedMeshOwner>())owner.transient=false;
                    Object.DestroyImmediate(prior.gameObject);
                }
                foreach(var holder in entry.visual.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("岔路方向牌 [")).ToArray()){
                    foreach(var owner in holder.GetComponentsInChildren<AtlasGeneratedMeshOwner>())owner.transient=false;
                    Object.DestroyImmediate(holder.gameObject);
                }
                var signs=new GameObject("旧货运方向牌");signs.transform.SetParent(entry.visual.transform,false);
                AtlasRouteWayfinding.Build(plan,world.profile,entry.index,signs.transform);
                foreach(var owner in signs.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                    AssetDatabase.CreateAsset(owner.GetComponent<MeshFilter>().sharedMesh,AssetDatabase.GenerateUniqueAssetPath(meshFolder+"/sign-"+number+++".asset"));owner.transient=false;
                }
            }
            AssetDatabase.SaveAssets();
            if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()))throw new IOException("方向牌未保存。");
            var field=new RegionAtlasField(plan,world.profile);var camera=Camera.main;camera.cullingMask&=~(1<<31);
            using(var lease=new PcgGenerationAssetLease(world.profile)){
                foreach(string cargo in new[]{"forestry","coal"}){
                    var edge=cargo=="forestry"
                        ?plan.railNetwork.edges.Single(e=>e.id==plan.railNetwork.hazards.Single(h=>h.kind==AtlasNetworkHazardKind.Cliff).edgeId)
                        :plan.railNetwork.edges.Single(e=>plan.railNetwork.nodes.Any(n=>n.id==e.toNodeId&&plan.traces.Any(t=>t.id==n.placeId&&t.ruleId=="coal-town-yard")));
                    var turnout=plan.turnouts.Single(t=>t.nodeId==edge.fromNodeId);
                    GameObject temp=null;
                    try{
                        if(!world.initialRegions.Any(r=>r.index==turnout.regionIndex)){
                            temp=new GameObject("临时货运岔口取景");
                            var build=RegionAtlasVisuals.Build(plan,world.profile,field.Generate(turnout.regionIndex),field,temp.transform);while(build.MoveNext()){}
                        }
                        RegionSceneCapture.Frame(camera,turnout.position+Vector3.up*1.4f,2.5f);
                        RegionSceneCapture.Capture(camera,photos+"/"+cargo+"-sign.png");
                        RegionSceneCapture.Frame(camera,turnout.split,14);
                        RegionSceneCapture.Capture(camera,photos+"/"+cargo+"-junction.png");
                    }finally{
                        if(temp){foreach(var owner in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(temp);}
                    }
                }
            }
            File.WriteAllText(photos+"/result.txt",plan.worldId+"\nSource symbols enabled; initial-region signs saved; later regions use the same builder. No change to world facts, routes or knowledge.\n");
            Debug.Log("FREIGHT_SIGNS_SAVED "+plan.worldId);
        }
    }
}

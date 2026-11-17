using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgLandmarkScene
    {
        public const string ScenePath="Assets/Scenes/P1JourneyDressedLocal.unity";
        const string Folder="Assets/LocalP1World/Landmarks";
        [Serializable] sealed class Manifest
        {
            public string terrainRevision,pHash,stationHash,profileHash;
            public PcgLandmarkPlacement[] placements;
        }
        [MenuItem("Snowrail/沙盘表现/P1 长途地图/生成或打开沿途景观")]
        public static void OpenOrBuild()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请在编辑状态打开沿途景观。");
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(!File.Exists(ScenePath) && !File.Exists(PcgTrainJourneyScene.ScenePath)){PcgLongJourneyGeneration.BuildFresh();return;}
            BuildOrVerify();
            if(EditorSceneManager.GetActiveScene().path!=ScenePath || UnityEngine.SceneManagement.SceneManager.sceneCount!=1)
                EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        }
        [MenuItem("Snowrail/打开当前长途沙盘",false,0)]
        public static void OpenCurrent()
        {
            if(WinterSandboxStart.ReadState()!=WinterSandboxStart.LocalState.Saved){WinterSandboxStart.Open();return;}
            WinterFoodWorldSource.OpenNormal();
        }
        internal static void EnsureGenerated() => BuildOrVerify();
        static Manifest BuildOrVerify()
        {
            PcgWorldEnvironment.VerifyExisting();
            if(!File.Exists(PcgTrainJourneyScene.ScenePath))throw new InvalidOperationException("先生成本地实车旅程场景。");
            var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
            var profile=PcgLandmarkKit.Ensure(world.terrainMaterial);
            var map=world.world.LoadMapData();var rail=world.world.LoadFinalRail(map);var stations=world.world.LoadStations(map,rail);
            string hash=AssetDatabase.GetAssetDependencyHash(PcgLandmarkKit.ProfilePath).ToString();
            if(File.Exists(ScenePath) || Directory.Exists(Folder))
            {
                if(!File.Exists(ScenePath) || !File.Exists(Folder+"/manifest.json"))throw new InvalidOperationException("地标生成未完整，先保留诊断并备份。");
                var saved=JsonUtility.FromJson<Manifest>(File.ReadAllText(Folder+"/manifest.json"));
                if(saved.terrainRevision!=world.world.mapSource.Revision || saved.pHash!=rail.File.pHash || saved.stationHash!=stations.SourceHash || saved.profileHash!=hash)
                    throw new InvalidOperationException("地标来源改变，先备份再主动重生成。");
                return saved;
            }
            var placements=PcgLandmarkPlacement.Plan(map,world,profile,rail).ToArray();
            var repeat=PcgLandmarkPlacement.Plan(map,world,profile,rail).ToArray();
            if(placements.Length!=repeat.Length || placements.Where((p,i)=>JsonUtility.ToJson(p)!=JsonUtility.ToJson(repeat[i])).Any())
                throw new InvalidOperationException("相同地标输入不能复现。");
            var manifest=new Manifest{terrainRevision=world.world.mapSource.Revision,pHash=rail.File.pHash,stationHash=stations.SourceHash,profileHash=hash,placements=placements};
            EditorSceneManager.OpenScene(PcgTrainJourneyScene.ScenePath);
            world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
            profile=AssetDatabase.LoadAssetAtPath<PcgLandmarkProfile>(PcgLandmarkKit.ProfilePath);
            var root=new GameObject("P1 沿途景观 · 无事件触发");root.transform.position=world.world.mapSource.RootOffset;
            var layer=root.AddComponent<PcgLandmarkLayer>();layer.profile=profile;layer.terrainRevision=manifest.terrainRevision;layer.curveHash=manifest.pHash;
            foreach(var placement in placements)
            {
                var request=profile.landmarks.Single(e=>e.id==placement.id);
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(request.prefab,root.transform);
                instance.name=placement.id;instance.transform.localPosition=placement.position;instance.transform.localRotation=Quaternion.Euler(0,placement.yaw,0);
            }
            Directory.CreateDirectory(Folder);
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),ScenePath);
            File.WriteAllText(Folder+"/manifest.json",JsonUtility.ToJson(manifest,true));AssetDatabase.Refresh();return manifest;
        }
        public static void BuildAndCapture()
        {
            const string output="Library/P1LandmarkEvidence";Directory.CreateDirectory(output);
            try
            {
                if(!Application.isBatchMode)throw new InvalidOperationException("Use the independent validation project.");
                var manifest=BuildOrVerify();File.WriteAllText(output+"/manifest.json",JsonUtility.ToJson(manifest,true));
                EditorSceneManager.OpenScene(ScenePath);
                var layer=Object.FindObjectOfType<PcgLandmarkLayer>();
                if(!layer || !layer.profile || layer.transform.childCount!=manifest.placements.Length)throw new Exception("Saved landmark references missing.");
                foreach(var placement in manifest.placements)
                {
                    var placed=layer.transform.Find(placement.id);
                    if(!placed || Vector3.Distance(placed.localPosition,placement.position)>.001f)throw new Exception("Saved placement changed.");
                    Capture(placed.position,placement.id,output);
                }
                File.WriteAllText(output+"/verified.txt","PASS: deterministic placement, prepared terrain/water, shared town and rail clearance, existing tree canopy exclusion; saved scene and prefab references reopened.\n"+
                    "Static screenshots use local detail meshes synchronously. No event/station created. Not runtime journey or performance acceptance.\n");
                EditorApplication.Exit(0);
            }
            catch(Exception error){File.WriteAllText(output+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }
        internal static void Capture(Vector3 center,string id,string output,bool positionCamera=true)
        {
            var camera=Camera.main;
            if(positionCamera)
            {
                camera.orthographic=true;camera.orthographicSize=15;
                camera.transform.position=center+new Vector3(18,24,-25);camera.transform.LookAt(center+Vector3.up*1.5f);
            }
            var objects=new List<GameObject>();var meshes=new List<Mesh>();
            try
            {
                foreach(var stream in Object.FindObjectsOfType<MapStreamController>())
                {
                    stream.enabled=false;stream.detail.enabled=false;
                    foreach(var chunk in stream.chunks)
                    {
                        chunk.overview.enabled=true;
                        if(chunk.WorldBounds.SqrDistance(center)>65*65)continue;
                        var data=MapMeshFile.Read(Path.Combine(Application.streamingAssetsPath,"WildernessChunks",chunk.relativeFile));
                        using(var upload=new MapMeshUpload(data,"Landmark capture detail"))
                        {
                            while(!upload.Step()){}
                            var mesh=upload.Take();meshes.Add(mesh);var go=new GameObject("Temporary capture detail");objects.Add(go);
                            go.transform.SetParent(chunk.transform,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=chunk.material;
                            chunk.overview.enabled=false;
                        }
                    }
                }
                var target=RenderTexture.GetTemporary(1280,720,24);var previous=RenderTexture.active;var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
                try
                {
                    camera.targetTexture=target;camera.Render();RenderTexture.active=target;
                    image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes(output+"/"+id+".png",image.EncodeToPNG());
                }
                finally{camera.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);Object.DestroyImmediate(image);}
            }
            finally{foreach(var go in objects)Object.DestroyImmediate(go);foreach(var mesh in meshes)Object.DestroyImmediate(mesh);}
        }
    }
}

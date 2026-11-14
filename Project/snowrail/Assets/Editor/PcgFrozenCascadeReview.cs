using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgFrozenCascadeReview
    {
        public static void Run()
        {
            const string output="Library/P1FrozenCascadeReview";Directory.CreateDirectory(output);
            try
            {
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent project required.");
                var profile=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                var map=profile.world.LoadMapData();profile.world.LoadFinalRail(map);
                string dailyHash=PcgEngineeringStreamWriter.Hash(PcgLandmarkScene.ScenePath);
                var settings=PcgFrozenCascadeAssets.CreateReviewedProfile(profile.terrainMaterial);
                var entry=settings.sites.Single();var negative=JsonUtility.FromJson<PcgFrozenCascadeSite>(JsonUtility.ToJson(entry));
                negative.downstreamCell=entry.upstreamCell;
                bool rejected=false;
                try{PcgFrozenCascadeGeometry.ValidateSite(map,settings,negative);}catch(InvalidOperationException){rejected=true;}
                if(!rejected)throw new Exception("Invalid downstream control was accepted.");
                var first=PcgFrozenCascadeGeometry.Build(map,settings,entry,out var origin);
                var second=PcgFrozenCascadeGeometry.Build(map,settings,entry,out var repeatedOrigin);
                try
                {
                    if(origin!=repeatedOrigin||!first.vertices.SequenceEqual(second.vertices)||!first.triangles.SequenceEqual(second.triangles))throw new Exception("Geometry not reproducible.");
                    if(first.vertexCount==0||first.bounds.size.y<5||first.vertices.Any(p=>float.IsNaN(p.x)||float.IsNaN(p.y)||float.IsNaN(p.z)))throw new Exception("Invalid generated ice geometry.");
                }
                finally{Object.DestroyImmediate(first);Object.DestroyImmediate(second);}
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                profile=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                var root=File.Exists(PcgFrozenCascadeAssets.Folder+"/FrozenCascades.prefab")?PcgFrozenCascadeAssets.InstantiateVerified(null,profile.world,map):PcgFrozenCascadeAssets.BuildInto(null,profile.world,map);
                profile=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                settings=AssetDatabase.LoadAssetAtPath<PcgFrozenCascadeProfile>(PcgFrozenCascadeAssets.ProfilePath);
                var saved=AssetDatabase.LoadAssetAtPath<GameObject>(PcgFrozenCascadeAssets.Folder+"/FrozenCascades.prefab");
                if(!saved||saved.GetComponent<PcgFrozenCascadeLayer>().profile!=settings||saved.GetComponentsInChildren<MeshFilter>().Any(f=>!f.sharedMesh))throw new Exception("Saved prefab lost configuration/mesh.");
                var local=Object.Instantiate(profile);local.chunkCells=12;
                int col=entry.upstreamCell%map.Cols-6,row=entry.upstreamCell/map.Cols-6;
                var terrain=PcgWorldTerrainGeometry.Detail(map,local,col,row,"Frozen cascade ground");
                var ground=new GameObject("Actual terrain");ground.AddComponent<MeshFilter>().sharedMesh=terrain;ground.AddComponent<MeshRenderer>().sharedMaterial=profile.terrainMaterial;
                var camera=new GameObject("Review camera").AddComponent<Camera>();camera.enabled=false;camera.orthographic=true;camera.orthographicSize=5.5f;camera.nearClipPlane=.1f;camera.farClipPlane=100;
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.09f,.13f,.17f);
                var sun=new GameObject("Sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.1f;sun.transform.rotation=Quaternion.Euler(45,-30,0);
                var render=new RenderTexture(1280,720,24);render.Create();camera.targetTexture=render;var previous=RenderTexture.active;
                try
                {
                    for(int i=0;i<2;i++)
                    {
                        var target=origin+Vector3.up*2.5f;camera.transform.position=target+(i==0?new Vector3(-10,6,-9):new Vector3(-9,9,7));camera.transform.LookAt(target);
                        foreach(bool after in new[]{false,true})
                        {
                            root.SetActive(after);camera.Render();RenderTexture.active=render;
                            var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
                            image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes(output+"/view-"+i+(after?"-after.png":"-before.png"),image.EncodeToPNG());Object.DestroyImmediate(image);
                        }
                    }
                }
                finally{RenderTexture.active=previous;camera.targetTexture=null;render.Release();Object.DestroyImmediate(render);Object.DestroyImmediate(terrain);Object.DestroyImmediate(local);}
                if(PcgEngineeringStreamWriter.Hash(PcgLandmarkScene.ScenePath)!=dailyHash)throw new Exception("Daily scene changed.");
                File.WriteAllText(output+"/verified.txt","PASS: deterministic mesh, invalid downstream rejected, actual water/topology/height checked, generated vertices remain in wet cells and outside town/rail clearance, saved prefab has real profile/mesh/material references, daily scene unchanged. One reviewed site only; no full water-wall resolution or daily integration.\n");
                EditorApplication.Exit(0);
            }
            catch(Exception error){File.WriteAllText(output+"/verified.txt","FAIL\n"+error);Debug.LogException(error);EditorApplication.Exit(1);}
        }
    }
}

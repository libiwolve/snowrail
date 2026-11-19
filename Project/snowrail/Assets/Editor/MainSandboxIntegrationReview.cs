using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Snowrail.Map.PCG;

namespace Snowrail.ArtTools
{
    // Opens the actual main-project scene and captures its existing exteriors.
    // Never regenerates the world or writes an existing scene.
    public static class MainSandboxIntegrationReview
    {
        public static void Run()
            => Capture(true);

        [MenuItem("Snowrail/聚落与沿线/导出当前聚落地标实景")]
        public static void CaptureCurrentExteriors()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(Application.isPlaying||scene.isDirty||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在已保存的正常长途沙盘中导出。");
            string output=Path.GetFullPath("../../美术/主项目集成-2026-11-12/聚落地标实景");
            Directory.CreateDirectory(output);
            string previous=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            var root=new GameObject("临时聚落地标取景"){hideFlags=HideFlags.HideAndDontSave};
            try
            {
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",output);
                var camera=root.AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.enabled=false;
                var chunks=UnityEngine.Object.FindObjectsOfType<MapStreamChunk>();
                var boot=UnityEngine.Object.FindObjectOfType<PcgWorldBootstrap>();
                var recipe=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
                var terrain=chunks.Where(c=>c.relativeFile.Contains("/Terrain/")).ToArray();
                var bounds=terrain[0].WorldBounds;
                foreach(var chunk in terrain)bounds.Encapsulate(chunk.WorldBounds);
                camera.orthographic=true;camera.aspect=2;camera.farClipPlane=6000;
                camera.orthographicSize=Mathf.Max(bounds.extents.z,bounds.extents.x/2)*1.04f;
                camera.transform.SetPositionAndRotation(bounds.center+Vector3.up*1700,Quaternion.LookRotation(Vector3.down,Vector3.forward));
                WinterTeamViews.Save(camera,"world",2400,1200);
                int index=0;
                foreach(var binding in boot.places.bindings)
                {
                    var appearance=binding.appearance;
                    var center=appearance.position+boot.world.mapSource.RootOffset;
                    float radius=Mathf.Max(16,appearance.zones.Max(z=>Mathf.Max(z.bounds.extents.x,z.bounds.extents.z)));
                    if(binding.placeId.IndexOf("city",StringComparison.OrdinalIgnoreCase)>=0)radius=48;
                    WinterTeamViews.Close(camera,chunks,"place-"+index,center+new Vector3(radius,radius*.9f,-radius),center,58);
                    File.WriteAllText(Path.Combine(output,"place-"+index+".txt"),binding.placeId+" "+center);
                    index++;
                }
                WinterSettledStations.Pictures(recipe,"current",camera);
                MainSmallSettlementExterior.Photos(output,"current");
                MainMineExterior.Photos(output,"current");
                CaptureSpring(output,camera);
                File.WriteAllText(Path.Combine(output,"capture.txt"),scene.path+"; current editor exteriors, temporary near meshes and simulated spring steam; not runtime evidence. No scene save or generation.");
                Debug.Log("当前聚落与地标实景已导出："+output);
            }
            finally
            {
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",previous);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [MenuItem("Snowrail/查看当前温泉外观",false,3)]
        public static void CaptureSpring()
            => CaptureSpring(Path.GetFullPath("../../美术/主项目集成-2026-11-12/live-views"),Camera.main);

        static void CaptureSpring(string output,Camera camera)
        {
            if(Application.isPlaying)return;
            var layer=UnityEngine.Object.FindObjectOfType<PcgThermalShoreLayer>();
            if(!layer)throw new InvalidOperationException("请先打开当前长途沙盘。");
            Directory.CreateDirectory(output);
            string previous=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            var position=camera.transform.position;var rotation=camera.transform.rotation;
            bool orthographic=camera.orthographic;float fov=camera.fieldOfView,aspect=camera.aspect,near=camera.nearClipPlane;
            var systems=layer.GetComponentsInChildren<ParticleSystem>();
            try
            {
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",output);
                var route=JsonUtility.FromJson<PcgShoreApproachPlanner.PathData>(File.ReadAllText("Assets/LocalWinterFoodWorldV01/ThermalShore/approach.json"));
                var at=layer.transform.Find("泉岸气 "+route.vent).position;
                var direction=route.points.Last()+layer.transform.position-at;direction.y=0;direction.Normalize();
                foreach(var ps in systems){ps.Simulate(8,true,true);ps.Pause();}
                var chunks=UnityEngine.Object.FindObjectsOfType<MapStreamChunk>();
                WinterTeamViews.Close(camera,chunks,"spring-near",at+direction*7+Vector3.up*3,at-direction*4+Vector3.up*.5f,58);
                WinterTeamViews.Close(camera,chunks,"spring-far",at+direction*45+Vector3.up*22,at-direction*10,58);
                Debug.Log("当前主工程温泉近景、远景："+output);
            }
            finally
            {
                foreach(var ps in systems)ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                camera.transform.SetPositionAndRotation(position,rotation);camera.orthographic=orthographic;
                camera.fieldOfView=fov;camera.aspect=aspect;camera.nearClipPlane=near;
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",previous);
            }
        }

        [MenuItem("Snowrail/主项目外观截图",false,2)]
        public static void CaptureInEditor()
        {
            if(Application.isPlaying||!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            Capture(false);
        }

        static void Capture(bool batch)
        {
            string output=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            if(string.IsNullOrEmpty(output))output=Path.GetFullPath("../../美术/主项目集成-2026-11-12/live-views");
            Directory.CreateDirectory(output);
            string previous=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",output);
            try
            {
                const string folder="Assets/LocalWinterFoodWorldV01/";
                var scenes=new[]{"G1cSnowJourney.unity","G1cClassroomDemo.unity","GrainDelivery.unity","G1cExplorationJourney.unity"};
                var receipts=scenes.Select(name=>name+": "+PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(folder+name))).ToArray();
                PcgLandmarkScene.OpenCurrent();
                if(EditorSceneManager.GetActiveScene().path!=folder+scenes[0])throw new Exception("Current sandbox menu did not open the integrated world");
                var boot=UnityEngine.Object.FindObjectOfType<PcgWorldBootstrap>();
                var camera=Camera.main;
                var chunks=UnityEngine.Object.FindObjectsOfType<MapStreamChunk>();
                var terrain=chunks.Where(c=>c.relativeFile.Contains("/Terrain/")).ToArray();
                var bounds=terrain[0].WorldBounds;foreach(var chunk in terrain)bounds.Encapsulate(chunk.WorldBounds);
                camera.orthographic=true;camera.orthographicSize=Mathf.Max(bounds.extents.z,bounds.extents.x/2)*1.04f;camera.farClipPlane=6000;
                camera.transform.SetPositionAndRotation(bounds.center+Vector3.up*1700,Quaternion.LookRotation(Vector3.down,Vector3.forward));
                WinterTeamViews.Save(camera,"main-world",2000,1000);
                int index=0;
                foreach(var binding in boot.places.bindings)
                {
                    var appearance=binding.appearance;
                    var center=appearance.position;
                    float radius=Mathf.Max(16,appearance.zones.Max(z=>Mathf.Max(z.bounds.extents.x,z.bounds.extents.z)));
                    radius=binding.placeId.IndexOf("city",StringComparison.OrdinalIgnoreCase)>=0?48:radius;
                    WinterTeamViews.Close(camera,chunks,"place-"+index,center+new Vector3(radius,radius*.9f,-radius),center,58);
                    File.WriteAllText(Path.Combine(output,"place-"+index+".txt"),binding.placeId+" "+center);
                    index++;
                }
                // Restore the saved camera for the next normal editor opening.
                EditorSceneManager.OpenScene(folder+scenes[0]);
                File.WriteAllLines(Path.Combine(output,"verified.txt"),receipts.Concat(new[]{"Main-project menu opens current food world; "+index+" real place views captured; no scene regeneration/save."}));
                if(batch)EditorApplication.Exit(0);
                else Debug.Log("主项目外观已接入，截图保存于："+output);
            }
            catch(Exception error){File.WriteAllText(Path.Combine(output,"failure.txt"),error.ToString());Debug.LogException(error);if(batch)EditorApplication.Exit(1);}
            finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",previous);}
        }
    }
}

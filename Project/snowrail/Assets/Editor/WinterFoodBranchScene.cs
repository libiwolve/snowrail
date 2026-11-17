using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Snowrail.Train.Runtime;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // One additional persistent scene, sharing the complete world's meshes and sources.
    public static class WinterFoodBranchScene
    {
        const string Folder="Assets/LocalWinterFoodWorldV01";
        const string ScenePath=Folder+"/GrainDelivery.unity";
        const string Prefab="Assets/Art/GrainBranchTrain/GrainBranchTrain.prefab";

        [MenuItem("Snowrail/粮食盆地长途沙盘/打开或生成粮运旅程")]
        public static void Open()
        {
            if(Application.isPlaying||!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            Prepare();
        }
        internal static void Prepare(string folder=Folder)
        {
            string scenePath=folder+"/GrainDelivery.unity";
            if(File.Exists(scenePath)){PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(scenePath));return;}
            if(!File.Exists(folder+"/complete.txt"))throw new InvalidOperationException("请先从源生成完整粮食沙盘。");
            var scene=EditorSceneManager.OpenScene(folder+"/G1cSnowJourney.unity");
            PcgSavedWorldScene.Verify(scene);
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            if(!prefab||AssetDatabase.GetDependencies(Prefab,true).Any(p=>p.StartsWith("Assets/Local")))throw new InvalidDataException("缺少可独立使用的粮运列车源预制体。");
            var boot=Object.FindObjectOfType<PcgWorldBootstrap>();
            var branch=boot.branches.Single();
            var route=prefab.GetComponent<GrainBranchTrainDriver>().Route;
            if(route==null||!route.branch||!route.trunk||PcgPlaceSource.Hash(route.branch.bytes)!=branch.expectedCurveSha256||
                PcgPlaceSource.Hash(route.trunk.bytes)!=PcgGenerationFingerprint.HashFile(Path.Combine(Application.streamingAssetsPath,boot.world.curveFile)))
                throw new InvalidDataException("粮运列车与实际沙盘所铺轨道的数据不同。");
            var doc=JsonUtility.FromJson<PcgBranchDocument>(branch.curveDocument.text);
            if(Mathf.Abs(route.junctionS-doc.junction.sArc)>.001f)throw new InvalidDataException("列车岔口与地形岔口不一致。");
            var journey=boot.consumers.GetComponent<PcgTrainJourney>();
            var camera=Object.FindObjectOfType<PcgTrainJourneyCamera>();camera.alternateView=journey.profile;
            var view=journey.profile;var oldFocus=journey.detailFocus;
            var train=(GameObject)PrefabUtility.InstantiatePrefab(prefab,boot.consumers.transform);
            var driver=train.GetComponent<GrainBranchTrainDriver>();
            var info=boot.consumers.AddComponent<PcgGrainJunction>();
            info.graph=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Art/WinterFoodWorldSourceV01/Inputs/grain-branch-graph-04.json");
            info.expectedGraphHash="D6C96F55F725D91151B716BBC8A84B570F0337AADCEEAA1A564EF51AE8829A7C";
            info.train=driver;info.exterior=Object.FindObjectOfType<PcgBranchExteriorLayer>();
            info.destinationPlaceId=boot.places.bindings.Single(x=>x.appearance==branch.destination).placeId;
            info.Verify();
            var settings=new SerializedObject(driver);
            var cars=settings.FindProperty("cars");
            if(cars.arraySize!=3)throw new InvalidOperationException("粮运预制体不含三节车。");
            var head=(Transform)cars.GetArrayElementAtIndex(0).objectReferenceValue;
            // Curves are at the track base. The visual shell alone receives the rail-top and floor clearance.
            for(int i=0;i<cars.arraySize;i++)
            {
                var axle=(Transform)cars.GetArrayElementAtIndex(i).objectReferenceValue;
                var shell=axle.GetComponentsInChildren<MeshRenderer>().Single();var t=shell.transform;
                view.FitPlaceholder(t,doc.railTopOffsetM);
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                if(view.placeholderMaterial){shell.sharedMaterial=view.placeholderMaterial;PrefabUtility.RecordPrefabInstancePropertyModifications(shell);}
            }
            settings.FindProperty("runOnStart").boolValue=true;settings.ApplyModifiedPropertiesWithoutUndo();
            camera.journey=null;camera.alternateHead=head;camera.zoom=0;
            foreach(var stream in Object.FindObjectsOfType<MapStreamController>())
            {
                stream.detail.detailFoci=new[]{head};
                if(PrefabUtility.IsPartOfPrefabInstance(stream.detail))PrefabUtility.RecordPrefabInstancePropertyModifications(stream.detail);
            }
            Object.DestroyImmediate(journey);Object.DestroyImmediate(oldFocus.gameObject);
            if(!EditorSceneManager.SaveScene(scene,scenePath))throw new IOException("粮运旅程保存失败。");
            PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(scenePath));
        }
        public static void Drive()
        {
            string dir=Environment.GetEnvironmentVariable("SNOWRAIL_BRANCH_DRIVE");
            try{if(string.IsNullOrEmpty(dir))throw new InvalidOperationException("未指定行车回执位置。");Prepare();EditorApplication.EnterPlaymode();}
            catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(dir))File.WriteAllText(Path.Combine(dir,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}

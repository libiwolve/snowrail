using System;
using System.IO;
using System.Linq;
using Snowrail.Map.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools {
    // Optional presentation recipe. It never changes the published site layout or the tree records.
    public static class WinterForestCoverage {
        const string BaseKit="Assets/Art/WinterHighlands/Presentation.asset", Kit="Assets/Art/WinterForestCoverage";
        const string BaseScene="Assets/LocalWinterHighlands", Folder="Assets/LocalWinterForestCoverage";
        const string Normal="/G1cSnowJourney.unity", Demo="/G1cClassroomDemo.unity";
        public const string NormalScene=Folder+Normal;
        static T SaveCopy<T>(T original,string path) where T:ScriptableObject {
            var copy=Object.Instantiate(original);AssetDatabase.CreateAsset(copy,path);return copy;
        }
        static PcgWorldPresentation Source() {
            string path=Kit+"/Presentation.asset";
            if(File.Exists(path)){
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(path);
                if(!p||!p.vegetation||!p.vegetation.budget||AssetDatabase.GetAssetPath(p.vegetation.budget)!=Kit+"/ForestBudget.asset")
                    throw new InvalidDataException("森林容量配方未连接独立配置。");
                return p;
            }
            if(Directory.Exists(Kit))throw new IOException("森林配置不完整，保留现有资产。");
            var src=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(BaseKit);
            if(!src||!src.vegetation||!src.vegetation.budget)throw new InvalidDataException("需要 V05 高地及森林源配方。");
            Directory.CreateDirectory(Kit);AssetDatabase.Refresh();
            var budget=SaveCopy(src.vegetation.budget,Kit+"/ForestBudget.asset");
            budget.maxResidentChunks=96;EditorUtility.SetDirty(budget);
            var forest=SaveCopy(src.vegetation,Kit+"/Forest.asset");forest.budget=budget;EditorUtility.SetDirty(forest);
            var result=SaveCopy(src,path);result.vegetation=forest;EditorUtility.SetDirty(result);AssetDatabase.SaveAssets();return result;
        }
        static MapStreamController Forest(){
            var s=Object.FindObjectsOfType<MapStreamController>(true);
            if(s.Length!=4)throw new InvalidDataException("应有四个分层控制器。");
            return s.Single(x=>x.chunks.Length==733&&x.chunks.All(c=>c.forestInstances));
        }
        static void Verify(string path,PcgWorldPresentation p){
            PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(path));
            if(Forest().profile!=p.vegetation.budget)throw new InvalidDataException("现有场景与森林容量配置不符。");
        }
        static void Derive(PcgWorldPresentation p){
            var baseBudget=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(BaseKit).vegetation.budget;
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            foreach(var name in new[]{Normal,Demo}){
                string from=BaseScene+name,hash=PcgGenerationFingerprint.HashFile(from);
                var sc=EditorSceneManager.OpenScene(from);PcgSavedWorldScene.Verify(sc);
                var forest=Forest();if(forest.profile!=baseBudget)throw new InvalidDataException("V05 基线森林配置已改变。");
                forest.profile=p.vegetation.budget;
                if(PrefabUtility.IsPartOfPrefabInstance(forest))PrefabUtility.RecordPrefabInstancePropertyModifications(forest);
                if(name==Demo){
                    var j=Object.FindObjectOfType<PcgTrainJourney>(true);
                    j.profile=SaveCopy(j.profile,Folder+"/ClassroomTiming.asset");EditorUtility.SetDirty(j);
                }
                if(!EditorSceneManager.SaveScene(sc,Folder+name,true))throw new IOException("另存失败。");
                Verify(Folder+name,p);
                if(hash!=PcgGenerationFingerprint.HashFile(from))throw new IOException("V05 场景被意外改写。");
            }
        }
        [MenuItem("Snowrail/森林双视角容量对照/打开或首次生成")]
        public static void Open(){
            if(Application.isPlaying||(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()))return;
            var p=Source();if(!Directory.Exists(Folder)){
                if(Directory.Exists(BaseScene)){
                    if(!File.Exists(BaseScene+Normal)||!File.Exists(BaseScene+Demo))throw new IOException("V05 本地场景不完整，保留现场。");
                    Derive(p);
                }else PcgSourceWorldBuilder.Build(p,Folder,"WinterForestCoverage",Debug.Log);
            }
            if(!File.Exists(Folder+Demo)||!File.Exists(NormalScene))throw new IOException("容量对照场景不完整，请保留现场。");
            Verify(Folder+Demo,p);Verify(NormalScene,p);
        }
    }
}

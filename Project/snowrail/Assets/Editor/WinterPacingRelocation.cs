using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class WinterPacingRelocation
    {
        const string Folder=WinterPacingSiting.Folder;
        const string Candidate=Folder+"/SupplyCandidate";
        const string Site="Assets/Art/WinterAdditionalTowns/Supply/Site";
        const string Normal=Folder+"/NormalJourney.asset";
        const string Main="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity";
        static T Need<T>(string path) where T:Object=>AssetDatabase.LoadAssetAtPath<T>(path)??throw new FileNotFoundException(path);

        [MenuItem("Snowrail/旅行节奏/接入补给镇五分钟样段")]
        public static void Apply()
        {
            var active=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||active.isDirty||EditorSceneManager.sceneCount!=1||active.path!=Main||PrefabStageUtility.GetCurrentPrefabStage()!=null)
                throw new InvalidOperationException("请在单个已保存主沙盘编辑状态迁移。");
            var fit=JsonUtility.FromJson<WinterPacingSiting.FitReceipt>(File.ReadAllText(Candidate+"/Fit.json"));
            var world=Need<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            using var lease=new PcgGenerationAssetLease(world);
            if(world.places.ContentFingerprint!=fit.placeFingerprint||world.world.mapSource.Revision!=fit.terrainRevision)
                throw new InvalidDataException("新址拟合后的地点/地形已变动，请重新核对。");
            var old=Need<PcgSiteAppearance>(Site+"/Appearance.asset");
            if(old.centerCell!=fit.oldCell||Vector3.Distance(old.position,fit.oldPosition)>.002f||world.places.bindings.Single(b=>b.placeId==fit.placeId).appearance!=old)
                throw new InvalidDataException("旧址与拟合记录不一致。");
            var candidate=Need<PcgSiteAppearance>(Candidate+"/Appearance.asset");
            if(candidate.centerCell!=fit.newCell||Vector3.Distance(candidate.position,fit.newPosition)>.002f||fit.normalSpeed<=0||!float.IsFinite(fit.normalSpeed))
                throw new InvalidDataException("新址与拟合记录不一致。");
            if(File.Exists(Normal))throw new InvalidOperationException("正常配置已存在，请保留并检查上次迁移。");
            var paths=new[]{"Assets/LocalWinterFoodWorldV01","Assets/LocalWinterFoodRebuildV01"}.SelectMany(d=>
                new[]{"G1cSnowJourney","G1cClassroomDemo","G1cExplorationJourney","GrainDelivery"}.Select(n=>d+"/"+n+".unity")).ToArray();
            string stamp=DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
            string backup=Path.GetFullPath("../../美术/主项目集成-2026-11-13/journey-pacing/"+stamp);
            var files=paths.Concat(new[]{Site+"/Composition.asset",Site+"/Settlement.prefab",Site+"/Appearance.asset",
                WinterRegionalPlacePublish.DocumentPath,WinterRegionalPlacePublish.SourcePath,WinterFoodWorldSource.Presentation})
                .Concat(Directory.GetFiles("Assets/Art/WinterSettlementEdges","*",SearchOption.AllDirectories))
                .Concat(Directory.GetFiles("Assets/StreamingAssets/WildernessChunks/SettlementEdges","*",SearchOption.AllDirectories)).Distinct().ToArray();
            foreach(var file in files)
            {
                if(!File.Exists(file))throw new FileNotFoundException("迁移所需原件缺失",file);
                string to=Path.Combine(backup,file);Directory.CreateDirectory(Path.GetDirectoryName(to));File.Copy(file,to);
            }
            var oldCopy=Object.Instantiate(old);
            var notes=new List<string>();
            try
            {
                // Keep the published GUIDs, place identity, and all unknown JSON fields.
                var contents=PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(candidate.prefab));
                try{if(!PrefabUtility.SaveAsPrefabAsset(contents,Site+"/Settlement.prefab"))throw new IOException("预制体迁移保存失败。");}
                finally{PrefabUtility.UnloadPrefabContents(contents);}
                var recipe=Need<SettlementComposition>(Site+"/Composition.asset");
                EditorUtility.CopySerialized(Need<SettlementComposition>(Candidate+"/Composition.asset"),recipe);EditorUtility.SetDirty(recipe);
                EditorUtility.CopySerialized(candidate,old);old.prefab=Need<GameObject>(Site+"/Settlement.prefab");EditorUtility.SetDirty(old);
                var json=JObject.Parse(File.ReadAllText(WinterRegionalPlacePublish.DocumentPath));
                var record=((JArray)json["places"]).OfType<JObject>().Single(p=>(string)p["id"]==fit.placeId);
                if((bool)record["route"]["connected"])throw new InvalidDataException("聚落已有运营路线，不能只迁移外观。");
                record["centerCell"]=old.centerCell;record["appearancePosition"]=new JArray(old.position.x,old.position.y,old.position.z);
                record["appearanceRotation"]=new JArray(old.rotation.x,old.rotation.y,old.rotation.z);record["footprint"]["reservedCells"]=old.reservedCells.Length;
                File.WriteAllText(WinterRegionalPlacePublish.DocumentPath,json.ToString()+Environment.NewLine);
                AssetDatabase.ImportAsset(WinterRegionalPlacePublish.DocumentPath,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                world.places.document=Need<TextAsset>(WinterRegionalPlacePublish.DocumentPath);EditorUtility.SetDirty(world.places);AssetDatabase.SaveAssets();

                var map=world.world.LoadMapData();var rail=world.world.LoadFinalRail(map);var stations=world.world.LoadStations(map,rail);
                if(rail.File.pHash!=fit.curveHash)throw new InvalidDataException("拟合后主线已改变。");
                var landscape=world.landscape.Read(map,world.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
                var surface=new MapProtectedSurface(map,world.sharedSurface,landscape.Delta);
                PcgPlacePreparation.Apply(world.places,world.world,map,surface,rail.File.pHash,stations.SourceHash,world.landscape);
                PcgBranchPreparation.Apply(world.branches,world.world,map,rail,world.landscape);
                var forest=new WinterPacingForest(world,map,surface,landscape,rail,oldCopy,old,stamp);
                WinterSettlementEdges.CreateSourcesPrepared(world,map,surface,landscape,rail);
                var baseline=Need<PcgTrainJourneyProfile>(PcgTrainJourneyScene.ProfilePath);
                var normal=Object.Instantiate(baseline);normal.name="NormalJourney";normal.speed=fit.normalSpeed;normal.useDemoTiming=false;normal.Validate();
                AssetDatabase.CreateAsset(normal,Normal);world.normalJourney=normal;EditorUtility.SetDirty(world);AssetDatabase.SaveAssets();
                string current=world.places.ContentFingerprint;
                foreach(var path in paths)
                {
                    var scene=EditorSceneManager.OpenScene(path);var roots=scene.GetRootGameObjects();
                    var boot=roots.SelectMany(r=>r.GetComponentsInChildren<PcgWorldBootstrap>(true)).Single();
                    if(boot.world!=world.world||boot.places!=world.places||boot.expectedPlaceFingerprint!=fit.placeFingerprint||boot.expectedCurveHash!=fit.curveHash||boot.expectedTerrainRevision!=fit.terrainRevision)
                        throw new InvalidDataException("场景来源不符："+path);
                    var root=roots.Single(r=>r.name=="白雪长途世界").transform;
                    if(Vector3.Distance(root.position,world.world.mapSource.RootOffset)>.002f||root.rotation!=Quaternion.identity||root.lossyScale!=Vector3.one)
                        throw new InvalidDataException("地图根发生手工变换："+path);
                    var instance=roots.SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Single(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)==old.prefab);
                    if(instance.parent!=root||Vector3.Distance(instance.localPosition,fit.oldPosition)>.002f||Quaternion.Angle(instance.localRotation,Quaternion.Euler(oldCopy.rotation))>.01f)
                        throw new InvalidDataException("保留手工摆放，旧镇坐标不符："+path);
                    instance.localPosition=old.position;instance.localRotation=Quaternion.Euler(old.rotation);PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
                    string forestNote=forest.Apply(root,path);
                    PcgSettlementEdgeBuilder.BuildInto(root,world,map);
                    foreach(var journey in roots.SelectMany(r=>r.GetComponentsInChildren<PcgTrainJourney>(true)))
                    {
                        if(journey.profile==baseline)journey.profile=normal;
                        else if(!journey.profile||!journey.profile.useDemoTiming)throw new InvalidDataException("发现独立正常旅程，未覆盖："+path);
                    }
                    boot.expectedPlaceFingerprint=current;EditorSceneManager.MarkSceneDirty(scene);
                    if(!EditorSceneManager.SaveScene(scene))throw new IOException("场景保存失败："+path);
                    notes.Add(path+": "+forestNote+"; place="+current);
                    Debug.Log("五分钟样段迁移已保存："+path);
                }
                notes.Add($"Supply {fit.oldCell} -> {fit.newCell}; ID {fit.placeId} retained; normal speed {normal.speed}; cruise estimate {fit.cruiseSeconds:F3}s; not yet an operating stop or driven timing result.");
                File.WriteAllLines(backup+"/applied.txt",notes);AssetDatabase.SaveAssets();
            }
            catch(Exception e)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                foreach(var file in files)File.Copy(Path.Combine(backup,file),file,true);
                if(AssetDatabase.LoadAssetAtPath<PcgTrainJourneyProfile>(Normal))AssetDatabase.DeleteAsset(Normal);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                File.WriteAllText(backup+"/rolled-back.txt",e.ToString());throw;
            }
            finally{Object.DestroyImmediate(oldCopy);EditorSceneManager.OpenScene(Main);}
            Debug.Log("补给镇迁移完成，正常旅程配置已接入；仍需局部画面和本段实际行车校准。备份："+backup);
        }
    }
}

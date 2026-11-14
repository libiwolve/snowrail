using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Imports one coherent final landscape/place publication into a new recipe; old playable sources remain frozen.</summary>
    public static class WinterFoodWorldSource
    {
        public const string Folder="Assets/Art/WinterFoodWorldSourceV01";
        public const string Presentation=Folder+"/Presentation.asset";
        const string Classroom=Folder+"/ClassroomJourney.asset";
        [MenuItem("Snowrail/粮食盆地长途沙盘/调整正常行驶参数")]
        public static void SelectNormalTiming(){
            var source=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Presentation);
            if(!source||!source.normalJourney)throw new InvalidOperationException("当前沙盘未指定正常行驶配置，请先接入配置。");
            source.normalJourney.Validate();
            Selection.activeObject=source.normalJourney;EditorGUIUtility.PingObject(source.normalJourney);
        }
        [MenuItem("Snowrail/粮食盆地长途沙盘/调整课堂行驶时长")]
        public static void SelectTiming(){
            var normal=AssetDatabase.LoadAssetAtPath<PcgTrainJourneyProfile>(PcgTrainJourneyScene.ProfilePath);
            var demo=PcgSourceWorldBuilder.ClassroomSource(Classroom,normal);
            Selection.activeObject=demo;EditorGUIUtility.PingObject(demo);
        }
        const string Local="Assets/LocalWinterFoodWorldV01";
        [MenuItem("Snowrail/粮食盆地长途沙盘/打开正常旅程")]
        public static void OpenNormal()=>OpenSaved("G1cSnowJourney.unity");
        [MenuItem("Snowrail/粮食盆地长途沙盘/打开课堂演示")]
        internal static void OpenDemo()=>OpenSaved("G1cClassroomDemo.unity");
        static void OpenSaved(string file)
        {
            if(Application.isPlaying||!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(!File.Exists(Local+"/complete.txt"))throw new InvalidOperationException("粮食盆地世界尚未完整生成。请先使用“从源首次生成”。");
            PcgSavedWorldScene.Verify(UnityEditor.SceneManagement.EditorSceneManager.OpenScene(Local+"/"+file));
        }
        // Separate batch entry: the classroom uses the same saved landscape as the normal trip.
        public static void Drive()
        {
            string output=Environment.GetEnvironmentVariable("P1_G1C_DRIVE");
            try
            {
                if(string.IsNullOrWhiteSpace(output)||!File.Exists(Local+"/complete.txt"))
                    throw new InvalidOperationException("缺少新世界行车记录目录或完整生成标记。");
                string file=Environment.GetEnvironmentVariable("SNOWRAIL_UNIFIED_DEMO")=="1"?"G1cClassroomDemo.unity":"G1cSnowJourney.unity";
                var scene=UnityEditor.SceneManagement.EditorSceneManager.OpenScene(Local+"/"+file);
                string verified=PcgSavedWorldScene.Verify(scene);
                var boot=Object.FindObjectOfType<PcgWorldBootstrap>();
                var layer=Object.FindObjectsOfType<PcgBranchExteriorLayer>().Single();
                var current=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Presentation);
                if(!current||!current.places||boot.places!=current.places||!boot.places.document||boot.places.bindings==null||
                    boot.branches.Single()!=layer.configuration||!layer.bridgeSpans.SequenceEqual(layer.configuration.bridgeSpans))
                    throw new InvalidDataException("保存世界未引用现役地点来源或支线桥跨。");
                var records=JsonUtility.FromJson<PcgPlaceDocument>(boot.places.document.text)?.places;
                var bindings=boot.places.bindings;
                if(records==null||records.Length==0||records.Any(r=>r==null||string.IsNullOrWhiteSpace(r.id))||
                    bindings.Any(b=>b==null||!b.appearance||!b.appearance.prefab)||bindings.Select(b=>b.placeId).Distinct().Count()!=bindings.Length||
                    !records.Select(r=>r.id).OrderBy(id=>id,StringComparer.Ordinal).SequenceEqual(bindings.Select(b=>b.placeId).OrderBy(id=>id,StringComparer.Ordinal)))
                    throw new InvalidDataException("地点文档与绑定的稳定 ID 不一致。");
                var placements=layer.transform.parent.Cast<Transform>().ToArray();
                foreach(var place in bindings)
                {
                    var a=place.appearance;
                    if(placements.Count(t=>PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)==a.prefab &&
                        Vector3.Distance(t.localPosition,a.position)<=.005f&&Quaternion.Angle(t.localRotation,Quaternion.Euler(a.rotation))<=.05f)!=1)
                        throw new InvalidDataException("地点缺少唯一匹配的模型、位置和朝向："+place.placeId);
                }
                File.WriteAllText(Path.Combine(output,"reopened.txt"),scene.path+"\n"+verified+"\n"+bindings.Length+" source prefabs at their configured positions; branch "+layer.curveSha256+"; bridges "+layer.bridgeSpans.Length);
                if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS")))
                {
                    WinterTeamViews.Capture(scene.path,AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Presentation).tracksideLine);
                    // Capture uses a temporary camera pose. Start the trip from the saved state.
                    UnityEditor.SceneManagement.EditorSceneManager.OpenScene(Local+"/"+file);
                }
                EditorApplication.EnterPlaymode();
            }
            catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        [MenuItem("Snowrail/粮食盆地长途沙盘/从源首次生成")]
        internal static void GenerateFromMenu()
        {
            if(Application.isPlaying||!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            BuildWorld();
        }
        static void BuildWorld()
        {
            var recipe=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Presentation);
            if(!recipe||!recipe.places||recipe.branches?.Length!=1||!recipe.exploration)throw new InvalidOperationException("缺少已验证的粮食盆地世界源配方或支线/地点配置。");
            PcgSourceWorldBuilder.Build(recipe,Local,"WinterFoodWorldV01",note=>{
                Debug.Log(note);string output=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
                if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"progress.txt"),note);
            },Classroom);
        }
        [Serializable] sealed class Receipt
        {
            public string scope="Validated unified source recipe, not full-world generation or branch driving.";
            public int places,branches,branchReservedCells;
            public int preservedOldFootprintCells;
            public string landscapeFingerprint,placeFingerprint;
            public bool baselineSourceUnchanged,sharedMaskRetainsBranch,branchBridgesRejected;
        }
        public static void Install()
        {
            string output=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            var temporary=new List<Object>();
            try
            {
                if(Directory.Exists(Folder))throw new IOException("保留已有粮食世界源配置。");
                string ecology=Environment.GetEnvironmentVariable("SNOWRAIL_ECOLOGY_INPUT");
                string manifestFile=Environment.GetEnvironmentVariable("SNOWRAIL_ECOLOGY_MANIFEST")??"ecology-manifest.json";
                if(Path.GetFileName(manifestFile)!=manifestFile)throw new InvalidOperationException("生态清单必须是输入目录内的文件名。");
                string placesPath=Environment.GetEnvironmentVariable("SNOWRAIL_PLACES_INPUT");
                if(string.IsNullOrWhiteSpace(ecology)||string.IsNullOrWhiteSpace(placesPath))throw new InvalidOperationException("必须指定完整生态发布目录与五地点文件。");
                var baseline=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterLandscapeSource.Presentation);
                string baselineHash=PcgGenerationFingerprint.HashFile(WinterLandscapeSource.Presentation);
                var branches=new[]{AssetDatabase.LoadAssetAtPath<PcgBranchPresentation>("Assets/Art/WinterBranchSourceV01/Branch.asset")};
                using(var lease=new PcgGenerationAssetLease(baseline))
                {
                    var landscape=ScriptableObject.CreateInstance<PcgLandscapeProfile>();temporary.Add(landscape);
                    landscape.deltaCsv=branches[0].finalDelta;
                    landscape.ecologyManifest=new TextAsset(File.ReadAllText(Path.Combine(ecology,manifestFile)));temporary.Add(landscape.ecologyManifest);
                    // Binary TextAssets must be imported, so validate bytes through temporary .bytes inputs only after all source files exist.
                    byte[] weights=File.ReadAllBytes(Path.Combine(ecology,"suitability.f32le")),coverage=File.ReadAllBytes(Path.Combine(ecology,"coverage.u8"));
                    string inputFolder="Assets/LocalFoodWorldIntake/"+Path.GetFileName(output);
                    if(Directory.Exists(inputFolder))throw new IOException("保留未处理的粮食世界输入检查目录。");
                    Directory.CreateDirectory(inputFolder);File.WriteAllBytes(inputFolder+"/weights.bytes",weights);File.WriteAllBytes(inputFolder+"/coverage.bytes",coverage);AssetDatabase.Refresh();
                    landscape.suitabilityBytes=AssetDatabase.LoadAssetAtPath<TextAsset>(inputFolder+"/weights.bytes");landscape.coverageBytes=AssetDatabase.LoadAssetAtPath<TextAsset>(inputFolder+"/coverage.bytes");
                    var places=Object.Instantiate(baseline.places);temporary.Add(places);places.document=new TextAsset(File.ReadAllText(placesPath));temporary.Add(places.document);
                    var doc=JsonUtility.FromJson<PcgPlaceDocument>(places.document.text);
                    if(doc?.places?.Length!=5)throw new InvalidOperationException("新世界必须包含原四处与一个农区。");
                    var farm=doc.places.Single(p=>p.id=="p1-farm-433343");var appearance=branches[0].destination;
                    var definition=AssetDatabase.LoadAssetAtPath<SettlementDefinition>("Assets/Art/WinterGrainDepotV02/Definition.asset");
                    if(!definition||farm.scale!=definition.scale.ToString()||farm.proposed.livelihood!=definition.livelihood.ToString()||
                        farm.proposed.heat!=definition.heating.ToString()||farm.proposed.power!=definition.power.ToString()||
                        farm.proposed.water!=definition.water.ToString()||farm.proposed.food==null||
                        !farm.proposed.food.OrderBy(v=>v).SequenceEqual(definition.food.ToString().Split(',').Select(v=>v.Trim()).OrderBy(v=>v)))
                        throw new InvalidOperationException("农区地点语义与实际统一设定不同。");
                    if(AssetDatabase.GUIDToAssetPath(farm.appearance.guid)!=AssetDatabase.GetAssetPath(appearance))throw new InvalidOperationException("农区外观不是装粮场V02。");
                    places.bindings=baseline.places.bindings.Concat(new[]{new PcgPlaceBinding{placeId=farm.id,appearanceGuid=farm.appearance.guid,
                        prefabGuid=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(appearance.prefab)),appearance=appearance}}).ToArray();
                    var map=baseline.world.LoadMapData();var rail=baseline.world.LoadFinalRail(map);var stations=baseline.world.LoadStations(map,rail);
                    var data=landscape.Read(map,baseline.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
                    var surface=new MapProtectedSurface(map,baseline.sharedSurface,data.Delta);
                    var oldData=baseline.landscape.Read(map,baseline.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
                    var oldSurface=new MapProtectedSurface(map,baseline.sharedSurface,oldData.Delta);
                    int preserved=0;
                    foreach(int id in baseline.places.bindings.SelectMany(b=>b.appearance.reservedCells).Distinct())
                    {
                        if(surface.Centre(id)!=oldSurface.Centre(id)||Enumerable.Range(0,6).Any(k=>surface.Corner(id,k)!=oldSurface.Corner(id,k)))
                            throw new InvalidOperationException("最终地表改变原四处地点足印："+id);
                        preserved++;
                    }
                    PcgPlacePreparation.Apply(places,baseline.world,map,surface,rail.File.pHash,stations.SourceHash,landscape);
                    PcgBranchPreparation.Apply(branches,baseline.world,map,rail,landscape);
                    var report=new Receipt{places=map.Layout.Places.Count(),branches=map.Branches.Count,branchReservedCells=map.Branches.Sum(b=>b.ReservedCells.Count),preservedOldFootprintCells=preserved};
                    var branch=map.Branches.Single();var point=branch.LocalPoints[branch.LocalPoints.Count/2];
                    bool before=map.Placement.Blocks(point.x,point.z,true)&&map.Placement.RailDistance(point.x,point.z)<.01f;
                    baseline.world.LoadFinalRail(map);
                    report.sharedMaskRetainsBranch=before&&map.Placement.Blocks(point.x,point.z,true)&&map.Placement.RailDistance(point.x,point.z)<.01f;
                    var rules=AssetDatabase.LoadAssetAtPath<PcgExplorationRules>("Assets/Art/WinterExplorationV01/Rules.asset");
                    var serviceRoot=new GameObject("临时源查询检查");temporary.Add(serviceRoot);var service=serviceRoot.AddComponent<PcgMapSystem>();service.enabled=false;
                    serviceRoot.transform.position=baseline.world.mapSource.RootOffset;service.AdoptPreparedData(map,baseline.world.settings);service.AdoptPreparedSurface(surface);
                    var query=new PcgLocationQuery(service,rules,baseline.world,rail,landscape.ContentFingerprint);
                    var spline=new Snowrail.Train.TrainRailSpline(branch.LocalPoints.ToArray(),branch.Document.step,1,0,0,0);
                    report.branchBridgesRejected=branch.BridgeSpans.All(s=>(query.AtWorldPosition(serviceRoot.transform.TransformPoint(spline.PositionAt((s.x+s.y)*.5f))).Rejection&PcgLocationRejection.Bridge)!=0);
                    if(!report.sharedMaskRetainsBranch||!report.branchBridgesRejected)throw new Exception("支线查询或统一净空未实际接入。");
                    Directory.CreateDirectory(Folder+"/Inputs");
                    File.Copy(placesPath,Folder+"/Inputs/places.json");File.Copy(Path.Combine(ecology,manifestFile),Folder+"/Inputs/ecology.json");
                    if(File.Exists(Path.Combine(ecology,"manifest.json")))File.Copy(Path.Combine(ecology,"manifest.json"),Folder+"/Inputs/ecology-audit.json");
                    File.WriteAllBytes(Folder+"/Inputs/suitability.bytes",weights);File.WriteAllBytes(Folder+"/Inputs/coverage.bytes",coverage);AssetDatabase.Refresh();
                    places.document=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"/Inputs/places.json");
                    landscape.ecologyManifest=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"/Inputs/ecology.json");
                    landscape.suitabilityBytes=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"/Inputs/suitability.bytes");landscape.coverageBytes=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"/Inputs/coverage.bytes");
                    AssetDatabase.CreateAsset(landscape,Folder+"/Landscape.asset");temporary.Remove(landscape);
                    AssetDatabase.CreateAsset(places,Folder+"/Places.asset");temporary.Remove(places);
                    var recipe=Object.Instantiate(baseline);recipe.landscape=landscape;recipe.places=places;recipe.branches=branches;recipe.exploration=rules;
                    AssetDatabase.CreateAsset(recipe,Presentation);AssetDatabase.SaveAssets();
                    if(AssetDatabase.GetDependencies(Presentation,true).Any(p=>p.StartsWith("Assets/Local",StringComparison.Ordinal)))throw new Exception("正式源配方依赖本地检查缓存。");
                    report.baselineSourceUnchanged=baselineHash==PcgGenerationFingerprint.HashFile(WinterLandscapeSource.Presentation);
                    report.landscapeFingerprint=landscape.ContentFingerprint;report.placeFingerprint=places.ContentFingerprint;
                    if(!report.baselineSourceUnchanged)throw new Exception("旧世界源配方被修改。");
                    File.WriteAllText(Path.Combine(output,"receipt.json"),JsonUtility.ToJson(report,true));
                }
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
            finally{foreach(var item in temporary)if(item)Object.DestroyImmediate(item);}
        }
        public static void Generate()
        {
            string output=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            try
            {
                BuildWorld();
                File.WriteAllText(Path.Combine(output,"receipt.json"),"{\"scope\":\"Full world generated and saved; driving is separate\",\"scene\":\"Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity\"}");
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}

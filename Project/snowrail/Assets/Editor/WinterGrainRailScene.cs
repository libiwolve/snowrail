using System;
using System.IO;
using System.Linq;
using System.Globalization;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class WinterGrainRailScene
    {
        const string Art="Assets/Art/WinterGrainRailV01";
        const string Local="Assets/LocalWinterGrainRailV01";
        public const string ScenePath=Local+"/GrainBranchExterior.unity";
        static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
        [Serializable] sealed class Receipt
        {
            public string scope="Candidate rail exterior generated from one frozen branch document and shared graded surface. No route gameplay or train acceptance; original playable baseline retained.";
            public string curveSha256,sourceSceneHash,gradedDeltaHash;
            public int railChunks,engineeringMeshes,changedCells,terrainChunks,forestChunks,treesRemoved;
            public float maximumGroundAboveSeat;
            public WinterBranchEngineering.Span[] crossings;
            public bool sourceUnchanged,savedReopened;
        }
        static PcgBranchPresentation Configure()
        {
            var existing=AssetDatabase.LoadAssetAtPath<PcgBranchPresentation>(Art+"/Branch.asset");
            if(existing)
            {
                string selected=Environment.GetEnvironmentVariable("SNOWRAIL_BRANCH_INPUT");
                if(!string.IsNullOrEmpty(selected)&&PcgGenerationFingerprint.HashFile(selected)!=existing.expectedCurveSha256)
                {
                    string target=Art+"/"+Path.GetFileName(selected);
                    if(File.Exists(target))throw new IOException("保留已有冻结线路，不覆盖："+target);
                    File.Copy(selected,target,false);AssetDatabase.ImportAsset(target,ImportAssetOptions.ForceSynchronousImport);
                    existing.curveDocument=AssetDatabase.LoadAssetAtPath<TextAsset>(target);existing.expectedCurveSha256=PcgGenerationFingerprint.HashFile(target);
                    EditorUtility.SetDirty(existing);AssetDatabase.SaveAssets();
                }
                return existing;
            }
            if(Directory.Exists(Art))throw new IOException("支线配置目录不完整，保留现场。");
            Directory.CreateDirectory(Art);
            File.Copy(Environment.GetEnvironmentVariable("SNOWRAIL_BRANCH_INPUT"),Art+"/curve.json",false);
            File.Copy("Assets/Art/WinterFoodFreightPassV02/delta.csv",Art+"/source-delta.csv",false);AssetDatabase.Refresh();
            var profile=ScriptableObject.CreateInstance<PcgBranchPresentation>();
            profile.world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterLandscapeSource.Presentation);
            profile.curveDocument=AssetDatabase.LoadAssetAtPath<TextAsset>(Art+"/curve.json");profile.sourceDelta=AssetDatabase.LoadAssetAtPath<TextAsset>(Art+"/source-delta.csv");
            profile.destination=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>("Assets/Art/WinterGrainDepotV02/Appearance.asset");
            profile.expectedCurveSha256=PcgGenerationFingerprint.HashFile(Art+"/curve.json");
            profile.expectedTrunkPointHash="3F0F35323BD169D536FC636F0980A6FF1E2AB09CAF023095E42D54444B39EF43";
            AssetDatabase.CreateAsset(profile,Art+"/Branch.asset");AssetDatabase.SaveAssets();return profile;
        }
        public static void Build()
        {
            try
            {
                if(Directory.Exists(Local))throw new IOException("保留已有支线场景/缓存，不覆盖。");
                var config=Configure();var p=config.world;
                var source="Assets/LocalWinterGrainDepotV02/FoodBasinLoadingYard.unity";
                var report=new Receipt{sourceSceneHash=PcgGenerationFingerprint.HashFile(source),curveSha256=config.expectedCurveSha256};
                using(var lease=new PcgGenerationAssetLease(p))
                {
                    var scene=EditorSceneManager.OpenScene(source);PcgSavedWorldScene.Verify(scene);
                    var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var document=config.Read(rail);
                    var delta=config.sourceDelta.text.Split('\n').Skip(1).Where(s=>!string.IsNullOrWhiteSpace(s)).Select(s=>s.Trim().Split(','))
                        .ToDictionary(a=>int.Parse(a[0]),a=>float.Parse(a[1],CultureInfo.InvariantCulture));
                    var before=new MapProtectedSurface(map,p.sharedSurface,delta);
                    var points=PcgBranchPresentation.Points(document.curve).Select(v=>v-rail.RootOffset).ToArray();
                    var spline=new TrainRailSpline(points,document.step,1,0,0,0);
                    var graded=WinterBranchGrading.Build(config,map,before,delta,points);
                    Debug.Log("Grain branch: shared excavation ready, checking roadbed and water opening.");
                    var engineering=WinterBranchEngineering.Build(config,spline,graded.surface,document.railTopOffsetM);
                    if(engineering.physicalFootprints.Any(b=>config.destination.zones.Any(f=>Overlap(b,f.bounds))))throw new Exception("支线实际路基与粮仓外观相撞。");
                    Directory.CreateDirectory(Local);AssetDatabase.Refresh();
                    var changes=new WinterBasinScene.Report();WinterBasinScene.RebuildEnvironment(map,p,graded,changes,Local,"WinterGrainRailV01");
                    report.changedCells=graded.changed.Count;report.terrainChunks=changes.terrainChunks;report.forestChunks=changes.forestChunks;
                    var root=new GameObject("粮运支线_同源外观候选");root.transform.position=rail.RootOffset;
                    var profile=p.railSurface;
                    var steel=new PcgWhiteWorldStream("支线钢轨与枕木",root.transform,Local+"/Rail","WinterGrainRailV01/Rail",profile.detail,profile.budget,profile.material,profile.material);
                    foreach(var part in PcgRailSurfaceGeometry.Build(document.curve,rail.RootOffset,document.railTopOffsetM,profile))using(part)
                    {steel.Add(part.near,part.overview,"GrainRail"+report.railChunks.ToString("D3"));report.railChunks++;}steel.Complete();
                    var support=new PcgWhiteWorldStream("支线路基与短桥",root.transform,Local+"/Engineering","WinterGrainRailV01/Engineering",profile.detail,profile.budget,profile.material,profile.material);
                    foreach(var mesh in engineering.meshes){support.Add(mesh,mesh,mesh.name);Object.DestroyImmediate(mesh);report.engineeringMeshes++;}support.Complete();
                    var clearance=ScriptableObject.CreateInstance<PcgSiteAppearance>();clearance.zones=engineering.zones.ToArray();
                    clearance.reservedCells=PcgFootprintCells.Cover(map,clearance.zones.Select(z=>z.bounds),new int[0]);
                    AssetDatabase.CreateAsset(clearance,Art+"/RailClearance.asset");
                    report.treesRemoved=PcgSiteForestExclusion.Apply(new[]{clearance},Local+"/ClearForest","WinterGrainRailV01/ClearForest");
                    File.WriteAllLines(Art+"/graded-delta.csv",new[]{"cell,delta"}.Concat(graded.delta.OrderBy(v=>v.Key).Select(v=>v.Key+","+v.Value.ToString("R",CultureInfo.InvariantCulture))));
                    AssetDatabase.ImportAsset(Art+"/graded-delta.csv",ImportAssetOptions.ForceSynchronousImport);
                    report.gradedDeltaHash=PcgGenerationFingerprint.HashFile(Art+"/graded-delta.csv");report.crossings=engineering.spans.ToArray();report.maximumGroundAboveSeat=engineering.maximumGroundAboveSeat;
                    var layer=root.AddComponent<PcgBranchExteriorLayer>();layer.configuration=config;layer.generatedDelta=AssetDatabase.LoadAssetAtPath<TextAsset>(Art+"/graded-delta.csv");layer.curveSha256=report.curveSha256;layer.deltaSha256=report.gradedDeltaHash;
                    layer.bridgeSpans=engineering.spans.Select(s=>new Vector2(s.from,s.to)).ToArray();
                    WinterBranchFurniture.Build(config,spline,document.railTopOffsetM,layer.bridgeSpans,root.transform);
                    AssetDatabase.SaveAssets();if(!EditorSceneManager.SaveScene(scene,ScenePath,true))throw new IOException("支线外观保存失败。");
                    EditorSceneManager.OpenScene(ScenePath);PcgSavedWorldScene.Verify(EditorSceneManager.GetActiveScene());
                    report.savedReopened=Object.FindObjectOfType<PcgBranchExteriorLayer>()?.configuration==config;
                    report.sourceUnchanged=PcgGenerationFingerprint.HashFile(source)==report.sourceSceneHash;
                    if(!report.savedReopened||!report.sourceUnchanged)throw new Exception("支线保存重开或原场景保护失败。");
                    var cam=Camera.main;var chunks=Object.FindObjectsOfType<MapStreamChunk>();
                    var a=spline.PositionAt(8)+rail.RootOffset;
                    WinterTeamViews.Close(cam,chunks,"grain-terminal",a+new Vector3(-20,13,-24),a+Vector3.up,55);
                    var pass=spline.PositionAt(340)+rail.RootOffset;
                    WinterTeamViews.Close(cam,chunks,"branch-pass",pass+new Vector3(48,39,-55),pass,60);
                    if(report.crossings.Length==0)throw new Exception("预期跨水支线缺少实际桥面。");
                    var bridge=spline.PositionAt(report.crossings[Math.Min(1,report.crossings.Length-1)].from+2)+rail.RootOffset;
                    WinterTeamViews.Close(cam,chunks,"stream-crossing",bridge+new Vector3(-7,5,-9),bridge,55);
                    File.WriteAllText(Path.Combine(Output,"receipt.json"),JsonUtility.ToJson(report,true));
                }
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        static bool Overlap(Bounds a,Bounds b)=>a.min.x<b.max.x&&a.max.x>b.min.x&&a.min.z<b.max.z&&a.max.z>b.min.z;
        [MenuItem("Snowrail/聚落/打开粮运支线外观")]
        public static void Open(){if(!Application.isPlaying&&EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(ScenePath);}
    }
}

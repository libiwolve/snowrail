using System;
using System.IO;
using System.Linq;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class WinterBranchSourceReview
    {
        const string Art="Assets/Art/WinterBranchSourceV01";
        [Serializable] sealed class Receipt
        {
            public string scope="Cold generation of the real branch module only. No local input scene or cached meshes copied. Final ecology, fifth-place publication and train runtime remain separate.";
            public int railChunks,engineeringChunks,bridgeSpans,buffers,edgeSegments;
            public string curveHash,deltaHash,scene;
            public bool savedReopened,wrongSurfaceRejected,missingDestinationRejected,sourceUnchanged;
        }
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            string local=Environment.GetEnvironmentVariable("SNOWRAIL_BRANCH_LOCAL")??"Assets/LocalBranchSourceProofV01";
            try
            {
                if(!local.StartsWith("Assets/LocalBranchSourceProof",StringComparison.Ordinal)||local.Contains("..")||Directory.Exists(local))throw new IOException("支线检查必须使用新的独立本地输出目录。");
                var original=AssetDatabase.LoadAssetAtPath<PcgBranchPresentation>("Assets/Art/WinterGrainRailV01/Branch.asset");
                string originalHash=PcgGenerationFingerprint.HashFile(AssetDatabase.GetAssetPath(original));
                using(var lease=new PcgGenerationAssetLease(original))
                {
                    var world=original.world;var map=world.world.LoadMapData();var trunk=world.world.LoadFinalRail(map);
                    var deltaAsset=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Art/WinterGrainRailV01/graded-delta.csv");
                    var delta=deltaAsset.text.Split('\n').Skip(1).Where(s=>!string.IsNullOrWhiteSpace(s)).Select(s=>s.Trim().Split(','))
                        .ToDictionary(a=>int.Parse(a[0]),a=>float.Parse(a[1],CultureInfo.InvariantCulture));
                    var surface=new MapProtectedSurface(map,world.sharedSurface,delta);
                    var config=AssetDatabase.LoadAssetAtPath<PcgBranchPresentation>(Art+"/Branch.asset");
                    if(!config)
                    {
                        if(Directory.Exists(Art))throw new IOException("支线源目录不完整，保留现场。");
                        config=Object.Instantiate(original);config.finalDelta=deltaAsset;config.expectedFinalDeltaSha256=PcgBranchPresentation.Hash(deltaAsset.bytes);
                        config.railClearance=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>("Assets/Art/WinterGrainRailV01/RailClearance.asset");
                        var doc=config.Read(trunk);var spline=new TrainRailSpline(PcgBranchPresentation.Points(doc.curve).Select(v=>v-trunk.RootOffset).ToArray(),doc.step,1,0,0,0);
                        var engineering=WinterBranchEngineering.Build(config,spline,surface,doc.railTopOffsetM);
                        config.bridgeSpans=engineering.spans.Select(s=>new Vector2(s.from,s.to)).ToArray();
                        foreach(var mesh in engineering.meshes)Object.DestroyImmediate(mesh);
                        Directory.CreateDirectory(Art);AssetDatabase.Refresh();AssetDatabase.CreateAsset(config,Art+"/Branch.asset");AssetDatabase.SaveAssets();
                    }
                    var report=new Receipt{curveHash=config.expectedCurveSha256,deltaHash=config.expectedFinalDeltaSha256,bridgeSpans=config.bridgeSpans.Length};
                    try{new PcgBranchLayout(config,world.world,trunk,"wrong");}catch(InvalidOperationException){report.wrongSurfaceRejected=true;}
                    var temporary=ScriptableObject.CreateInstance<PcgLandscapeProfile>();temporary.deltaCsv=deltaAsset;
                    try{PcgBranchPreparation.Apply(new[]{config},world.world,map,trunk,temporary);}catch(InvalidOperationException e){report.missingDestinationRejected=e.Message.Contains("目的地");}
                    Object.DestroyImmediate(temporary);
                    if(!report.wrongSurfaceRejected||!report.missingDestinationRejected||map.Branches.Count!=0)throw new Exception("错误源或未登记农区没有被完整拒绝。");
                    var prepared=new PcgBranchLayout(config,world.world,trunk,config.expectedFinalDeltaSha256);
                    var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                    var root=new GameObject("支线源模块检查");root.transform.position=trunk.RootOffset;
                    string relative=Path.GetFileName(local);
                    var generated=PcgSourceBranchBuilder.Build(prepared,surface,root.transform,local+"/Branch",relative+"/Branch");
                    report.railChunks=generated.GetComponentsInChildren<MapStreamChunk>().Count(c=>c.relativeFile.Contains("/Rail/"));
                    report.engineeringChunks=generated.GetComponentsInChildren<MapStreamChunk>().Count(c=>c.relativeFile.Contains("/Engineering/"));
                    report.buffers=generated.GetComponentsInChildren<Transform>().Count(t=>t.name=="粮运终端车挡");
                    report.edgeSegments=generated.GetComponentsInChildren<Transform>().Count(t=>t.name=="桥侧边梁");
                    report.scene=local+"/BranchSource.unity";AssetDatabase.SaveAssets();
                    if(!EditorSceneManager.SaveScene(scene,report.scene))throw new IOException("支线源检查场景未保存。");
                    EditorSceneManager.OpenScene(report.scene);
                    var saved=Object.FindObjectOfType<PcgBranchExteriorLayer>();
                    report.savedReopened=saved&&saved.configuration==config&&saved.generatedDelta==deltaAsset;
                    report.sourceUnchanged=originalHash==PcgGenerationFingerprint.HashFile(AssetDatabase.GetAssetPath(original));
                    if(!report.savedReopened||!report.sourceUnchanged||report.railChunks!=10||report.engineeringChunks!=16||report.buffers!=1||report.edgeSegments!=42)
                        throw new Exception("源重建与已验收外观数量或持久化不一致。");
                    File.WriteAllText(Path.Combine(output,"receipt.json"),JsonUtility.ToJson(report,true));
                }
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}

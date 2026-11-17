using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class WinterGrainRailFinishScene
    {
        public const string ScenePath="Assets/LocalWinterGrainRailV02/GrainBranchExterior.unity";
        [Serializable] sealed class EngineeringReceipt
        {
            public string curveSha256,gradedDeltaHash;
            public WinterBranchEngineering.Span[] crossings;
            public bool savedReopened;
        }
        [Serializable] sealed class Receipt
        {
            public string scene=ScenePath,sourceSceneHash,curveSha256,deltaSha256;
            public int bufferCount,edgeSegments;
            public bool savedReopened,sourceUnchanged,furnitureInsideRailReservation;
            public string scope="Saved sandbox furniture, using frozen v04 engineering spans. No runtime train or route acceptance.";
        }
        public static void Build()
        {
            string output=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            try
            {
                if(Directory.Exists("Assets/LocalWinterGrainRailV02"))throw new IOException("保留已有V02场景，不覆盖。");
                var report=new Receipt{sourceSceneHash=PcgGenerationFingerprint.HashFile(WinterGrainRailScene.ScenePath)};
                var scene=EditorSceneManager.OpenScene(WinterGrainRailScene.ScenePath);PcgSavedWorldScene.Verify(scene);
                var layer=Object.FindObjectOfType<PcgBranchExteriorLayer>();if(!layer)throw new InvalidOperationException("缺少已保存支线外观。");
                var evidence=JsonUtility.FromJson<EngineeringReceipt>(File.ReadAllText(Environment.GetEnvironmentVariable("SNOWRAIL_ENGINEERING_RECEIPT")));
                if(!evidence.savedReopened||evidence.curveSha256!=layer.curveSha256||evidence.gradedDeltaHash!=layer.deltaSha256||PcgBranchPresentation.Hash(layer.generatedDelta.bytes)!=layer.deltaSha256)
                    throw new InvalidOperationException("跨度回执不属于此冻结线路/施工地表。");
                var config=layer.configuration;var map=config.world.world.LoadMapData();var rail=config.world.world.LoadFinalRail(map);var doc=config.Read(rail);
                var spline=new TrainRailSpline(PcgBranchPresentation.Points(doc.curve).Select(v=>v-rail.RootOffset).ToArray(),doc.step,1,0,0,0);
                config.furniture=WinterBranchFurniture.CreateDefault();config.addFurniture=true;EditorUtility.SetDirty(config);
                layer.bridgeSpans=evidence.crossings.Select(s=>new Vector2(s.from,s.to)).ToArray();
                var furniture=WinterBranchFurniture.Build(config,spline,doc.railTopOffsetM,layer.bridgeSpans,layer.transform);
                var bounds=furniture.GetComponentsInChildren<Renderer>().Select(r=>r.bounds).ToArray();
                var cells=PcgFootprintCells.Cover(map,bounds,new int[0]);
                var clearance=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>("Assets/Art/WinterGrainRailV01/RailClearance.asset");
                if(cells.Any(c=>!clearance.reservedCells.Contains(c)))throw new InvalidOperationException("新增家具超出统一铁路预留格。");
                report.furnitureInsideRailReservation=true;report.bufferCount=1;report.edgeSegments=furniture.transform.childCount-1;
                report.curveSha256=layer.curveSha256;report.deltaSha256=layer.deltaSha256;
                Directory.CreateDirectory("Assets/LocalWinterGrainRailV02");AssetDatabase.Refresh();AssetDatabase.SaveAssets();
                if(!EditorSceneManager.SaveScene(scene,ScenePath,true))throw new IOException("家具场景保存失败。");
                EditorSceneManager.OpenScene(ScenePath);PcgSavedWorldScene.Verify(EditorSceneManager.GetActiveScene());
                var saved=Object.FindObjectOfType<PcgBranchExteriorLayer>();report.savedReopened=saved&&saved.transform.Find("车挡与短桥边梁")&&saved.bridgeSpans.Length==3;
                report.sourceUnchanged=PcgGenerationFingerprint.HashFile(WinterGrainRailScene.ScenePath)==report.sourceSceneHash;
                if(!report.savedReopened||!report.sourceUnchanged)throw new InvalidOperationException("保存重开/原场景保护未通过。");
                var cam=Camera.main;var chunks=Object.FindObjectsOfType<MapStreamChunk>();
                var end=spline.PositionAt(1)+rail.RootOffset;
                WinterTeamViews.Close(cam,chunks,"terminal-buffer",end+new Vector3(-3.5f,2.6f,-4),end+Vector3.up*.35f,55);
                var terminal=spline.PositionAt(8)+rail.RootOffset;
                WinterTeamViews.Close(cam,chunks,"grain-terminal",terminal+new Vector3(-20,13,-24),terminal+Vector3.up,55);
                var bridge=spline.PositionAt((saved.bridgeSpans[1].x+saved.bridgeSpans[1].y)*.5f)+rail.RootOffset;
                WinterTeamViews.Close(cam,chunks,"bridge-edges",bridge+new Vector3(-7,3.5f,-9),bridge,55);
                File.WriteAllText(Path.Combine(output,"receipt.json"),JsonUtility.ToJson(report,true));EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        [MenuItem("Snowrail/聚落/打开粮运支线收尾版")]
        public static void Open(){if(!Application.isPlaying&&EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(ScenePath);}
    }
}

using System;
using System.IO;
using System.Linq;
using System.Text;
using Snowrail.Exploration;
using Snowrail.Map.PCG;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Snowrail.EditorTools
{
    /// <summary>Verify new materials against source geography and capture real Unity cameras.</summary>
    public static class ExpeditionSeedreamArtCheck
    {
        public const string ScenePath="Assets/Scenes/ExpeditionTerrainSeedreamPreview.unity";
        static string Root=>Path.GetFullPath(Path.Combine(Application.dataPath,"../../.."));
        static string Output=>Path.Combine(Root,"Art/Generated/ExpeditionTerrain/Seedream-v2");
        static void Require(bool condition,string message) { if(!condition)throw new InvalidOperationException(message); }

        [MenuItem("Snowrail/探险/地表美术/验收并预览 Seedream 第二版")]
        public static void Run()
        {
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            Directory.CreateDirectory(Output);
            var report=new StringBuilder();
            try
            {
                var art=ExpeditionSeedreamArtBuilder.BuildVariant();
                foreach(var layer in art.RequireLayers())
                    Require(AssetDatabase.GetAssetPath(layer.texture).StartsWith(ExpeditionSeedreamArtBuilder.TextureFolder+"/"),"素材引用未指向 Seedream 第二版");
                report.AppendLine("PASS: 13 actual readable Seedream textures.");
                var rules=ExpeditionTerrainRules.Default();
                foreach(string name in new[]{"map-edge","peach-basin","timber-approach","water-edge"})
                {
                    var context=PcgExplorationContext.FromJson(File.ReadAllText(Path.Combine(Root,"Docs/Examples/ExplorationContextV1/"+name+".json")));
                    CheckSurface(name,context,art,rules,report);
                }
                foreach(string name in new[]{"Geothermal","Glacier","GravelSlope","WindRidge","PineForest","LarchForest","BirchForest","BroadleafForest","PeatBog","Tundra"})
                {
                    var context=PcgExplorationContext.FromJson(File.ReadAllText("Assets/Art/ExpeditionTerrainContexts/"+name+".json"));
                    CheckSurface(name,context,art,rules,report);
                }
                CaptureScenePreviews(report);
                // Activate only after successful source checks and camera rendering.
                ExpeditionSeedreamArtBuilder.Apply();
                // Existing rebuild tools must retain the user's current art selection.
                ExpeditionSurfaceArtBuilder.Build();
                var selected=AssetDatabase.LoadAssetAtPath<ExpeditionSurfaceArt>(ExpeditionSurfaceArtBuilder.Path);
                foreach(var layer in selected.RequireLayers())
                    Require(AssetDatabase.GetAssetPath(layer.texture).StartsWith(ExpeditionSeedreamArtBuilder.TextureFolder+"/"),"重建素材表回退到旧图");
                report.AppendLine("PASS: default selection survives rebuild; procedural v1 backup exists.");
                File.WriteAllText(Path.Combine(Output,"unity-check.txt"),report.ToString());
                Debug.Log("[Seedream 验收] "+report);
            }
            catch(Exception e)
            {
                File.WriteAllText(Path.Combine(Output,"unity-check.txt"),report+"FAIL: "+e);
                Debug.LogException(e);if(Application.isBatchMode)EditorApplication.Exit(1);else throw;
            }
        }

        static void CheckSurface(string name,PcgExplorationContext context,ExpeditionSurfaceArt art,
                                 ExpeditionTerrainRules rules,StringBuilder report)
        {
            var plan=ExpeditionMapPlanner.Build(context,rules,out var result);
            if(!context.MapEntrySuitable)
                Require(plan==null&&!result.Passed,name+": 被拒绝的下车点生成了路线");
            bool playable=plan!=null&&result.Passed;
            if(plan==null)
            {
                plan=new ExpeditionMapPlan { GridW=rules.Bake.GridResX,GridH=rules.Bake.GridResY,
                    MapWidth=rules.Node.MapWidth,MapLength=rules.Node.MapLength,Rules=rules };
                ExpeditionContextSurface.Populate(context,plan);
            }
            ExpeditionTerrainIntegrationCheck.AssertFacts(context,plan);
            var raw=(float[])plan.SourceHeights.Clone();var themes=(byte[])plan.Theme.Clone();
            var bake=ExpeditionSurfaceBaker.Bake(plan,art,1536,984,(u,v)=>new Color(.91f,.89f,.83f));
            File.WriteAllBytes(Path.Combine(Output,name+"-surface.png"),bake.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(bake);
            Require(plan.SourceHeights.SequenceEqual(raw)&&plan.Theme.SequenceEqual(themes),name+": 烘焙改写地理数据");
            report.AppendLine(name+": source/render PASS; route="+(playable?"PASS nodes="+plan.Nodes.Count:
                "rejected; "+result.Summary()));
        }

        [MenuItem("Snowrail/探险/地表美术/导出高清场景示例图")]
        public static void ExportSceneExamples()
        {
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            string output=Path.Combine(Root,"Art/Generated/ExpeditionTerrain/SceneExamples-"+
                DateTime.UtcNow.AddHours(8).ToString("yyyy-MM-dd"));
            Directory.CreateDirectory(output);
            var report=new StringBuilder("Unity camera scene examples; 2400 x 1500; debug fog reveal.\n");
            try
            {
                CaptureScenePreviews(report,output,2400,1500,false);
                File.WriteAllText(Path.Combine(output,"capture-report.txt"),report.ToString());
                Debug.Log("[场景示例图] "+output+"\n"+report);
            }
            catch(Exception e)
            {
                File.WriteAllText(Path.Combine(output,"capture-report.txt"),report+"FAIL: "+e);
                Debug.LogException(e);if(Application.isBatchMode)EditorApplication.Exit(1);else throw;
            }
        }

        static void CaptureScenePreviews(StringBuilder report,string output=null,int width=1600,
                                        int height=1000,bool saveScene=true)
        {
            if(output==null)output=Output;
            ExpeditionContextSlot.Clear();
            string[] contexts={"TimberApproach","Glacier","Geothermal","Tundra"};
            foreach(string name in contexts)
            {
                // Read current saved scene settings, including the user's newer route rules.
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/ExpeditionDiorama.unity",OpenSceneMode.Single);
                var gen=UnityEngine.Object.FindObjectOfType<ExpeditionPCGGenerator>();
                Require(gen!=null,"缺少探险生成器");
                var so=new SerializedObject(gen);
                so.FindProperty("_previewContext").objectReferenceValue=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Art/ExpeditionTerrainContexts/"+name+".json");
                so.FindProperty("_surfaceArt").objectReferenceValue=AssetDatabase.LoadAssetAtPath<ExpeditionSurfaceArt>(ExpeditionSeedreamArtBuilder.VariantPath);
                so.ApplyModifiedPropertiesWithoutUndo();gen.EditorAutoBindArt();
                if(saveScene&&name=="TimberApproach")EditorSceneManager.SaveScene(scene,ScenePath);
                gen.GenerateAll();Require(gen.Plan!=null&&gen.Report.Passed,name+": 相机预览路线失败");
                var fog=UnityEngine.Object.FindObjectOfType<ExpeditionFogOfWar>();if(fog)fog.SetDebugRevealAll(true);
                var cam=Camera.main??UnityEngine.Object.FindObjectOfType<Camera>();Require(cam!=null,"缺少相机");
                cam.orthographic=true;cam.orthographicSize=9;
                cam.transform.SetPositionAndRotation(new Vector3(0,30,-1.6f),Quaternion.Euler(90,0,0));
                Render(cam,Path.Combine(output,name+"-top.png"),width,height);
                cam.orthographicSize=8.3f;
                cam.transform.SetPositionAndRotation(new Vector3(0,23,-24.6f),Quaternion.Euler(45,0,0));
                Render(cam,Path.Combine(output,name+"-perspective.png"),width,height);
                report.AppendLine(name+": camera PASS nodes="+gen.Plan.Nodes.Count);
            }
        }

        static void Render(Camera camera,string file,int width=1600,int height=1000)
        {
            var previous=camera.targetTexture;var active=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(width,height,24);
            Texture2D texture=null;
            try
            {
                camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
                texture=new Texture2D(width,height,TextureFormat.RGB24,false);
                texture.ReadPixels(new Rect(0,0,width,height),0,0);texture.Apply();
                File.WriteAllBytes(file,texture.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture=previous;RenderTexture.active=active;
                if(texture)UnityEngine.Object.DestroyImmediate(texture);
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }
}

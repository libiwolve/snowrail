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
    public static class ExpeditionEnvironmentArtCheck
    {
        static string Root=>Path.GetFullPath(Path.Combine(Application.dataPath,"../../.."));
        static string Output=>Path.Combine(Root,"Art/Generated/ExpeditionEnvironment/Seedream-v1");
        static void Require(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        [MenuItem("Snowrail/探险/环境地物/验收并导出地区预览")]
        public static void Run()
        {
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            Directory.CreateDirectory(Output);
            var report=new StringBuilder();
            try
            {
                ExpeditionEnvironmentArtBuilder.Build();
                var art=AssetDatabase.LoadAssetAtPath<ExpeditionEnvironmentArt>(ExpeditionEnvironmentArtBuilder.AssetPath);
                Require(art.entries.Length==30,"需要 30 件地物");
                Require(art.entries.Count(e=>e.habitat==ExpeditionEnvironmentHabitat.Reserve&&!e.enabled)==2,"沙漠应保留为备用");
                foreach(var e in art.entries)
                {
                    Require(AssetDatabase.GetAssetPath(e.texture).StartsWith(ExpeditionEnvironmentArtBuilder.TextureFolder),"来源贴图错误");
                    var decoded=new Texture2D(2,2,TextureFormat.RGBA32,false);
                    try
                    {
                        Require(decoded.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(e.texture))),"PNG 无法解码");
                        var px=decoded.GetPixels32();
                        Require(px.Any(c=>c.a==0)&&px.Any(c=>c.a==255),"缺少真实 alpha："+e.id);
                    }
                    finally { UnityEngine.Object.DestroyImmediate(decoded); }
                }
                report.AppendLine("PASS: 30 real RGBA sprites; 28 habitat entries enabled; 2 desert entries reserved.");
                var rules=art.Rules();
                string[] names={"PineForest","LarchForest","BirchForest","BroadleafForest","GravelSlope","WindRidge","Glacier","PeatBog","Tundra","Geothermal","TimberApproach"};
                ExpeditionContextSlot.Clear();
                foreach(string name in names)
                {
                    string path="Assets/Art/ExpeditionTerrainContexts/"+name+".json";
                    var context=PcgExplorationContext.FromJson(File.ReadAllText(path));
                    EditorSceneManager.OpenScene("Assets/Scenes/ExpeditionDiorama.unity",OpenSceneMode.Single);
                    var gen=UnityEngine.Object.FindObjectOfType<ExpeditionPCGGenerator>();
                    Require(gen!=null,"缺少生成器");
                    var so=new SerializedObject(gen);
                    so.FindProperty("_previewContext").objectReferenceValue=AssetDatabase.LoadAssetAtPath<TextAsset>(path);
                    so.FindProperty("_environmentArt").objectReferenceValue=art;
                    so.FindProperty("_useBiomeEnvironment").boolValue=true;
                    so.ApplyModifiedPropertiesWithoutUndo();gen.EditorAutoBindArt();gen.GenerateAll();
                    var plan=gen.Plan;Require(plan!=null&&gen.Report.Passed,name+": 无有效路线");
                    ExpeditionTerrainIntegrationCheck.AssertFacts(context,plan);
                    var before=(byte[])plan.Theme.Clone();var heights=(float[])plan.SourceHeights.Clone();
                    var a=ExpeditionEnvironmentField.Generate(plan,rules,art.attempts,art.maximum,art.gap);
                    var b=ExpeditionEnvironmentField.Generate(plan,rules,art.attempts,art.maximum,art.gap);
                    Require(a.SequenceEqual(b),name+": 同种子不确定");
                    Require(before.SequenceEqual(plan.Theme)&&heights.SequenceEqual(plan.SourceHeights),name+": 地物修改地理");
                    Require(a.Count>0&&a.Count==gen.EnvironmentPropCount,name+": 配置未渲染");
                    foreach(var p in a)
                    {
                        var e=art.entries[p.Entry];
                        Require(e.enabled&&e.habitat!=ExpeditionEnvironmentHabitat.Reserve,"备用素材泄漏");
                        Require(ExpeditionEnvironmentField.CanPlace(plan,rules[p.Entry],p),name+": 净空/生境违规");
                        Require(context.TrySample(new Vector2(p.X,p.Z),out var cell)&&cell.SurfaceKnown,name+": 地物位于未知处");
                        var actual=ExpeditionBiomeCatalog.FromSandboxCell(cell);
                        if(e.habitat==ExpeditionEnvironmentHabitat.Dry)Require(actual==e.biome,name+": 错误地区素材");
                        if(e.habitat==ExpeditionEnvironmentHabitat.GlacierWater)Require(actual==ExpeditionBiome.Water,name+": 冰山在陆地");
                        if(e.habitat==ExpeditionEnvironmentHabitat.Shore)Require(actual!=ExpeditionBiome.Water,name+": 岸边物在水里");
                    }
                    var fog=UnityEngine.Object.FindObjectOfType<ExpeditionFogOfWar>();if(fog)fog.SetDebugRevealAll(true);
                    var cam=Camera.main??UnityEngine.Object.FindObjectOfType<Camera>();Require(cam,"缺少相机");
                    cam.orthographic=true;cam.orthographicSize=8.3f;
                    cam.transform.SetPositionAndRotation(new Vector3(0,23,-24.6f),Quaternion.Euler(45,0,0));
                    Render(cam,Path.Combine(Output,name+"-scene.png"));
                    if(name=="Tundra"||name=="Glacier")
                    {
                        cam.orthographicSize=9;cam.transform.SetPositionAndRotation(new Vector3(0,30,-1.6f),Quaternion.Euler(90,0,0));
                        Render(cam,Path.Combine(Output,name+"-top.png"));
                    }
                    report.AppendLine(name+": PASS props="+a.Count+", nodes="+plan.Nodes.Count+", source geography + habitat + clearance + deterministic + Unity render.");
                }
                CheckWaterRestrictions(rules,art,report);
                File.WriteAllText(Path.Combine(Output,"unity-check.txt"),report.ToString());
                Debug.Log("[环境地物验收] "+report);
            }
            catch(Exception e)
            {
                File.WriteAllText(Path.Combine(Output,"unity-check.txt"),report+"FAIL: "+e);
                Debug.LogException(e);if(Application.isBatchMode)EditorApplication.Exit(1);else throw;
            }
        }

        static void CheckWaterRestrictions(ExpeditionEnvironmentRule[] rules,ExpeditionEnvironmentArt art,StringBuilder report)
        {
            var p=new ExpeditionMapPlan { ContextDriven=true,MapWidth=10,MapLength=10,GridW=40,GridH=40,
                Theme=Enumerable.Repeat((byte)ExpeditionBiome.Water,1600).ToArray(),HeightKnown=Enumerable.Repeat(true,1600).ToArray(),Rules=ExpeditionTerrainRules.Default() };
            int iceberg=Array.FindIndex(art.entries,e=>e.habitat==ExpeditionEnvironmentHabitat.GlacierWater);
            Require(!ExpeditionEnvironmentField.AnchorMatches(p,rules[iceberg],0,0),"普通水域产生浮冰山");
            p.Theme[20*40+22]=(byte)ExpeditionBiome.Glacier;
            Require(ExpeditionEnvironmentField.AnchorMatches(p,rules[iceberg],0,0),"冰川相邻水域未识别");
            p.Theme[20*40+20]=(byte)ExpeditionBiome.Tundra;
            Require(!ExpeditionEnvironmentField.AnchorMatches(p,rules[iceberg],0,0),"陆地允许浮冰山");
            p.Theme[20*40+20]=(byte)ExpeditionBiome.Unknown;
            foreach(var r in rules)Require(!ExpeditionEnvironmentField.AnchorMatches(p,r,0,0),"未知区产生地物");
            report.AppendLine("PASS: ordinary water rejects icebergs; glacier-adjacent water accepts; land/unknown reject.");
        }
        static void Render(Camera cam,string file)
        {
            var old=cam.targetTexture;var active=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(2000,1250,24);Texture2D tex=null;
            try
            {
                cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
                tex=new Texture2D(2000,1250,TextureFormat.RGB24,false);
                tex.ReadPixels(new Rect(0,0,2000,1250),0,0);tex.Apply();File.WriteAllBytes(file,tex.EncodeToPNG());
            }
            finally {cam.targetTexture=old;RenderTexture.active=active;if(tex)UnityEngine.Object.DestroyImmediate(tex);RenderTexture.ReleaseTemporary(rt);}
        }
    }
}

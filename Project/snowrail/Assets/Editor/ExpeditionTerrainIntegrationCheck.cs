using System;
using System.Collections.Generic;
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
    public static class ExpeditionTerrainIntegrationCheck
    {
        static string Root=>System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,"../../.."));
        static string Output=>System.IO.Path.Combine(Root,"Art/Generated/ExpeditionTerrain");
        static void Require(bool value,string message){if(!value)throw new InvalidOperationException(message);}

        [MenuItem("Snowrail/探险/验证路径地形与植被净空")]
        public static void CheckPathClearance()
        {
            string contextPath = System.IO.Path.Combine(Root, "Docs/Examples/ExplorationContextV1/timber-approach.json");
            var context = PcgExplorationContext.FromJson(File.ReadAllText(contextPath));
            ExpeditionTerrainRules rules = ExpeditionTerrainRules.Default();
            ExpeditionMapPlan plan = ExpeditionMapPlanner.Build(context, rules, out ExpeditionMapReport report);
            Require(plan != null && report != null && report.Passed, "沙盘上下文路径地图生成失败：" + report?.Summary());
            AssertFacts(context, plan);
            AssertContextPathValidatorRejectsMountain(plan);
            AssertWorldArtPathMask(context, plan);
            Debug.Log("[探险路径净空] PASS context=timber-approach，山体验证拒绝、树/石/灌木净空通过。");
        }

        [MenuItem("Snowrail/探险/验证沙盘地形与多地表")]
        public static void Run()
        {
            Directory.CreateDirectory(Output);var report=new StringBuilder();
            try
            {
                ExpeditionSurfaceArtBuilder.Build();
                var art=AssetDatabase.LoadAssetAtPath<ExpeditionSurfaceArt>(ExpeditionSurfaceArtBuilder.Path);
                Require(art.RequireLayers().Length==13,"13 类素材未完整接线");
                var rules=ExpeditionTerrainRules.Default();
                foreach(string name in new[]{"map-edge","peach-basin","timber-approach","water-edge"})
                {
                    var context=PcgExplorationContext.FromJson(File.ReadAllText(System.IO.Path.Combine(Root,"Docs/Examples/ExplorationContextV1/"+name+".json")));
                    var plan=ExpeditionMapPlanner.Build(context,rules,out var result);
                    if(!context.MapEntrySuitable)
                    {
                        Require(plan==null&&!result.Passed,"水面下车没有拒绝");
                        report.AppendLine(name+": expected rejection "+context.Area.Rejection);continue;
                    }
                    Require(plan!=null&&result.Passed,name+": "+result.Summary());
                    AssertFacts(context,plan);
                    if (name == "timber-approach")
                    {
                        AssertContextPathValidatorRejectsMountain(plan);
                        AssertWorldArtPathMask(context, plan);
                    }
                    var repeated=ExpeditionMapPlanner.Build(context,rules,out var again);
                    Require(repeated!=null&&again.Passed,"重复生成失败");
                    Require(plan.Theme.SequenceEqual(repeated.Theme)&&plan.SourceHeights.SequenceEqual(repeated.SourceHeights),"重复生成改变地理");
                    Require(plan.Nodes.Count==repeated.Nodes.Count,"重复生成改变节点数量");
                    for(int i=0;i<plan.Nodes.Count;i++)Require(plan.Nodes[i].X==repeated.Nodes[i].X&&plan.Nodes[i].Z==repeated.Nodes[i].Z&&plan.Nodes[i].Links.SequenceEqual(repeated.Nodes[i].Links),"重复生成改变节点");
                    var bake=ExpeditionSurfaceBaker.Bake(plan,art,1536,984,(u,v)=>new Color(.91f,.89f,.83f));
                    File.WriteAllBytes(System.IO.Path.Combine(Output,name+"-surface.png"),bake.EncodeToPNG());UnityEngine.Object.DestroyImmediate(bake);
                    report.AppendLine(name+": PASS nodes="+plan.Nodes.Count+" unknown="+plan.Theme.Count(t=>t==255)+" actualWater="+plan.Theme.Count(t=>t==11)+" hard="+result.HardViolationCount);
                }
                // Water sample remains unsuitable for entry; its geography must still be renderable exactly.
                var shore=PcgExplorationContext.FromJson(File.ReadAllText(System.IO.Path.Combine(Root,"Docs/Examples/ExplorationContextV1/water-edge.json")));
                var surface=new ExpeditionMapPlan{GridW=424,GridH=272,MapWidth=25.46f,MapLength=16.26f,Rules=rules};
                ExpeditionContextSurface.Populate(shore,surface);AssertFacts(shore,surface);
                Require(surface.Theme.Contains((byte)11)&&surface.Theme.Contains((byte)255),"水域/边界测试没有覆盖");
                var shoreBake=ExpeditionSurfaceBaker.Bake(surface,art,1536,984,(u,v)=>new Color(.91f,.89f,.83f));
                File.WriteAllBytes(System.IO.Path.Combine(Output,"water-edge-surface-only.png"),shoreBake.EncodeToPNG());UnityEngine.Object.DestroyImmediate(shoreBake);
                foreach(string name in new[]{"Geothermal","Glacier","GravelSlope","WindRidge","PineForest","LarchForest","BirchForest","BroadleafForest","PeatBog","Tundra"})
                {
                    var context=PcgExplorationContext.FromJson(File.ReadAllText("Assets/Art/ExpeditionTerrainContexts/"+name+".json"));
                    var plan=ExpeditionMapPlanner.Build(context,rules,out var result);
                    Require(plan!=null&&result.Passed,name+": "+result.Summary());
                    AssertFacts(context,plan);
                    var heights=(float[])plan.Height.Clone();var rawHeights=(float[])plan.SourceHeights.Clone();
                    var themes=(byte[])plan.Theme.Clone();
                    var bake=ExpeditionSurfaceBaker.Bake(plan,art,1536,984,(u,v)=>new Color(.91f,.89f,.83f));
                    File.WriteAllBytes(System.IO.Path.Combine(Output,name+"-surface.png"),bake.EncodeToPNG());UnityEngine.Object.DestroyImmediate(bake);
                    Require(plan.Height.SequenceEqual(heights)&&plan.SourceHeights.SequenceEqual(rawHeights)&&plan.Theme.SequenceEqual(themes),"烘焙改变地理数据");
                    report.AppendLine(name+": PASS actual cell="+context.Area.CenterCell+" nodes="+plan.Nodes.Count+" hard="+result.HardViolationCount);
                }
                var legacy=ExpeditionMapPlanner.Build(20261024,rules,out var legacyReport);
                Require(legacy!=null&&legacyReport.Passed,"随机预览回归失败："+legacyReport.Summary());
                report.AppendLine("legacy seed-only: PASS");
                report.AppendLine("PASS: source cell IDs, exact biome/water/unknown masks, source heights, endpoint themes, land-only edges, deterministic output, 13 readable textures.");
                File.WriteAllText(System.IO.Path.Combine(Output,"integration-check.txt"),report.ToString());Debug.Log("[地形接线验收] "+report);
            }
            catch(Exception e)
            {
                File.WriteAllText(System.IO.Path.Combine(Output,"integration-check.txt"),report+Environment.NewLine+"FAIL: "+e);
                Debug.LogException(e);if(Application.isBatchMode)EditorApplication.Exit(1);else throw;
            }
        }
        public static void AssertFacts(PcgExplorationContext context,ExpeditionMapPlan plan)
        {
            for(int y=0;y<plan.GridH;y++)for(int x=0;x<plan.GridW;x++)
            {
                int i=y*plan.GridW+x;float px=-plan.MapWidth/2+(x+.5f)/plan.GridW*plan.MapWidth,pz=-plan.MapLength/2+(y+.5f)/plan.GridH*plan.MapLength;
                bool known=context.TrySample(new Vector2(px,pz),out var cell);
                if(!known){Require(plan.Theme[i]==255&&plan.SourceCellIds[i]==-1,"范围外补造地形");continue;}
                Require(plan.SourceCellIds[i]==cell.CellId,"地形来源身份改变");
                Require(plan.Theme[i]==(byte)ExpeditionBiomeCatalog.FromSandboxCell(cell),"地表被覆写");
                Require((plan.Feature[i]==2)==(cell.HasWater||cell.IsLake||cell.IsRiver||cell.Terrain=="Water"),"水体改变");
                Require((plan.Feature[i]==1)==(cell.Terrain=="Mountain"&&plan.Theme[i]!=11),"凭空增加/移除山体");
                if(cell.SurfaceKnown)Require(plan.SourceHeights[i]==cell.MapLocalCenter.y,"真实高度改变");
            }
            for(int i=0;i<plan.Nodes.Count;i++)
            {
                var n=plan.Nodes[i];Require(context.TrySample(new Vector2(n.X,n.Z),out var cell),"节点落在快照外");
                Require(plan.NodeTheme[i]==ExpeditionBiomeCatalog.FromSandboxCell(cell),"节点/起终点地形不符");
                Require(ExpeditionContextSurface.CanStand(context,n.X,n.Z,plan.Rules.Node.StandRadius),"节点站台落水或范围外");
                float corridor = Mathf.Max(plan.Rules.Prop.LinkCorridorHalfWidth, plan.Rules.Link.HalfWidth);
                foreach(int j in n.Links)Require(ExpeditionContextSurface.LandSegment(context,n.X,n.Z,
                    plan.Nodes[j].X,plan.Nodes[j].Z,corridor),"连线跨水、未知区域或阻挡地形");
            }
            Require(plan.Features.Count==0&&plan.Drifts.Count==0,"上下文图仍使用随机山湖/雪堆");
        }

        private static void AssertContextPathValidatorRejectsMountain(ExpeditionMapPlan plan)
        {
            int from = -1, to = -1;
            float longest = 0f;
            for (int i = 0; i < plan.Nodes.Count; i++)
            {
                int[] links = plan.Nodes[i].Links;
                if (links == null) continue;
                for (int j = 0; j < links.Length; j++)
                {
                    int target = links[j];
                    if (target <= i || target >= plan.Nodes.Count) continue;
                    float dx = plan.Nodes[target].X - plan.Nodes[i].X;
                    float dz = plan.Nodes[target].Z - plan.Nodes[i].Z;
                    float length = dx * dx + dz * dz;
                    if (length <= longest) continue;
                    longest = length;
                    from = i;
                    to = target;
                }
            }
            Require(from >= 0 && to >= 0, "缺少可测试的沙盘路径");

            ExpeditionNodeSpec a = plan.Nodes[from], b = plan.Nodes[to];
            float x = Mathf.Lerp(a.X, b.X, 0.5f);
            float z = Mathf.Lerp(a.Z, b.Z, 0.5f);
            int gx = Mathf.Clamp((int)((x + plan.MapWidth * 0.5f) / plan.MapWidth * plan.GridW), 0, plan.GridW - 1);
            int gy = Mathf.Clamp((int)((z + plan.MapLength * 0.5f) / plan.MapLength * plan.GridH), 0, plan.GridH - 1);
            int index = gy * plan.GridW + gx;
            byte previousTheme = plan.Theme[index];
            byte previousFeature = plan.Feature[index];
            try
            {
                plan.Theme[index] = (byte)ExpeditionBiome.GravelSlope;
                plan.Feature[index] = (byte)ExpeditionFeatureKind.Mountain;
                bool rejected = ExpeditionTerrainValidator.Validate(plan).Any(violation =>
                    violation.RuleId == ExpeditionRuleId.Links && violation.Message.Contains("沙盘路径"));
                Require(rejected, "Validator 接受了穿过山地的沙盘路径");
            }
            finally
            {
                plan.Theme[index] = previousTheme;
                plan.Feature[index] = previousFeature;
            }
        }

        private static void AssertWorldArtPathMask(PcgExplorationContext context, ExpeditionMapPlan plan)
        {
            var worldArt = Resources.Load<ExpeditionWorldArt>("Expedition/ExpeditionWorld");
            Require(worldArt != null, "缺少探险沙盘美术配置");
            MapData data = ExpeditionContextMapData.Build(context, plan, worldArt, out _, out _);
            var paths = new List<Vector3[]>();
            for (int i = 0; i < plan.Nodes.Count; i++)
            {
                int[] links = plan.Nodes[i].Links;
                if (links == null) continue;
                for (int j = 0; j < links.Length; j++)
                {
                    int target = links[j];
                    if (target <= i || target >= plan.Nodes.Count) continue;
                    paths.Add(new[]
                    {
                        new Vector3(plan.Nodes[i].X, 0f, plan.Nodes[i].Z),
                        new Vector3(plan.Nodes[target].X, 0f, plan.Nodes[target].Z),
                    });
                }
            }
            Require(paths.Count > 0, "沙盘节点没有连线");

            PcgClearanceSettings clearance = worldArt.settings != null ? worldArt.settings.clearance : null;
            bool destroyClearance = clearance == null;
            if (destroyClearance) clearance = ScriptableObject.CreateInstance<PcgClearanceSettings>();
            try
            {
                PcgPlacementMask mask = PcgPlacementMask.ForPaths(data, clearance, paths);
                Vector3[] path = paths[0];
                float x = (path[0].x + path[1].x) * 0.5f;
                float z = (path[0].z + path[1].z) * 0.5f;
                Require(mask.Blocks(x, z, true, 0.92f), "路径净空允许树冠放在路径上");
                Require(mask.Blocks(x, z, false, 0.20f), "路径净空允许石块/灌木放在路径上");
            }
            finally
            {
                if (destroyClearance) UnityEngine.Object.DestroyImmediate(clearance);
            }
        }
        [MenuItem("Snowrail/探险/生成沙盘地形验收场景")]
        public static void BuildPreview()
        {
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            Directory.CreateDirectory(Output);
            ExpeditionContextSlot.Clear();
            const string folder="Assets/Art/ExpeditionTerrainContexts";
            Directory.CreateDirectory(folder);
            File.Copy(System.IO.Path.Combine(Root,"Docs/Examples/ExplorationContextV1/timber-approach.json"),folder+"/TimberApproach.json",true);
            AssetDatabase.Refresh();
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/ExpeditionDiorama.unity",OpenSceneMode.Single);
            var gen=UnityEngine.Object.FindObjectOfType<ExpeditionPCGGenerator>();Require(gen!=null,"缺少生成器");
            var so=new SerializedObject(gen);so.FindProperty("_previewContext").objectReferenceValue=AssetDatabase.LoadAssetAtPath<TextAsset>(folder+"/TimberApproach.json");
            so.FindProperty("_surfaceArt").objectReferenceValue=AssetDatabase.LoadAssetAtPath<ExpeditionSurfaceArt>(ExpeditionSurfaceArtBuilder.Path);so.ApplyModifiedPropertiesWithoutUndo();
            gen.EditorAutoBindArt();
            // Save configuration before creating transient runtime meshes/materials/textures.
            EditorSceneManager.SaveScene(scene,"Assets/Scenes/ExpeditionTerrainPreview.unity");
            CapturePreview(gen,"timber-approach");
            foreach(string name in new[]{"Glacier","Geothermal","Tundra"})
            {
                EditorSceneManager.OpenScene("Assets/Scenes/ExpeditionTerrainPreview.unity",OpenSceneMode.Single);
                gen=UnityEngine.Object.FindObjectOfType<ExpeditionPCGGenerator>();
                so=new SerializedObject(gen);
                so.FindProperty("_previewContext").objectReferenceValue=AssetDatabase.LoadAssetAtPath<TextAsset>(folder+"/"+name+".json");
                so.ApplyModifiedPropertiesWithoutUndo();gen.EditorAutoBindArt();CapturePreview(gen,name);
            }
            Debug.Log("[地形接线验收] 四种地形共八张相机截图完成；独立场景默认林材镇。");
        }
        public static void VerifyAndPreview()
        {
            Run();BuildPreview();
        }
        static void CapturePreview(ExpeditionPCGGenerator gen,string name)
        {
            gen.GenerateAll();Require(gen.Plan!=null&&gen.Report.Passed,name+" 真实沙盘预览生成失败");
            var fog=UnityEngine.Object.FindObjectOfType<ExpeditionFogOfWar>();if(fog)fog.SetDebugRevealAll(true);
            var cam=Camera.main??UnityEngine.Object.FindObjectOfType<Camera>();Require(cam!=null,"缺少相机");
            cam.orthographic=true;cam.orthographicSize=9.0f;cam.transform.position=new Vector3(0,30,-1.6f);cam.transform.rotation=Quaternion.Euler(90,0,0);
            RenderCamera(cam,System.IO.Path.Combine(Output,name+"-top.png"));
            cam.orthographicSize=8.3f;cam.transform.position=new Vector3(0,23,-24.6f);cam.transform.rotation=Quaternion.Euler(45,0,0);
            RenderCamera(cam,System.IO.Path.Combine(Output,name+"-perspective.png"));
            Debug.Log("[地形相机] "+name+" PASS nodes="+gen.Plan.Nodes.Count);
        }
        static void RenderCamera(Camera cam,string path)
        {
            var rt=RenderTexture.GetTemporary(1600,1000,24);var previous=cam.targetTexture;var active=RenderTexture.active;
            cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
            var texture=new Texture2D(1600,1000,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1600,1000),0,0);texture.Apply();
            File.WriteAllBytes(path,texture.EncodeToPNG());cam.targetTexture=previous;RenderTexture.active=active;
            UnityEngine.Object.DestroyImmediate(texture);RenderTexture.ReleaseTemporary(rt);
        }
    }
}

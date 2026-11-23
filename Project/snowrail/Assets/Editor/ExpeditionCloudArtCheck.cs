using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Snowrail.Exploration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snowrail.EditorTools
{
    /// <summary>真实生成、数值、交互和相机验收；不保存共享场景。</summary>
    public static class ExpeditionCloudArtCheck
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static string Output
        {
            get
            {
                string configured = Environment.GetEnvironmentVariable("SNOWRAIL_CLOUD_OUTPUT");
                if (!string.IsNullOrEmpty(configured)) return configured;
                string root = Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
                return Path.Combine(root, "Art/Generated/ExpeditionClouds/Validation");
            }
        }

        [MenuItem("Snowrail/探险/验收漂浮式战争迷雾")]
        public static void Run()
        {
            Directory.CreateDirectory(Output);
            var report = new StringBuilder();
            try
            {
                EditorSceneManager.OpenScene("Assets/Scenes/ExpeditionDiorama.unity", OpenSceneMode.Single);
                var generator = UnityEngine.Object.FindObjectOfType<ExpeditionPCGGenerator>();
                Require(generator != null, "缺少探险生成器");
                generator.EditorAutoBindArt();
                generator.GenerateAll();
                var fog = generator.GetComponent<ExpeditionFogOfWar>();
                Require(fog != null, "生成器没有接入 ExpeditionFogOfWar");
                fog.RefreshCloudHeight();
                var visual = fog.CloudVisual;
                Require(fog.UsesWorldFog && visual != null && visual.HasVisual, "漂浮式 3D 云层未生成");
                var art = Resources.Load<ExpeditionCloudArt>("Expedition/WarClouds");
                Require(art != null, "缺少 3D 云层配置");
                art.Validate();

                var cloudRoot = visual.Root;
                var cloudRenderers = cloudRoot.GetComponentsInChildren<MeshRenderer>(true);
                Require(cloudRenderers.Length == visual.ChunkCount, "云分块统计不一致");
                Require(visual.CloudCount > 0 && visual.ChunkCount <= 80, "云团布局或合批异常");
                Require(visual.TriangleCount > 0 && visual.TriangleCount < 1000000, "云网格超出本轮性能预算");
                Require(cloudRoot.GetComponentsInChildren<Collider>(true).Length == 0, "云层不得有 Collider");

                Material shared = null;
                int actualTriangles = 0;
                for (int i = 0; i < cloudRenderers.Length; i++)
                {
                    var renderer = cloudRenderers[i];
                    Require(renderer.shadowCastingMode == ShadowCastingMode.Off && !renderer.receiveShadows,
                        "云层不能把地图投影照黑");
                    if (shared == null) shared = renderer.sharedMaterial;
                    Require(renderer.sharedMaterial == shared, "每个云分块必须共享同一材质");
                    Require(shared != null && shared.shader == art.cloudShader, "云层材质或着色器空槽");
                    Require(shared.GetTexture("_FogTex") != null, "云层缺少揭雾覆盖度纹理");
                    Require(shared.GetTexture("_HeightTex") != null && shared.GetFloat("_HasHeightTex") > 0.5f,
                        "云层揭雾投影没有使用沙盘地形高度");
                    var filter = renderer.GetComponent<MeshFilter>();
                    Require(filter != null && filter.sharedMesh != null, "云分块缺少网格");
                    actualTriangles += filter.sharedMesh.triangles.Length / 3;
                }
                Require(actualTriangles == visual.TriangleCount, "云三角面统计不一致");
                Require(visual.BaseY >= visual.CeilingY + art.baseClearance + visual.AngleLift - 0.02f,
                    "云层没有按地形高程及视角安全抬升");
                report.AppendLine("PASS worldFog chunks=" + visual.ChunkCount + " clouds=" + visual.CloudCount
                    + " triangles=" + visual.TriangleCount + " sharedMaterial=1 colliders=0");
                report.AppendLine("PASS terrainY=" + visual.CeilingY.ToString("F3") + " cloudBaseY=" + visual.BaseY.ToString("F3")
                    + " pitch=" + visual.ViewPitch.ToString("F1") + " angleLift=" + visual.AngleLift.ToString("F3"));

                var graph = generator.GetComponent<ExplorationGraph>();
                var system = generator.GetComponent<ExplorationSystem>();
                Require(graph != null && system != null && graph.Nodes.Count > 1, "节点图或探险系统缺失");
                // 编辑器探针不会执行 Installer.Awake，显式补上它在 Play 中的图绑定。
                system.SetGraph(graph);
                Require(system.EnterExpedition(Snowrail.Core.HexCoord.Zero), "无法进入探险");
                fog.SetDebugRevealAll(false);
                string start = graph.StartNodeId;
                Require(graph.TryGetNode(start, out var startNode) && startNode.Neighbours.Length > 0,
                    "起点没有相邻节点");
                string next = startNode.Neighbours[0];
                string unknown = graph.Nodes.Select(n => n.Id).FirstOrDefault(id => !Visible(fog).Contains(id));
                Require(!string.IsNullOrEmpty(unknown), "地图太小，无法检查未知区域");
                Require(Clickable(fog).Contains(start) && Clickable(fog).Contains(next), "起点或相邻节点应可点击");
                Require(!Clickable(fog).Contains(unknown), "未知节点不应可点击");
                Require(CoverageAt(fog, generator.Plan, startNode.Position) > 0.99f, "起点覆盖度应完全揭开");
                Require(graph.TryGetNode(unknown, out var unknownNode), "未知节点读取失败");
                Require(CoverageAt(fog, generator.Plan, unknownNode.Position) < 0.01f, "未知节点覆盖度应保持未揭开");

                InstallTransientInteraction(graph);
                typeof(ExpeditionFogOfWar).GetMethod("CacheAnchors", Private).Invoke(fog, null);
                fog.SetDebugRevealAll(false);
                Require(InteractionMatches(graph, fog), "初始节点 Collider/View 与可见规则不一致");
                report.AppendLine("PASS initial rules start=" + start + " clickableNeighbour=" + next + " hidden=" + unknown);

                var camera = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>();
                Require(camera != null, "缺少验收相机");
                var rig = camera.GetComponent<ExpeditionMapCameraRig>();
                Require(rig != null, "相机缺少 ExpeditionMapCameraRig");
                rig.FocusOn(new Vector2(startNode.Position.x, startNode.Position.z));
                SetRigZoom(rig, 7.9f);
                fog.RefreshCloudHeight();
                float overheadBase = visual.BaseY;
                RenderCamera(camera, Path.Combine(Output, "fog-overhead-76.png"));
                SetRigZoom(rig, 3.2f);
                fog.RefreshCloudHeight();
                float obliqueBase = visual.BaseY;
                Require(obliqueBase > overheadBase + 0.4f, "镜头变平时云层没有随视角抬高");
                RenderCamera(camera, Path.Combine(Output, "fog-oblique-42.png"));
                report.AppendLine("PASS pitch-height overhead=" + overheadBase.ToString("F3")
                    + " oblique=" + obliqueBase.ToString("F3") + " projectedHeight=follows-camera");

                fog.SetDebugRevealAll(true);
                Require(Coverage(fog).All(value => Mathf.Abs(value - 1f) < 0.001f), "调试全揭开遮罩无效");
                SetRigZoom(rig, 7.9f);
                fog.RefreshCloudHeight();
                RenderCamera(camera, Path.Combine(Output, "fog-revealed-map.png"));
                fog.SetDebugRevealAll(false);

                system.MoveToNode(next);
                Require(system.CurrentNodeId == next, "节点移动未生效");
                Require(Visible(fog).Contains(start) && Visible(fog).Contains(next), "访问过节点没有保持可见");
                Require(Clickable(fog).Contains(next), "到达后当前节点不可点击");
                Require(InteractionMatches(graph, fog), "移动后节点 Collider/View 与可见规则不一致");
                Require(graph.TryGetNode(next, out var nextNode), "目的节点读取失败");
                Require(TargetCoverageAt(fog, generator.Plan, startNode.Position) > 0.99f, "走过节点目标覆盖度丢失");
                Require(TargetCoverageAt(fog, generator.Plan, nextNode.Position) > 0.99f, "新节点目标覆盖度未揭开");
                Snap(fog);
                rig.FocusOn(new Vector2(nextNode.Position.x, nextNode.Position.z));
                SetRigZoom(rig, 4.8f);
                fog.RefreshCloudHeight();
                RenderCamera(camera, Path.Combine(Output, "fog-after-move.png"));
                report.AppendLine("PASS move " + start + " -> " + next + "; visited remains visible; interaction refreshed");

                var oldMeshes = cloudRenderers.Select(r => r.GetComponent<MeshFilter>().sharedMesh).ToArray();
                int oldChunks = cloudRenderers.Length;
                generator.GenerateAll();
                fog = generator.GetComponent<ExpeditionFogOfWar>();
                fog.RefreshCloudHeight();
                Require(fog.UsesWorldFog && fog.CloudVisual.ChunkCount == oldChunks, "重复生成后 3D 云层未重建");
                Require(generator.GetComponentsInChildren<Transform>(true).Count(t => t.name == "FogOfWar_Clouds") == 1,
                    "重复生成残留多个云层根");
                Require(oldMeshes.All(mesh => mesh == null), "重复生成没有释放旧云网格");
                report.AppendLine("PASS regeneration roots=1 oldMeshesReleased=true chunks=" + fog.CloudVisual.ChunkCount);

                File.WriteAllText(Path.Combine(Output, "cloud-check.txt"), report.ToString());
                Debug.Log("[云层验收] " + report);
            }
            catch (Exception exception)
            {
                File.WriteAllText(Path.Combine(Output, "cloud-check.txt"), report + Environment.NewLine + "FAIL: " + exception);
                Debug.LogException(exception);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw;
            }
        }

        private static HashSet<string> Visible(ExpeditionFogOfWar fog) =>
            (HashSet<string>)typeof(ExpeditionFogOfWar).GetField("_visible", Private).GetValue(fog);

        private static HashSet<string> Clickable(ExpeditionFogOfWar fog) =>
            (HashSet<string>)typeof(ExpeditionFogOfWar).GetField("_clickable", Private).GetValue(fog);

        private static float[] Coverage(ExpeditionFogOfWar fog) =>
            (float[])typeof(ExpeditionFogOfWar).GetField("_coverage", Private).GetValue(fog);

        private static byte[] TargetCoverage(ExpeditionFogOfWar fog) =>
            (byte[])typeof(ExpeditionFogOfWar).GetField("_targetCoverage", Private).GetValue(fog);

        private static float CoverageAt(ExpeditionFogOfWar fog, ExpeditionMapPlan plan, Vector3 position)
        {
            int index = MaskIndex(plan, position);
            return Coverage(fog)[index];
        }

        private static float TargetCoverageAt(ExpeditionFogOfWar fog, ExpeditionMapPlan plan, Vector3 position)
        {
            int index = MaskIndex(plan, position);
            return TargetCoverage(fog)[index] / 255f;
        }

        private static int MaskIndex(ExpeditionMapPlan plan, Vector3 position)
        {
            int x = Mathf.Clamp(Mathf.RoundToInt((position.x + plan.MapWidth * 0.5f) / plan.MapWidth * 511f), 0, 511);
            int y = Mathf.Clamp(Mathf.RoundToInt((position.z - plan.Rules.Node.MapCenterZ + plan.MapLength * 0.5f) / plan.MapLength * 327f), 0, 327);
            return y * 512 + x;
        }

        private static void Snap(ExpeditionFogOfWar fog) =>
            typeof(ExpeditionFogOfWar).GetMethod("RefreshNow", Private).Invoke(fog, new object[] { true });

        private static void InstallTransientInteraction(ExplorationGraph graph)
        {
            for (int i = 0; i < graph.Nodes.Count; i++)
            {
                string name = "BP_N_" + graph.Nodes[i].Id + "_Top";
                var anchor = UnityEngine.Object.FindObjectsOfType<Transform>().FirstOrDefault(t => t.name == name);
                Require(anchor != null, "缺少节点锚点：" + name);
                if (anchor.GetComponent<Collider>() == null) anchor.gameObject.AddComponent<SphereCollider>();
                var view = anchor.GetComponent<ExplorationNodeView>();
                if (view == null) view = anchor.gameObject.AddComponent<ExplorationNodeView>();
                view.SetTintEnabled(false);
                view.Configure(graph.Nodes[i].Id, graph.Nodes[i].IsStart, graph.Nodes[i].IsGoal);
            }
        }

        private static bool InteractionMatches(ExplorationGraph graph, ExpeditionFogOfWar fog)
        {
            for (int i = 0; i < graph.Nodes.Count; i++)
            {
                string id = graph.Nodes[i].Id;
                var anchor = UnityEngine.Object.FindObjectsOfType<Transform>()
                    .FirstOrDefault(t => t.name == "BP_N_" + id + "_Top");
                if (anchor == null) return false;
                var collider = anchor.GetComponent<Collider>();
                var view = anchor.GetComponent<ExplorationNodeView>();
                if (collider == null || view == null) return false;
                if (collider.enabled != Clickable(fog).Contains(id)) return false;
                if (view.enabled != Visible(fog).Contains(id)) return false;
            }
            return true;
        }

        private static void SetRigZoom(ExpeditionMapCameraRig rig, float zoom)
        {
            float fov = (float)typeof(ExpeditionMapCameraRig).GetField("_fieldOfView", Private).GetValue(rig);
            float halfTan = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            typeof(ExpeditionMapCameraRig).GetField("_distance", Private).SetValue(rig, zoom / halfTan);
            typeof(ExpeditionMapCameraRig).GetMethod("ApplyPosition", Private).Invoke(rig, null);
        }

        private static void RenderCamera(Camera camera, string path)
        {
            var renderTexture = RenderTexture.GetTemporary(1600, 1000, 24);
            var previous = camera.targetTexture;
            var active = RenderTexture.active;
            camera.targetTexture = renderTexture;
            camera.Render();
            RenderTexture.active = renderTexture;
            var texture = new Texture2D(1600, 1000, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, 1600, 1000), 0, 0);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            camera.targetTexture = previous;
            RenderTexture.active = active;
            UnityEngine.Object.DestroyImmediate(texture);
            RenderTexture.ReleaseTemporary(renderTexture);
            Debug.Log("[云层相机] " + path);
        }

        private static void Require(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
        }
    }
}

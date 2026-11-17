using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Surface-only additions derived from the saved deck, never a second station layout.
    public static class WinterPlatformSurfaceArt
    {
        const string Folder = "Assets/Art/WinterSettledStations/PlatformSurface";
        const string Group = "站台木板与浅色边条";
        sealed class Edge
        {
            public Vector3 a, b;
            public readonly List<Vector3> inside = new List<Vector3>();
        }

        [MenuItem("Snowrail/聚落/补齐两站台面外观")]
        public static void Apply()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (Application.isPlaying || scene.isDirty || scene.path != "Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在已保存的正常长途沙盘中更新站台。");
            var recipe = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            if (!recipe || !recipe.stationPlatform) throw new InvalidDataException("缺少现役站台配置。");
            string output = Path.GetFullPath("../../美术/主项目集成-2026-11-12/station-exterior");
            Directory.CreateDirectory(output);
            var roots = new List<GameObject>();
            var meshes = new List<Mesh>();
            var jobs = new List<(GameObject root, string path, MeshFilter deck, Mesh seams, Mesh edges)>();
            var notes = new List<string>();
            try
            {
                foreach (var appearance in recipe.world.settings.siteAppearances)
                {
                    string path = AssetDatabase.GetAssetPath(appearance.prefab);
                    var root = PrefabUtility.LoadPrefabContents(path); roots.Add(root);
                    var deck = root.GetComponentsInChildren<MeshFilter>().Single(f => f.name == "Station platform deck");
                    if (deck.transform.Find(Group)) throw new InvalidOperationException("站台已添加外观，请直接编辑现有资源，保留手工调整。");
                    string backup = output + "/Town" + appearance.centerCell + "-before.prefab";
                    if (!File.Exists(backup)) File.Copy(path, backup);
                    var edges = TopEdges(deck.sharedMesh);
                    var border = new JourneyArtGeometry.Builder(); var seams = new JourneyArtGeometry.Builder();
                    int seamCount = 0, borderCount = 0;
                    foreach (var edge in edges)
                    {
                        if (edge.inside.Count == 1)
                        {
                            Strip(border, edge, edge.inside[0], .012f, .065f); borderCount++;
                        }
                        else if (edge.inside.Count == 2 && Mathf.Abs(Vector3.Distance(edge.a, edge.b) - recipe.stationPlatform.width) < .015f)
                        {
                            foreach (var side in edge.inside) Strip(seams, edge, side, 0, .009f);
                            seamCount++;
                        }
                    }
                    if (borderCount < 4 || seamCount < 2) throw new InvalidDataException("未识别出完整台面边界和板缝。");
                    var edgeMesh = border.Mesh("站台浅色边条"); meshes.Add(edgeMesh);
                    var seamMesh = seams.Mesh("站台木板分缝"); meshes.Add(seamMesh);
                    // Every mark remains inside the original platform's horizontal bounds.
                    var bounds = deck.sharedMesh.bounds;
                    foreach (var v in edgeMesh.vertices.Concat(seamMesh.vertices))
                        if (v.x < bounds.min.x - .001f || v.x > bounds.max.x + .001f ||
                            v.z < bounds.min.z - .001f || v.z > bounds.max.z + .001f)
                            throw new InvalidDataException("台面装饰越出原站台水平范围。");
                    jobs.Add((root, path, deck, seamMesh, edgeMesh));
                    notes.Add(appearance.centerCell + ": border segments=" + borderCount + "; plank seams=" + seamCount + "; original deck=" + AssetDatabase.GetAssetPath(deck.sharedMesh));
                }
                Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
                var edgeMaterial = Material("旧浅色边条", new Color(.68f, .67f, .56f));
                var seamMaterial = Material("木板暗缝", new Color(.19f, .20f, .18f));
                for (int i = 0; i < jobs.Count; i++)
                {
                    var job = jobs[i]; string id = recipe.world.settings.siteAppearances[i].centerCell.ToString();
                    foreach (var item in new[] { (job.seams, "Planks"), (job.edges, "Edges") })
                    {
                        string path = Folder + "/" + id + "-" + item.Item2 + ".asset";
                        if (File.Exists(path)) throw new IOException("保留已有站台装饰资源：" + path);
                    }
                }
                for (int i = 0; i < jobs.Count; i++)
                {
                    var job = jobs[i]; string id = recipe.world.settings.siteAppearances[i].centerCell.ToString();
                    AssetDatabase.CreateAsset(job.seams, Folder + "/" + id + "-Planks.asset");
                    AssetDatabase.CreateAsset(job.edges, Folder + "/" + id + "-Edges.asset");
                    var group = new GameObject(Group); group.transform.SetParent(job.deck.transform, false);
                    Add(group.transform, job.seams, seamMaterial); Add(group.transform, job.edges, edgeMaterial);
                    if (!PrefabUtility.SaveAsPrefabAsset(job.root, job.path)) throw new IOException("站镇预制体保存失败。");
                }
                AssetDatabase.SaveAssets(); File.WriteAllLines(output + "/platform-applied.txt", notes);
                Debug.Log("两座站台已补木板分缝与浅色边条；轨道、台面和楼梯原网格保留。");
            }
            finally
            {
                foreach (var root in roots) PrefabUtility.UnloadPrefabContents(root);
                foreach (var mesh in meshes) if (mesh && !AssetDatabase.Contains(mesh)) Object.DestroyImmediate(mesh);
            }
        }

        static IEnumerable<Edge> TopEdges(Mesh mesh)
        {
            var vertices = mesh.vertices; var indices = mesh.triangles;
            var edges = new Dictionary<(Vector3, Vector3), Edge>();
            void EdgeOf(Vector3 a, Vector3 b, Vector3 inside)
            {
                if (!edges.TryGetValue((a, b), out var edge) && !edges.TryGetValue((b, a), out edge))
                { edge = new Edge { a = a, b = b }; edges.Add((a, b), edge); }
                edge.inside.Add(inside);
            }
            for (int i = 0; i < indices.Length; i += 3)
            {
                var a = vertices[indices[i]]; var b = vertices[indices[i + 1]]; var c = vertices[indices[i + 2]];
                if (Vector3.Cross(b - a, c - a).normalized.y < .9f) continue;
                EdgeOf(a, b, c); EdgeOf(b, c, a); EdgeOf(c, a, b);
            }
            if (edges.Values.Any(e => e.inside.Count > 2)) throw new InvalidDataException("站台顶面存在重叠边。");
            return edges.Values;
        }
        static void Strip(JourneyArtGeometry.Builder mesh, Edge edge, Vector3 inside, float inset, float width)
        {
            var along = (edge.b - edge.a).normalized;
            var inward = inside - edge.a; inward -= along * Vector3.Dot(inward, along); inward.Normalize();
            var a = edge.a + along * .018f + Vector3.up * .004f;
            var b = edge.b - along * .018f + Vector3.up * .004f;
            var p = a + inward * inset; var q = b + inward * inset;
            var r = b + inward * (inset + width); var s = a + inward * (inset + width);
            if (Vector3.Cross(q - p, r - p).y < 0) { mesh.Triangle(p, r, q, Color.white); mesh.Triangle(p, s, r, Color.white); }
            else { mesh.Triangle(p, q, r, Color.white); mesh.Triangle(p, r, s, Color.white); }
        }
        static Material Material(string name, Color color)
        {
            string path = Folder + "/" + name + ".mat";
            var saved = AssetDatabase.LoadAssetAtPath<Material>(path); if (saved) return saved;
            var template = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/WinterSettledStations/压实雪路.mat");
            if (!template) throw new InvalidDataException("缺站镇材质模板。");
            var material = new Material(template) { name = name };
            material.SetColor("_BaseColor", color); AssetDatabase.CreateAsset(material, path); return material;
        }
        static void Add(Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(mesh.name); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}

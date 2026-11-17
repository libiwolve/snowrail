using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Abandoned scenery only. No route, train, resource, collider or terrain changes.</summary>
    public static class WinterCraterPerimeterModels
    {
        public const string Folder = "Assets/Art/WinterCraterPerimeter";
        public const string PrefabPath = Folder + "/破损弹坑围栏与断轨.prefab";
        const string SitePath = "Assets/Art/WinterImpactRuins/Appearance.asset";
        static readonly Color Iron = new Color32(66, 78, 76, 255), Rust = new Color32(119, 83, 60, 255),
            Timber = new Color32(91, 81, 68, 255), Snow = new Color32(216, 226, 227, 255), Stone = new Color32(106, 112, 109, 255);

        /// <summary>Coordinates match the existing ImpactRuins prefab root. Reparent at local zero, rotation identity, scale one.</summary>
        public static GameObject Ensure() => Generate(false);

        /// <summary>Explicitly regenerates only this factory's own meshes and prefab; never edits the source ruin.</summary>
        public static GameObject Rebuild() => Generate(true);

        [MenuItem("Snowrail/聚落与沿线/重建弹坑破围栏与废轨贴地")]
        static void RebuildFromMenu() => Rebuild();

        static GameObject Generate(bool rebuild)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请在编辑状态制作废弃围栏。");
            var appearance = AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(SitePath);
            if (!appearance || !appearance.prefab || appearance.rotation != Vector3.zero || appearance.zones == null || appearance.zones.Length != 1)
                throw new InvalidDataException("原弹坑外观、零旋转或统一范围不符，请先核对来源。");
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing && !rebuild) { Check(existing, appearance); return existing; }
            var crater = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Art/WinterImpactRuins/Crater.asset");
            if (!crater) throw new FileNotFoundException("缺少现役弹坑网格。");
            var world = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            if (!world || !world.world || !world.railSurface || !world.landscape || !world.sharedSurface)
                throw new InvalidDataException("缺少现役地图、最终地表或钢轨外观尺寸来源。");
            world.railSurface.Validate();
            var map = world.world.LoadMapData();
            var railSource = world.world.LoadFinalRail(map);
            var stations = world.world.LoadStations(map, railSource);
            var landscape = world.landscape.Read(map, world.world.mapSource.Revision, railSource.File.pHash, stations.SourceHash);
            var surface = new MapProtectedSurface(map, world.sharedSurface, landscape.Delta);
            var sample = new CraterSurface(crater, surface, appearance.position);
            var fence = new JourneyArtGeometry.Builder(); var track = new JourneyArtGeometry.Builder();
            Fence(fence, sample); BrokenRail(track, sample, world.railSurface);
            Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/旧铁锈木与残雪.mat");
            if (!material)
            {
                var shader = Shader.Find("Snowrail/Journey Art");
                if (!shader) throw new InvalidOperationException("缺少现役沙盘顶点色着色器。");
                material = new Material(shader) { name = "旧铁锈木与残雪" };
                AssetDatabase.CreateAsset(material, Folder + "/旧铁锈木与残雪.mat");
            }
            var root = new GameObject("破损弹坑围栏与断轨_仅废弃景观");
            Mesh fenceMesh = null, trackMesh = null;
            try
            {
                fenceMesh = fence.Mesh("缺跨倒杆与松垂铁丝"); trackMesh = track.Mesh("遗址方向断裂废轨");
                Attach(root, fenceMesh, material); Attach(root, trackMesh, material);
                // Validate before persisting meshes, including the conservative shared site's XZ limit.
                Check(root, appearance);
                SaveMesh(fenceMesh, Folder + "/Fence.asset"); SaveMesh(trackMesh, Folder + "/BrokenRail.asset");
                root.transform.GetChild(0).GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "/Fence.asset");
                root.transform.GetChild(1).GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "/BrokenRail.asset");
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                if (!prefab) throw new IOException("弹坑围栏与断轨保存失败。");
                AssetDatabase.SaveAssets(); return prefab;
            }
            finally
            {
                Object.DestroyImmediate(root);
                if (fenceMesh && !AssetDatabase.Contains(fenceMesh)) Object.DestroyImmediate(fenceMesh);
                if (trackMesh && !AssetDatabase.Contains(trackMesh)) Object.DestroyImmediate(trackMesh);
            }
        }

        static Vector3 RingPoint(int i)
        {
            i = (i + 36) % 36; int side = i / 6; float t = (i % 6) / 6f;
            Vector3 Corner(int s) => new Vector3(Mathf.Sin(s * Mathf.PI / 3), 0, Mathf.Cos(s * Mathf.PI / 3));
            return Vector3.Lerp(Corner(side), Corner(side + 1), t) * (32f * (1 + Mathf.Sin(i * 2.13f) * .35f * .025f));
        }

        static void Fence(JourneyArtGeometry.Builder b, CraterSurface ground)
        {
            var bases = new Vector3[36]; var tops = new Vector3[36];
            // The eastern gap aligns with the wrecked spur; other gaps make the fence clearly unmaintained.
            bool Missing(int i) => i == 10 || i == 11 || i == 18 || i == 26 || i == 31;
            bool Fallen(int i) => i == 4 || i == 15 || i == 25 || i == 33;
            bool Gap(int i) => Missing(i) || Missing((i + 1) % 36) || i == 3 || i == 14 || i == 21 || i == 32;
            for (int i = 0; i < 36; i++)
            {
                var p = RingPoint(i); p.y = ground.Height(p.x, p.z); bases[i] = p;
                var outward = new Vector3(p.x, 0, p.z).normalized;
                var tangent = (RingPoint(i + 1) - RingPoint(i)).normalized;
                tops[i] = p + Vector3.up * (1.75f + .10f * (i % 3)) + outward * (i % 4 == 0 ? .30f : .07f);
                if (Missing(i)) continue;
                Box(b, p + Vector3.down * .12f, new Vector3(.30f, .28f, .30f), Stone);
                if (Fallen(i))
                {
                    var end = p + tangent * 1.72f + outward * .23f;
                    end.y = ground.Height(end.x, end.z) + .13f;
                    b.Beam(p + Vector3.up * .11f, end, .085f, Rust);
                    tops[i] = p + Vector3.up * .34f;
                    b.Beam(p, tops[i], .085f, Iron);
                }
                else
                {
                    b.Beam(p - Vector3.up * .10f, tops[i], .085f, i % 3 == 0 ? Rust : Iron);
                    b.Beam(tops[i], tops[i] + outward * .32f + Vector3.up * .12f, .06f, Rust);
                    if (i % 6 == 1) Box(b, tops[i] + Vector3.up * .045f, new Vector3(.23f, .07f, .18f), Snow);
                }
            }
            for (int i = 0; i < 36; i++)
            {
                int j = (i + 1) % 36;
                if (Gap(i))
                {
                    if (!Missing(i) && !Fallen(i))
                    {
                        var end = Vector3.Lerp(bases[i], bases[j], .25f); end.y = ground.Height(end.x, end.z) + .28f;
                        b.Beam(tops[i] - Vector3.up * .30f, end, .037f, Rust);
                    }
                    continue;
                }
                for (int wire = 0; wire < 3; wire++)
                {
                    float fraction = .32f + wire * .28f;
                    var a = Vector3.Lerp(bases[i], tops[i], fraction);
                    var c = Vector3.Lerp(bases[j], tops[j], fraction);
                    var mid = Vector3.Lerp(a, c, .5f); mid.y = Mathf.Max(ground.Height(mid.x, mid.z) + .15f, mid.y - (i % 3 == 0 ? .40f : .17f));
                    b.Beam(a, mid, .037f, wire == 2 ? Rust : Iron); b.Beam(mid, c, .037f, wire == 2 ? Rust : Iron);
                    if (wire == 2 && i % 2 == 0)
                    {
                        // Sparse barbs, no dense mesh or collision fence.
                        b.Beam(mid + new Vector3(-.12f, -.11f, -.05f), mid + new Vector3(.12f, .11f, .05f), .026f, Rust);
                        b.Beam(mid + new Vector3(-.06f, .10f, .13f), mid + new Vector3(.06f, -.10f, -.13f), .026f, Rust);
                    }
                }
            }
        }

        static void BrokenRail(JourneyArtGeometry.Builder b, CraterSurface ground, PcgRailSurfaceProfile rail)
        {
            // Short lateral remnant in the clear strip between the silo and command shelter.
            // It ends before the existing eastern perimeter; no endpoint touches a live railway.
            const float z = -6.8f;
            float halfGauge = rail.train.gauge * .5f, thickness = rail.railWidth * .5f;
            float sleeperHeight = rail.sleeperHeight, railY = sleeperHeight + rail.railHeight * .5f;
            for (int i = 0; i < 19; i++)
            {
                if (i == 3 || i == 8) continue;
                float x = 31.2f + i * .78f;
                Box(b, new Vector3(x, sleeperHeight * .5f + .015f, z), new Vector3(rail.sleeperDepth, sleeperHeight, rail.sleeperWidth), Timber, i % 4 == 0 ? 11 : -3, ground);
                if (i % 3 == 0) Box(b, new Vector3(x, sleeperHeight + .035f, z + rail.sleeperWidth * .28f), new Vector3(rail.sleeperDepth, .035f, rail.sleeperWidth * .3f), Snow, 0, ground);
            }
            foreach (int side in new[] { -1, 1 })
            {
                // Broken rail ends stop at different positions, with a clear physical gap.
                float end = side < 0 ? 31.1f : 32.15f;
                GroundBeam(b, ground, new Vector3(45.5f, railY + .015f, z + side * halfGauge), new Vector3(end, railY + .015f, z + side * halfGauge), thickness, Rust);
                GroundBeam(b, ground, new Vector3(end, railY + .015f, z + side * halfGauge), new Vector3(end - .36f, railY + .275f, z + side * halfGauge + side * .22f), thickness, Iron);
                var a = new Vector3(25.9f + side * .35f, .18f, z + side * (halfGauge + .33f));
                var c = new Vector3(29.2f + side * .26f, .19f, z + side * (halfGauge + .14f));
                GroundBeam(b, ground, a, c, thickness, Rust);
            }
            foreach (var at in new[] { new Vector3(27.1f, 0, -6.7f), new Vector3(28.5f, 0, -7.0f) })
            {
                var p = at; p.y = sleeperHeight * .5f + .015f;
                Box(b, p, new Vector3(rail.sleeperDepth, sleeperHeight, rail.sleeperWidth), Timber, 24, ground);
            }
            // Thin damaged guard sign beside the unused line, no text or gameplay implication.
            var sign = new Vector3(44.3f, 0, -8.1f);
            sign.y = ground.Height(sign.x, sign.z);
            b.Beam(sign - Vector3.up * .25f, sign + new Vector3(.35f, 1.15f, .12f), .07f, Rust);
            Box(b, sign + new Vector3(.32f, 1.0f, .12f), new Vector3(1.0f, .51f, .08f), Iron, -16);
        }

        // Endpoints carry offsets above the ground; every generated vertex samples the same combined surface.
        static void GroundBeam(JourneyArtGeometry.Builder builder, CraterSurface ground, Vector3 from, Vector3 to, float radius, Color color)
        {
            int count = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(new Vector2(from.x, from.z), new Vector2(to.x, to.z)) / .78f));
            Vector3 Fit(Vector3 p) { p.y += ground.Height(p.x, p.z); return p; }
            for (int segment = 0; segment < count; segment++)
            {
                var a = Vector3.Lerp(from, to, segment / (float)count);
                var b = Vector3.Lerp(from, to, (segment + 1) / (float)count);
                var axis = (b-a).normalized;
                var u = Vector3.Cross(axis, Mathf.Abs(axis.y) > .9f ? Vector3.right : Vector3.up).normalized * radius;
                var v = Vector3.Cross(axis, u).normalized * radius;
                for (int side = 0; side < 5; side++)
                {
                    float angle = side * Mathf.PI * 2 / 5, next = (side+1) * Mathf.PI * 2 / 5;
                    var p = u * Mathf.Cos(angle) + v * Mathf.Sin(angle);
                    var q = u * Mathf.Cos(next) + v * Mathf.Sin(next);
                    builder.Triangle(Fit(a+p), Fit(b+q), Fit(a+q), color);
                    builder.Triangle(Fit(a+p), Fit(b+p), Fit(b+q), color);
                }
            }
        }

        static void Box(JourneyArtGeometry.Builder b, Vector3 at, Vector3 size, Color color, float yaw = 0, CraterSurface ground = null)
        {
            var q = Quaternion.Euler(0, yaw, 0);
            Vector3 P(float x, float y, float z)
            {
                var p = at + q * Vector3.Scale(new Vector3(x, y, z), size * .5f);
                if (ground != null) p.y += ground.Height(p.x, p.z);
                return p;
            }
            void Quad(Vector3 a, Vector3 c, Vector3 d, Vector3 e) { b.Triangle(a, c, d, color); b.Triangle(a, d, e, color); }
            Quad(P(-1,1,-1),P(-1,1,1),P(1,1,1),P(1,1,-1)); Quad(P(-1,-1,-1),P(1,-1,-1),P(1,-1,1),P(-1,-1,1));
            Quad(P(-1,-1,1),P(1,-1,1),P(1,1,1),P(-1,1,1)); Quad(P(1,-1,-1),P(-1,-1,-1),P(-1,1,-1),P(1,1,-1));
            Quad(P(-1,-1,-1),P(-1,-1,1),P(-1,1,1),P(-1,1,-1)); Quad(P(1,-1,1),P(1,-1,-1),P(1,1,-1),P(1,1,1));
        }
        static void Attach(GameObject root, Mesh mesh, Material material)
        {
            var go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(root.transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
        static void SaveMesh(Mesh generated, string path)
        {
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved) { EditorUtility.CopySerialized(generated, saved); EditorUtility.SetDirty(saved); }
            else AssetDatabase.CreateAsset(generated, path);
        }
        static void Check(GameObject root, PcgSiteAppearance appearance)
        {
            var envelope = appearance.zones[0].bounds; envelope.center -= appearance.position;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh) throw new InvalidDataException("围栏或断轨缺少网格。");
                var matrix = root.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                foreach (var vertex in filter.sharedMesh.vertices)
                {
                    var p = matrix.MultiplyPoint3x4(vertex);
                    if (p.x < envelope.min.x || p.x > envelope.max.x || p.z < envelope.min.z || p.z > envelope.max.z)
                        throw new InvalidDataException("新增废弃景观超出遗址既有范围，请由集成方调整占地：" + p);
                }
            }
        }

        internal sealed class CraterSurface
        {
            readonly Vector3[] vertices; readonly int[] triangles;
            readonly IMapSurface surface; readonly Vector3 origin;
            internal CraterSurface(Mesh mesh, IMapSurface surface, Vector3 origin)
            { vertices = mesh.vertices; triangles = mesh.triangles; this.surface = surface; this.origin = origin; }
            internal float Height(float x, float z)
            {
                if (!surface.TrySample(origin.x + x, origin.z + z, out float worldHeight))
                    throw new InvalidDataException("废弃围栏/轨道超出当前可采样地表：" + new Vector2(origin.x + x, origin.z + z));
                float highest = worldHeight - origin.y;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    var a = vertices[triangles[i]]; var b = vertices[triangles[i+1]]; var c = vertices[triangles[i+2]];
                    float den = (b.z-c.z)*(a.x-c.x)+(c.x-b.x)*(a.z-c.z);
                    if (Mathf.Abs(den) < .00001f) continue;
                    float u = ((b.z-c.z)*(x-c.x)+(c.x-b.x)*(z-c.z))/den;
                    float v = ((c.z-a.z)*(x-c.x)+(a.x-c.x)*(z-c.z))/den;
                    if (u < -.0001f || v < -.0001f || u+v > 1.0001f) continue;
                    highest = Mathf.Max(highest, u*a.y+v*b.y+(1-u-v)*c.y);
                }
                return highest;
            }
        }
    }
}

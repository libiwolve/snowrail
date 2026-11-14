using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>West depot only: an open loading bay inside the existing warehouse envelope.</summary>
    public static class WinterWestDepotIdentity
    {
        const string TownPath = "Assets/Art/WinterSettledStations/WestDepot/Town.prefab";
        const string Art = "Assets/Art/WinterWestDepotIdentity";
        const string Kit = "Assets/Art/WinterSettledStations";
        const string Marker = "西站补给货仓";

        [MenuItem("Snowrail/沙盘表现/聚落外观/西站补给货仓")]
        public static void Apply()
        {
            BackupOnce();
            Directory.CreateDirectory(Art);
            AssetDatabase.Refresh();
            var town = PrefabUtility.LoadPrefabContents(TownPath);
            try
            {
                var host = town.GetComponentsInChildren<Transform>(true).Single(t => t.name == "depot/0");
                var source = host.Find("公共建筑外观");
                if (!source) throw new InvalidOperationException("西站缺少既有货仓外观；未改写 Town。");
                var body = source.GetComponentsInChildren<MeshFilter>(true).Single(f => f.name == "木板货仓");
                var envelope = BoundsOf(host, source.GetComponentsInChildren<MeshFilter>(true));
                var bodyBounds = BoundsOf(host, new[] { body });
                var existing = host.Find(Marker);
                if (existing) Object.DestroyImmediate(existing.gameObject);
                var model = new GameObject(Marker);
                model.transform.SetParent(host, false);
                model.transform.localPosition = new Vector3(envelope.center.x, envelope.min.y, envelope.center.z);
                try
                {
                    var maker = new DepotModel(model.transform, envelope.size, bodyBounds.max.y - envelope.min.y);
                    maker.Build();
                    var actual = BoundsOf(host, model.GetComponentsInChildren<MeshFilter>(true));
                    const float tolerance = .003f;
                    if (actual.min.x < envelope.min.x - tolerance || actual.max.x > envelope.max.x + tolerance ||
                        actual.min.z < envelope.min.z - tolerance || actual.max.z > envelope.max.z + tolerance ||
                        actual.min.y < envelope.min.y - tolerance || actual.max.y > envelope.max.y + tolerance)
                        throw new InvalidOperationException("西站货仓新构件越出原建筑包围，未保存 Town。");
                    var prefab = PrefabUtility.SaveAsPrefabAsset(model, Art + "/LoadingDepot.prefab");
                    if (!prefab) throw new IOException("西站装卸棚 prefab 保存失败。");
                    var local = model.transform.localPosition;
                    Object.DestroyImmediate(model);
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, host);
                    instance.name = Marker;
                    instance.transform.localPosition = local;
                    instance.transform.localRotation = Quaternion.identity;
                    instance.transform.localScale = Vector3.one;
                    // Keep every source object and its prefab connection. Only locally hide the solid
                    // body and front cladding so the new recessed loading bay is actually visible.
                    foreach (var renderer in source.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        bool bodyRenderer = renderer.name == "木板货仓";
                        bool frontFace = renderer.name == "山墙" || renderer.name == "墙面竖肋" ||
                            renderer.name == "双开装卸门" || renderer.name == "门板横档" ||
                            renderer.name == "高窗" || renderer.name == "用途标牌";
                        var position = host.InverseTransformPoint(renderer.transform.position);
                        if (bodyRenderer || (frontFace && position.z < envelope.center.z))
                        {
                            renderer.enabled = false;
                            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                        }
                    }
                    if (!PrefabUtility.SaveAsPrefabAsset(town, TownPath)) throw new IOException("西站源 prefab 保存失败。");
                    AssetDatabase.SaveAssets();
                    Debug.Log("西站已加入内凹装卸棚、吊货滑车、备品货架、雪帆布货堆；水塔、屋顶、站台及根位置保留。" + actual);
                }
                finally { if (model) Object.DestroyImmediate(model); }
            }
            finally { PrefabUtility.UnloadPrefabContents(town); }
        }

        static void BackupOnce()
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../../../美术/主项目集成-2026-11-13/settlement-identity/west"));
            Directory.CreateDirectory(folder);
            foreach (string path in new[] { TownPath, TownPath + ".meta" })
            {
                var target = Path.Combine(folder, Path.GetFileName(path));
                if (!File.Exists(target)) File.Copy(path, target);
            }
        }

        static Bounds BoundsOf(Transform host, MeshFilter[] filters)
        {
            bool first = true;
            var bounds = new Bounds();
            foreach (var filter in filters)
            {
                if (!filter.sharedMesh) continue;
                foreach (var vertex in filter.sharedMesh.vertices)
                {
                    var point = host.InverseTransformPoint(filter.transform.TransformPoint(vertex));
                    if (first) { bounds = new Bounds(point, Vector3.zero); first = false; }
                    else bounds.Encapsulate(point);
                }
            }
            if (first) throw new InvalidOperationException("西站建筑没有可读网格。");
            return bounds;
        }

        sealed class DepotModel
        {
            readonly Transform root;
            readonly float w, h, d, eave;
            readonly Material wood, iron, red, snow, amber, tarp, pale, shadow;
            readonly Mesh cloth;

            internal DepotModel(Transform root, Vector3 size, float eaveHeight)
            {
                this.root = root; w = size.x; h = size.y; d = size.z; eave = eaveHeight / h;
                wood = Required("油木"); iron = Required("炉铁"); red = Required("铁锈红");
                snow = Required("薄雪"); amber = Required("灯晶");
                tarp = OwnMaterial("褪色军绿帆布", new Color(.34f, .39f, .31f));
                pale = OwnMaterial("旧货运象牙标记", new Color(.74f, .68f, .49f));
                shadow = OwnMaterial("棚内深木板", new Color(.18f, .22f, .21f));
                cloth = FoldedCanvas();
            }

            internal void Build()
            {
                // The existing rear facade, snow roof, gable, foundation and rooftop tower remain visible.
                Box("西侧厚板墙", -.442f, eave * .5f, 0, .026f, eave, .88f, wood);
                Box("东侧厚板墙", .442f, eave * .5f, 0, .026f, eave, .88f, wood);
                Box("仓库内隔墙", 0, eave * .45f, .035f, .86f, eave * .9f, .035f, shadow);
                Box("内凹装卸木台", 0, .068f, -.255f, .87f, .055f, .38f, wood);
                for (int i = 0; i < 11; i++)
                    Box("木台板缝", -.40f + i * .08f, .097f, -.255f, .006f, .004f, .37f, iron);
                Box("码头防撞边梁", 0, .083f, -.452f, .88f, .065f, .026f, red);
                foreach (float x in new[] { -.415f, .145f, .415f })
                {
                    Box("门廊承重柱", x, eave * .51f, -.418f, .038f, eave * .98f, .045f, wood);
                    Box("柱脚铁靴", x, .14f, -.418f, .049f, .085f, .056f, iron);
                }
                Box("粗木门楣", 0, eave * .92f, -.416f, .87f, .09f, .06f, wood);
                Beam("西斜撑", new Vector3(-.41f, eave * .69f, -.418f), new Vector3(-.29f, eave * .90f, -.418f), .027f, wood);
                Beam("东斜撑", new Vector3(.41f, eave * .69f, -.418f), new Vector3(.29f, eave * .90f, -.418f), .027f, wood);
                // Left-open sliding door, with upper rail and its open bay behind it.
                Box("装卸门滑轨", -.11f, eave * .83f, -.443f, .62f, .025f, .022f, iron);
                Box("推开的板门", -.352f, eave * .45f, -.438f, .12f, eave * .66f, .022f, red);
                foreach (float y in new[] { eave * .19f, eave * .70f })
                    Box("滑门铁横箍", -.352f, y, -.453f, .12f, .018f, .01f, iron);
                Beam("板门斜撑", new Vector3(-.405f, eave * .2f, -.454f), new Vector3(-.30f, eave * .69f, -.454f), .014f, pale);
                // One compact parcel office makes the facade asymmetric rather than another shed box.
                Box("右侧理货室前板", .285f, eave * .43f, -.367f, .225f, eave * .70f, .028f, red);
                Box("理货台暗窗框", .282f, eave * .51f, -.386f, .175f, .15f, .015f, iron);
                Box("理货台暖窗", .282f, eave * .51f, -.398f, .15f, .125f, .008f, amber);
                Box("暖窗十字竖框", .282f, eave * .51f, -.404f, .012f, .14f, .009f, wood);
                Box("暖窗十字横框", .282f, eave * .51f, -.404f, .162f, .012f, .009f, wood);
                Box("理货窗台", .282f, eave * .395f, -.413f, .19f, .027f, .08f, pale);
                CargoShelf(-.13f, -.08f);
                Crate(-.20f, .105f, -.33f, .17f, .17f, .19f);
                Crate(-.17f, .275f, -.32f, .13f, .12f, .15f);
                TarpLoad(.315f, .105f, -.435f, .18f, .13f, .075f);
                // Inside-envelope overhead lifting rig: visible crossbeam, trolley, chain and open hook.
                Box("装卸吊货横梁", -.09f, eave * .80f, -.28f, .52f, .038f, .055f, iron);
                foreach (float x in new[] { -.32f, .135f })
                    Beam("吊梁顶吊杆", new Vector3(x, eave * .81f, -.28f), new Vector3(x, eave * .98f, -.28f), .017f, iron);
                Box("手动滑车", .015f, eave * .75f, -.28f, .072f, .060f, .068f, red);
                Beam("起重链", new Vector3(.015f, eave * .72f, -.28f), new Vector3(.015f, eave * .43f, -.28f), .008f, iron);
                Beam("吊钩柄", new Vector3(.015f, eave * .44f, -.28f), new Vector3(.015f, eave * .38f, -.28f), .013f, pale);
                Beam("吊钩底", new Vector3(.015f, eave * .38f, -.28f), new Vector3(.045f, eave * .38f, -.28f), .013f, pale);
                Beam("吊钩回头", new Vector3(.045f, eave * .38f, -.28f), new Vector3(.045f, eave * .41f, -.28f), .013f, pale);
                // Freight marking is geometry, readable without a font or runtime text dependency.
                Box("西站货运号牌", .24f, eave * .87f, -.456f, .28f, .095f, .019f, red);
                for (int i = 0; i < 3; i++)
                    Box("三横货运标记", .19f, eave * .87f + (i - 1) * .022f, -.468f, .11f, .009f, .006f, pale);
                Box("零一货仓标记", .325f, eave * .87f, -.468f, .014f, .058f, .006f, pale);
                foreach (float x in new[] { -.40f, .40f })
                {
                    Box("门柱灯笼框", x, eave * .72f, -.465f, .040f, .064f, .035f, iron);
                    Box("门柱琥珀灯芯", x, eave * .72f, -.485f, .025f, .045f, .009f, amber);
                    Box("灯笼雪帽", x, eave * .77f, -.465f, .052f, .018f, .05f, snow);
                }
                // Snow gathers only at exposed edges; the working platform is mostly cleared.
                Box("装卸台边残雪", -.32f, .12f, -.466f, .20f, .024f, .045f, snow);
                Box("理货室边残雪", .35f, .12f, -.46f, .12f, .024f, .05f, snow);
            }

            void CargoShelf(float x, float z)
            {
                foreach (float side in new[] { -.19f, .19f })
                    Box("备品货架立柱", x + side, .34f, z, .016f, .47f, .11f, iron);
                for (int level = 0; level < 3; level++)
                {
                    float y = .13f + level * .15f;
                    Box("备品货架层板", x, y, z, .40f, .018f, .15f, wood);
                    Crate(x - .11f, y + .01f, z, .12f, .10f, .12f);
                    Crate(x + .05f, y + .01f, z, .15f, .10f, .12f);
                }
            }

            void Crate(float x, float floor, float z, float sx, float sy, float sz)
            {
                Box("补给木箱", x, floor + sy * .5f, z, sx, sy, sz, wood);
                foreach (float offset in new[] { -.32f, .32f })
                {
                    Box("木箱铁箍正面", x + offset * sx, floor + sy * .5f, z - sz * .505f, .009f, sy, .006f, iron);
                    Box("木箱铁箍顶", x + offset * sx, floor + sy, z, .009f, .006f, sz, iron);
                }
                Box("货票浅色木牌", x, floor + sy * .54f, z - sz * .535f, sx * .33f, sy * .25f, .006f, pale);
            }

            void TarpLoad(float x, float floor, float z, float sx, float sy, float sz)
            {
                Box("帆布货垛木托", x, floor + .02f, z, sx, .04f, sz, wood);
                var go = new GameObject("折面防雪帆布货垛");
                go.transform.SetParent(root, false);
                go.transform.localPosition = P(new Vector3(x, floor + .035f, z));
                go.transform.localScale = new Vector3(sx * w, sy * h, sz * d);
                go.AddComponent<MeshFilter>().sharedMesh = cloth;
                go.AddComponent<MeshRenderer>().sharedMaterial = tarp;
                Box("帆布顶局部积雪", x, floor + sy + .023f, z, sx * .61f, .018f, sz * .60f, snow);
                foreach (float k in new[] { -.28f, .28f })
                    Box("帆布捆绳", x + k * sx, floor + sy + .033f, z, .007f, .012f, sz * .75f, pale);
            }

            Vector3 P(Vector3 v) { return Vector3.Scale(v, new Vector3(w, h, d)); }
            void Box(string name, float x, float y, float z, float sx, float sy, float sz, Material mat)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = name; go.transform.SetParent(root, false);
                go.transform.localPosition = P(new Vector3(x, y, z));
                go.transform.localScale = P(new Vector3(sx, sy, sz));
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
            void Beam(string name, Vector3 a, Vector3 b, float width, Material mat)
            {
                a = P(a); b = P(b);
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = name; go.transform.SetParent(root, false);
                go.transform.localPosition = (a + b) * .5f;
                go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
                go.transform.localScale = new Vector3(width * w, (b - a).magnitude, width * w);
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
        }

        static Material Required(string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(Kit + "/" + name + ".mat");
            if (!material) throw new FileNotFoundException("缺少西站材质：" + name);
            return material;
        }
        static Material OwnMaterial(string name, Color color)
        {
            string path = Art + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("缺少 URP Lit shader。");
            material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", color); material.SetFloat("_Smoothness", .13f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
        static Mesh FoldedCanvas()
        {
            const string path = Art + "/FoldedCanvas.asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved) return saved;
            var mesh = new Mesh { name = "FoldedCanvas" };
            var points = new[] {
                new Vector3(-.5f,0,-.5f), new Vector3(.5f,0,-.5f), new Vector3(.5f,0,.5f), new Vector3(-.5f,0,.5f),
                new Vector3(-.37f,.88f,-.38f), new Vector3(.37f,.88f,-.38f), new Vector3(.37f,.88f,.38f), new Vector3(-.37f,.88f,.38f),
                new Vector3(0,1,-.32f), new Vector3(0,1,.32f) };
            int[] triangles = { 0,4,5,0,5,1,1,5,6,1,6,2,2,6,7,2,7,3,3,7,4,3,4,0,
                4,8,5,7,6,9,4,7,9,4,9,8,8,9,6,8,6,5 };
            // Independent vertices keep the canvas folds flat and deliberate at map viewing scale.
            mesh.vertices = triangles.Select(i => points[i]).ToArray();
            mesh.triangles = Enumerable.Range(0, triangles.Length).ToArray();
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
    }
}


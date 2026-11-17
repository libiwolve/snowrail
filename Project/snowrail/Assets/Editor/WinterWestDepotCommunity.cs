using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // A single street-facing shopfront on west/1. Existing house and shared model stay intact.
    public static class WinterWestDepotCommunity
    {
        const string TownPath = "Assets/Art/WinterSettledStations/WestDepot/Town.prefab";
        const string Art = "Assets/Art/WinterWestDepotCommunity";
        const string Marker = "西站街角补给铺";

        [MenuItem("Snowrail/沙盘表现/聚落外观/西站街角补给铺")]
        public static void Apply()
        {
            string backup = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../../../美术/主项目集成-2026-11-13/settlement-community/west"));
            Directory.CreateDirectory(backup);
            foreach (string path in new[] { TownPath, TownPath + ".meta" })
            {
                string target = Path.Combine(backup, Path.GetFileName(path));
                if (!File.Exists(target)) File.Copy(path, target);
            }
            Directory.CreateDirectory(Art); AssetDatabase.Refresh();
            var town = PrefabUtility.LoadPrefabContents(TownPath);
            try
            {
                var host = town.GetComponentsInChildren<Transform>(true).Single(t => t.name == "west/1");
                var old = host.Find(Marker);
                if (old) { Debug.Log("西站补给铺已接入，保留手工编辑。"); return; }
                var bounds = BoundsOf(host, host.GetComponentsInChildren<MeshFilter>(true));
                float direction = -1;
                var approach = town.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "west/1 entrance");
                if (approach)
                {
                    var approachMeshes = approach.GetComponentsInChildren<MeshFilter>(true);
                    if (approachMeshes.Length > 0)
                        direction = BoundsOf(host, approachMeshes).center.z >= bounds.center.z ? 1 : -1;
                }
                var model = new GameObject(Marker);
                model.transform.SetParent(host, false);
                model.transform.localPosition = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                model.transform.localRotation = direction > 0 ? Quaternion.Euler(0, 180, 0) : Quaternion.identity;
                try
                {
                    new Frontage(model.transform, bounds.size).Build();
                    var actual = BoundsOf(host, model.GetComponentsInChildren<MeshFilter>(true));
                    if (actual.min.x < bounds.min.x - .003f || actual.max.x > bounds.max.x + .003f ||
                        actual.min.z < bounds.min.z - .003f || actual.max.z > bounds.max.z + .003f)
                        throw new InvalidOperationException("西站补给铺越出原住宅占地；未保存 Town。");
                    var prefab = PrefabUtility.SaveAsPrefabAsset(model, Art + "/CornerSupplyShop.prefab");
                    if (!prefab) throw new IOException("西站补给铺保存失败。");
                    var local = model.transform.localPosition; var rotation = model.transform.localRotation;
                    Object.DestroyImmediate(model);
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, host);
                    instance.name = Marker; instance.transform.localPosition = local;
                    instance.transform.localRotation = rotation; instance.transform.localScale = Vector3.one;
                    if (!PrefabUtility.SaveAsPrefabAsset(town, TownPath)) throw new IOException("西站 Town 保存失败。");
                    AssetDatabase.SaveAssets();
                    Debug.Log("西站新增街角补给铺：west/1/" + Marker + "，入口方向=" + direction + "，门面包围=" + actual);
                }
                finally { if (model) Object.DestroyImmediate(model); }
            }
            finally { PrefabUtility.UnloadPrefabContents(town); }
        }

        static Bounds BoundsOf(Transform host, MeshFilter[] filters)
        {
            bool first = true; var bounds = new Bounds();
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
            if (first) throw new InvalidOperationException("西站住宅网格缺失。");
            return bounds;
        }

        sealed class Frontage
        {
            readonly Transform root;
            readonly Vector3 size;
            readonly Material wood, iron, amber, snow, cream, red, chalk;
            internal Frontage(Transform root, Vector3 size)
            {
                this.root = root; this.size = size;
                wood = Kit("油木"); iron = Kit("炉铁"); amber = Kit("灯晶"); snow = Kit("薄雪");
                red = Material("旧橘红店棚", new Color(.64f, .27f, .14f));
                cream = Material("棉布米白", new Color(.77f, .70f, .52f));
                chalk = Material("黑板青灰", new Color(.12f, .20f, .19f));
            }
            internal void Build()
            {
                // Broad glazed shopfront and striped canopy read as a complete street destination.
                Box("补给铺竖木护墙", -.05f, .33f, -.467f, .77f, .46f, .025f, red);
                Box("交易大窗外框", -.10f, .365f, -.484f, .48f, .245f, .016f, wood);
                Box("暖色交易大窗", -.10f, .365f, -.495f, .44f, .211f, .006f, amber);
                foreach (float x in new[] { -.25f, -.10f, .05f })
                    Box("大窗窄竖棂", x, .365f, -.499f, .009f, .215f, .0015f, iron);
                Box("大窗横棂", -.10f, .39f, -.499f, .448f, .009f, .0015f, iron);
                Box("收发窗深框", .255f, .37f, -.487f, .17f, .20f, .016f, wood);
                Box("收发窗格", .255f, .37f, -.497f, .14f, .175f, .003f, chalk);
                for (int row = 0; row < 3; row++)
                {
                    Box("包裹架横格", .255f, .30f + row * .055f, -.499f, .14f, .009f, .0015f, cream);
                    for (int col = 0; col < 2; col++)
                    {
                        float x = .22f + col * .07f, y = .323f + row * .055f;
                        Box("纸包裹", x, y, -.499f, .045f, .035f, .001f, cream);
                        Box("纸包裹红封签", x, y, -.4998f, .008f, .035f, .0002f, red);
                    }
                }
                Box("包裹架中格", .255f, .37f, -.499f, .009f, .175f, .0015f, wood);
                Box("交易柜台", -.08f, .235f, -.470f, .64f, .065f, .055f, wood);
                Box("柜台浅木台面", -.08f, .274f, -.468f, .67f, .018f, .060f, cream);
                Box("柜台装饰底带", -.08f, .21f, -.499f, .64f, .012f, .0015f, cream);
                // Alternating strips form a continuous projecting pitched fabric canopy, within roof footprint.
                for (int strip = 0; strip < 9; strip++)
                {
                    float x = -.405f + strip * .09f;
                    var panel = Box("橘白相间布棚", x, .605f, -.414f, .089f, .012f, .157f, strip % 2 == 0 ? red : cream);
                    panel.transform.localRotation = Quaternion.Euler(-12, 0, 0);
                    Box("布棚垂帘", x, .552f, -.490f, .089f, .050f, .010f, strip % 2 == 0 ? red : cream);
                }
                foreach (float x in new[] { -.437f, .347f })
                {
                    Box("棚架木立柱", x, .32f, -.479f, .022f, .46f, .025f, wood);
                    Box("棚柱包铁脚", x, .115f, -.479f, .029f, .06f, .031f, iron);
                }
                Box("供销铺长招牌", -.045f, .70f, -.475f, .77f, .105f, .022f, red);
                // Abstract hand-painted grain, cup and parcel symbols; no font/runtime text required.
                for (int i = 0; i < 4; i++)
                    Stroke("手绘麦穗", new Vector3(-.29f, .67f + i * .015f, -.489f), new Vector3(-.31f + (i % 2) * .04f, .69f + i * .015f, -.489f), .006f, cream);
                Stroke("麦穗茎", new Vector3(-.29f, .665f, -.489f), new Vector3(-.29f, .737f, -.489f), .006f, cream);
                Box("手绘杯底", -.06f, .685f, -.489f, .065f, .008f, .003f, cream);
                foreach (float x in new[] { -.09f, -.03f }) Box("手绘杯沿", x, .708f, -.489f, .008f, .05f, .003f, cream);
                Box("手绘包裹方块", .19f, .70f, -.489f, .07f, .06f, .003f, cream);
                Box("包裹十字绳竖", .19f, .70f, -.492f, .007f, .06f, .002f, red);
                Box("包裹十字绳横", .19f, .70f, -.492f, .07f, .007f, .002f, red);
                // Price and collection board sits beside the counter; one focal shop, no repeated crate carpet.
                Box("手写价牌木框", .375f, .28f, -.477f, .13f, .29f, .032f, wood);
                Box("手写价牌黑板", .375f, .28f, -.496f, .105f, .265f, .004f, chalk);
                for (int row = 0; row < 4; row++)
                {
                    float y = .36f - row * .05f;
                    Stroke("粉笔货名", new Vector3(.335f, y, -.499f), new Vector3(.378f, y + .004f, -.499f), .003f, cream);
                    Stroke("粉笔价格竖笔", new Vector3(.40f, y - .008f, -.499f), new Vector3(.405f, y + .012f, -.499f), .003f, cream);
                }
                Box("棚柱琥珀灯罩", -.435f, .49f, -.493f, .033f, .065f, .012f, iron);
                Box("店灯暖芯", -.435f, .49f, -.499f, .022f, .045f, .0015f, amber);
                Box("招牌上薄雪", -.045f, .76f, -.474f, .79f, .015f, .034f, snow);
            }
            Vector3 P(Vector3 v) { return Vector3.Scale(v, size); }
            GameObject Box(string name, float x, float y, float z, float sx, float sy, float sz, Material mat)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name;
                go.transform.SetParent(root, false); go.transform.localPosition = P(new Vector3(x, y, z));
                go.transform.localScale = P(new Vector3(sx, sy, sz));
                Object.DestroyImmediate(go.GetComponent<Collider>()); go.GetComponent<MeshRenderer>().sharedMaterial = mat;
                return go;
            }
            void Stroke(string name, Vector3 a, Vector3 b, float width, Material mat)
            {
                a = P(a); b = P(b);
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name;
                go.transform.SetParent(root, false); go.transform.localPosition = (a + b) * .5f;
                go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
                go.transform.localScale = new Vector3(width * size.x, (b - a).magnitude, .001f * size.z);
                Object.DestroyImmediate(go.GetComponent<Collider>()); go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
        }
        static Material Kit(string name)
        {
            var result = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/WinterSettledStations/" + name + ".mat");
            if (!result) throw new FileNotFoundException("缺少西站材质：" + name);
            return result;
        }
        static Material Material(string name, Color color)
        {
            string path = Art + "/" + name + ".mat";
            var result = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (result) return result;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("缺少 URP Lit shader。");
            result = new Material(shader) { name = name };
            result.SetColor("_BaseColor", color); result.SetFloat("_Smoothness", .12f);
            AssetDatabase.CreateAsset(result, path); return result;
        }
    }
}

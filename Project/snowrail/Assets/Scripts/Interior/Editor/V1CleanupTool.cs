// =============================================================================
//  V1CleanupTool.cs（Editor）—— ★【一次性】v1 去脚本化的收尾工具
//  归属：Scripts/Interior/Editor/
//
//  ⚠️ 这个文件是**一次性的**：你点完这几个菜单、确认场景没问题之后，我会把它删掉
//     （用户口径：v1 定稿时把 Snowrail 菜单里的脚本都收掉）。
//
//  为什么有两件事**必须在 Unity 里做**（纯改文件做不到）：
//    ① 场景里那批材质是"内嵌"在 .unity 里的（CabinMaterials 在编辑器里 new 出来的），
//       要变成 Assets/Materials/ 下的真资产，只能让 Unity 自己走一遍 AssetDatabase。
//    ② 把散在场景根上的东西收进一个 [开场] 父物体 —— 手改场景 YAML 很容易写坏父子链，
//       让 Unity 带着 Undo 做才安全（还能 Ctrl+Z）。
//
//  ★ 用户 2026-09-25 拍板：① 保留调参面板、只删 build；② manager 走"层级归一"；
//    ③ 内嵌材质要资产化，走一次性菜单。
//
//  用法：依次点 ①②（③ 顺手把它也点了），然后 **Ctrl+S 存场景**。
// =============================================================================
#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Snowrail.Interior;      // CabinGreyboxBuilder

namespace Snowrail.EditorTools
{
    public static class V1CleanupTool
    {
        private const string RootName = "[开场]";
        private const string MaterialDir = "Assets/Materials";
        private const string MeshDir = "Assets/Art/Meshes";

        // =====================================================================
        //  ① 把场景内嵌材质烘成真资产
        // =====================================================================
        [MenuItem("Snowrail/v1 清理（用完就删）/① 把场景内嵌材质烘成真资产", false, 100)]
        public static void BakeEmbeddedAssets()
        {
            var mats = new List<Material>();
            var meshes = new List<Mesh>();

            foreach (var r in FindAll<Renderer>())
            {
                if (r == null) continue;
                foreach (var m in r.sharedMaterials)
                    if (IsEmbedded(m) && !mats.Contains(m)) mats.Add(m);
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null && IsEmbedded(mf.sharedMesh) && !meshes.Contains(mf.sharedMesh)) meshes.Add(mf.sharedMesh);
            }

            if (mats.Count == 0 && meshes.Count == 0)
            {
                Debug.Log("[v1 清理] 没有发现内嵌材质/网格 —— 可能已经烘过了。");
                EditorUtility.DisplayDialog("v1 清理 · ①", "没有发现内嵌材质/网格，可能已经烘过了。", "好");
                return;
            }

            EnsureFolder(MaterialDir);
            if (meshes.Count > 0) EnsureFolder(MeshDir);

            var sb = new StringBuilder();
            int nMat = 0, nMesh = 0, dup = 0;

            foreach (var m in mats)
            {
                string path = AssetDatabase.GenerateUniqueAssetPath(MaterialDir + "/" + SafeName(m.name, "Greybox_" + (nMat + 1)) + ".mat");
                if (path != MaterialDir + "/" + SafeName(m.name, "Greybox_" + (nMat + 1)) + ".mat") dup++;
                AssetDatabase.CreateAsset(m, path);   // ★ 原地转成资产：场景里的引用会一起指过来
                nMat++;
                sb.AppendLine("  · " + path);
            }

            foreach (var me in meshes)
            {
                string path = AssetDatabase.GenerateUniqueAssetPath(MeshDir + "/" + SafeName(me.name, "Mesh") + ".asset");
                AssetDatabase.CreateAsset(me, path);
                nMesh++;
                sb.AppendLine("  · " + path);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[v1 清理] ① 已烘出 {nMat} 个材质 + {nMesh} 个网格" + (dup > 0 ? $"（有 {dup} 个重名，已自动加后缀）" : "") + "：\n" + sb);
            EditorUtility.DisplayDialog("v1 清理 · ①", $"烘完 {nMat} 个材质、{nMesh} 个网格。\n（重名自动加后缀：{dup} 个）\n\n记得 Ctrl+S 存场景。", "好");
        }

        // =====================================================================
        //  ② 把开场的东西收进 [开场] 父物体（层级归一）
        // =====================================================================
        [MenuItem("Snowrail/v1 清理（用完就删）/② 把开场的东西收进 [开场] 父物体", false, 101)]
        public static void NormalizeSceneHierarchy()
        {
            var scene = SceneManager.GetActiveScene();

            // ---- 找 / 建 [开场]（位置 0、旋转单位、缩放 1 ⇒ 子物体的世界坐标不变）----
            Transform parent = null;
            foreach (var t in FindAll<Transform>())
            {
                if (t != null && t.name == RootName) { parent = t; break; }
            }
            if (parent == null)
            {
                var go = new GameObject(RootName);
                Undo.RegisterCreatedObjectUndo(go, "创建 " + RootName);
                parent = go.transform;
                parent.position = Vector3.zero;
                parent.rotation = Quaternion.identity;
                parent.localScale = Vector3.one;
            }

            // ---- 把所有根物体收进去 ----
            int moved = 0;
            var sb = new StringBuilder();
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go == null || go == parent.gameObject) continue;
                Undo.SetTransformParent(go.transform, parent, "收进 " + RootName);
                moved++;
                sb.AppendLine("  · " + go.name);
            }

            // ---- 清掉"建灰盒"组件（灰盒已经生成好了，留着只会误点重建）与任何 Missing 脚本 ----
            int removed = 0;
            foreach (var go in FindAll<GameObject>())
            {
                if (go == null) continue;
                var greybox = go.GetComponent<CabinGreyboxBuilder>();
                if (greybox != null)
                {
                    Undo.DestroyObjectImmediate(greybox);
                    removed++;
                    sb.AppendLine("  · 删掉组件 CabinGreyboxBuilder ← " + go.name);
                }
                int missing = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
                if (missing > 0)
                {
                    removed += missing;
                    sb.AppendLine($"  · 清掉 Missing 脚本 ×{missing} ← " + go.name);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[v1 清理] ② 收进 {RootName}：{moved} 个根物体；清理组件：{removed} 个\n" + sb);
            EditorUtility.DisplayDialog("v1 清理 · ②", $"收了 {moved} 个根物体进 {RootName}，清了 {removed} 个组件。\n\nCtrl+S 存场景。", "好");
        }

        // =====================================================================
        //  ③ 夹紧窗外粒子发射盒（从 WindMistBuilder 搬过来的）
        //     口径：墙是 X = 常数平面，近侧面离墙至少留 MinClearance 米；
        //     **只推位置、不改厚度** ⇒ 发射体积、密度、观感全都不变。
        // =====================================================================
        private const float MinClearance = 2f;

        [MenuItem("Snowrail/v1 清理（用完就删）/③ 夹紧窗外粒子发射盒（防漏进车厢）", false, 102)]
        public static void ClampEmitterBoxes()
        {
            float wallLeft = float.NaN, wallRight = float.NaN;
            foreach (var t in Object.FindObjectsOfType<Transform>())
            {
                if (t == null) continue;
                if (t.name.Contains("window_left")) wallLeft = t.position.x;
                else if (t.name.Contains("window_right")) wallRight = t.position.x;
            }
            if (float.IsNaN(wallLeft) || float.IsNaN(wallRight))
            {
                Debug.LogWarning("[v1 清理] 找不到 window_left / window_right 两个窗户 —— 没法知道墙在哪，**没有改动任何东西**。");
                EditorUtility.DisplayDialog("v1 清理 · ③", "找不到 window_left / window_right 两个窗户，没有改动任何东西。", "好");
                return;
            }

            var sb = new StringBuilder();
            sb.AppendLine("夹紧窗外粒子的发射盒（左窗 X=" + wallLeft.ToString("0.##") + " / 右窗 X=" + wallRight.ToString("0.##") + "，要求近侧面离墙 ≥ " + MinClearance + " 米）：");
            int changed = 0, alreadyOk = 0, skipped = 0;

            foreach (var ps in Object.FindObjectsOfType<ParticleSystem>())
            {
                if (ps == null) continue;
                var tr = ps.transform;
                var shape = ps.shape;

                if (!shape.enabled || shape.shapeType != ParticleSystemShapeType.Box)
                { skipped++; sb.AppendLine("  · " + tr.name + "：不是 Box 发射器，跳过"); continue; }

                if (!Mathf.Approximately(tr.lossyScale.x, 1f) || !Mathf.Approximately(tr.lossyScale.z, 1f))
                    sb.AppendLine("  ⚠️ " + tr.name + "：物体本身有缩放 " + tr.lossyScale.ToString("0.##") + "，下面的 X 是按局部值算的，请自己再确认一眼");

                Vector3 sc = shape.scale;
                float x = tr.position.x;

                float side;
                if (x < wallLeft) side = -1f;
                else if (x > wallRight) side = 1f;
                else side = Mathf.Abs(x - wallLeft) <= Mathf.Abs(x - wallRight) ? -1f : 1f;

                float wall = side < 0 ? wallLeft : wallRight;
                float half = sc.x * 0.5f;
                float nearBefore = x - side * half;
                float clearanceBefore = side < 0 ? (wall - nearBefore) : (nearBefore - wall);
                if (clearanceBefore < 0f) clearanceBefore = -clearanceBefore;

                float targetX = side < 0 ? Mathf.Min(x, wall - MinClearance - half)
                                         : Mathf.Max(x, wall + MinClearance + half);

                if (Mathf.Abs(targetX - x) < 1e-4f)
                {
                    alreadyOk++;
                    sb.AppendLine($"  ✓ {tr.name}：已经在墙外（近侧面 X={nearBefore:0.##}，离墙 {clearanceBefore:0.##} 米），不动");
                    continue;
                }

                Undo.RecordObject(tr, "Clamp particle emitter box");
                tr.position = new Vector3(targetX, tr.position.y, tr.position.z);
                EditorUtility.SetDirty(tr);
                changed++;

                float nearAfter = targetX - side * half;
                sb.AppendLine($"  ★ {tr.name}：X {x:0.##} → {targetX:0.##}" + $"（近侧面 {nearBefore:0.##} → {nearAfter:0.##}，离墙 {clearanceBefore:0.##} → {Mathf.Abs(nearAfter - wall):0.##} 米）" + "　厚度/高度/长度与发射率都没动");
            }

            sb.AppendLine($"合计：推出去 {changed} 个 / 本来就安全 {alreadyOk} 个 / 跳过 {skipped} 个。可 Ctrl+Z 撤销。");
            Debug.Log("[v1 清理] ③ " + sb);
            EditorUtility.DisplayDialog("v1 清理 · ③", $"推出去 {changed} 个 / 本来就安全 {alreadyOk} 个 / 跳过 {skipped} 个。\n\nCtrl+S 存场景。", "好");
        }

        // =====================================================================
        //  ④ 报告（不改任何东西）
        // =====================================================================
        [MenuItem("Snowrail/v1 清理（用完就删）/④ 报告：跑一遍检查（不改东西）", false, 103)]
        public static void Report()
        {
            var scene = SceneManager.GetActiveScene();
            int embeddedMats = 0, embeddedMeshes = 0;
            int leak = 0;

            foreach (var r in FindAll<Renderer>())
            {
                if (r == null) continue;
                foreach (var m in r.sharedMaterials) if (IsEmbedded(m)) embeddedMats++;
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null && IsEmbedded(mf.sharedMesh)) embeddedMeshes++;
            }

            foreach (var ps in Object.FindObjectsOfType<ParticleSystem>())
            {
                if (ps == null) continue;
                var shape = ps.shape;
                if (!shape.enabled || shape.shapeType != ParticleSystemShapeType.Box) continue;
                float half = shape.scale.x * 0.5f;
                float x = ps.transform.position.x;
                if (Mathf.Abs(x) - half < 1.5f) leak++;
            }

            bool hasParent = false;
            foreach (var t in FindAll<Transform>()) if (t != null && t.name == RootName) hasParent = true;
            int greyboxComp = FindAll<CabinGreyboxBuilder>().Length;

            Debug.Log($"[v1 清理·报告] 场景「{scene.name}」\n"
                    + $"  · 根物体 {scene.GetRootGameObjects().Length} 个；{RootName}：{(hasParent ? "已建 ✓" : "还没建")}\n"
                    + $"  · 内嵌材质引用 {embeddedMats} 处 / 内嵌网格 {embeddedMeshes} 处（都是 0 = 已全部资产化）\n"
                    + $"  · 建灰盒组件：{(greyboxComp > 0 ? "还在（跑 ② 会删掉）" : "已清掉 ✓")}\n"
                    + $"  · 会漏进车厢的粒子发射盒：{leak} 个（跑 ③ 归零）");
        }

        // =====================================================================
        //  内部
        // =====================================================================
        /// <summary>找场景里的对象，**含未激活的**。
        /// ⚠️ 不能用 `FindObjectsOfType&lt;T&gt;(true)` —— 那个泛型重载在 Unity 2022.3 里不存在
        ///    （XML 里只有非泛型的 `FindObjectsOfType(Type, bool)`）。</summary>
        private static T[] FindAll<T>() where T : Object
        {
            return (T[])Object.FindObjectsOfType(typeof(T), true);
        }

        /// <summary>是不是"内嵌"的对象（场景里内嵌 / 运行时生成）—— 这正是要烘成资产的。
        /// Unity 内置资源（Cube 网格等）的 path 是 Library/unity default resources ⇒ 自动跳过。</summary>
        private static bool IsEmbedded(Object o)
        {
            if (o == null) return false;
            string path = AssetDatabase.GetAssetPath(o);
            return string.IsNullOrEmpty(path) || path.EndsWith(".unity");
        }

        private static string SafeName(string raw, string fallback)
        {
            if (string.IsNullOrWhiteSpace(raw)) raw = fallback;
            var sb = new StringBuilder();
            foreach (char c in raw)
            {
                if (char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == ' ') sb.Append(c);
            }
            string s = sb.ToString().Trim();
            return s.Length == 0 ? fallback : s;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            string leaf = System.IO.Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
#endif

// =============================================================================
// HandCardEditorMenu.cs —— 手牌 HUD 的 Editor 菜单（接线 / 发牌 / 诊断）
//
// 原先是三个文件（HandLayoutSetupTool / HandLayoutDebugMenu / HandCardDiagnostics），
// 现在合并成一个入口，菜单仍挂在 Snowrail → 卡牌 下：
//   19  一键接入手牌布局（当前场景/预制体）  ← 改场景/预制体
//   21  测试：发 9 张手牌（刚溢出）           ← Play 中
//   22  测试：发 30 张手牌（长堆叠）          ← Play 中
//   23  诊断手牌 HUD（Play 中）               ← Play 中
//
// 纯逻辑自检仍在 HandLayoutSelfCheck.cs（菜单 20），它不碰场景，单独放。
// =============================================================================
using System.Text;
using Snowrail.Core;
using Snowrail.Events;
using Snowrail.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.Cards.EditorTools
{
    public static class HandCardEditorMenu
    {
        private const string SettingsPath = "Assets/Settings/Cards/HandCardLayoutSettings.asset";
        private const string LeftName = "ScrollLeft";
        private const string RightName = "ScrollRight";

        // ---------------------------------------------------------------------
        //  ① 一键接入（场景 / Prefab Mode 都可用）
        // ---------------------------------------------------------------------
        [MenuItem("Snowrail/卡牌/一键接入手牌布局（当前场景/预制体）", false, 19)]
        private static void Setup()
        {
            HandCardHud hud = FindHud(out var where);
            if (hud == null)
            {
                Debug.LogError("[Cards] 当前场景 / 预制体里找不到 HandCardHud。先打开 InteriorUI.prefab 或含手牌 HUD 的场景。");
                return;
            }

            var settings = AssetDatabase.LoadAssetAtPath<HandCardLayoutSettings>(SettingsPath);
            if (settings == null)
            {
                Debug.LogError($"[Cards] 找不到配置资产：{SettingsPath}。");
                return;
            }

            var panel = hud.Panel;
            if (panel == null)
            {
                Debug.LogError("[Cards] HandCardHud 的 Panel 为空。");
                return;
            }

            HandScrollZone left = EnsureZone(panel, LeftName, -1);
            HandScrollZone right = EnsureZone(panel, RightName, 1);

            var so = new SerializedObject(hud);
            so.FindProperty("_layoutSettings").objectReferenceValue = settings;
            so.FindProperty("_scrollLeft").objectReferenceValue = left;
            so.FindProperty("_scrollRight").objectReferenceValue = right;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(hud);
            if (hud.gameObject.scene.IsValid())
                EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);

            Selection.activeGameObject = hud.gameObject;
            EditorGUIUtility.PingObject(hud);

            Debug.Log($"[Cards] 手牌布局已接入（{where}）：配置 {settings.name}，感应区 {LeftName} / {RightName}。\n" +
                      "· 在 Prefab Mode 里改的：记得保存预制体，否则只留在当前预览里。\n" +
                      "· 在普通场景里改的：只影响这个场景；要影响所有场景请打开 Assets/Prefabs/UI/InteriorUI.prefab 再跑一次。");
        }

        // ---------------------------------------------------------------------
        //  ② 测试发牌（Play 中）
        // ---------------------------------------------------------------------
        [MenuItem("Snowrail/卡牌/测试：发 9 张手牌（刚溢出）", false, 21)]
        private static void DealNine() => Deal(9);

        [MenuItem("Snowrail/卡牌/测试：发 30 张手牌（长堆叠）", false, 22)]
        private static void DealThirty() => Deal(30);

        // ---------------------------------------------------------------------
        //  ③ 运行时诊断（Play 中）
        // ---------------------------------------------------------------------
        [MenuItem("Snowrail/卡牌/诊断手牌 HUD（Play 中）", false, 23)]
        private static void Diagnose()
        {
            var all = Object.FindObjectsOfType<HandCardHud>(true);
            var sb = new StringBuilder();

            sb.AppendLine($"[Cards][诊断] isPlaying={Application.isPlaying} timeScale={Time.timeScale:0.##} " +
                          $"找到 {all.Length} 份 HandCardHud；Instance={(HandCardHud.Instance != null ? HandCardHud.Instance.name : "null")}");

            for (int i = 0; i < all.Length; i++)
            {
                HandCardHud hud = all[i];
                if (hud == null) { sb.AppendLine($"  [{i}] (已被销毁)"); continue; }

                var so = new SerializedObject(hud);
                var settings = so.FindProperty("_layoutSettings")?.objectReferenceValue;
                var left = so.FindProperty("_scrollLeft")?.objectReferenceValue;
                var right = so.FindProperty("_scrollRight")?.objectReferenceValue;
                var cardRootProp = so.FindProperty("_cardRoot")?.objectReferenceValue;
                var cardRoot = cardRootProp as RectTransform;
                int dropZones = so.FindProperty("_dropZones")?.arraySize ?? 0;

                sb.AppendLine($"  [{i}] {hud.name}");
                sb.AppendLine($"      hierarchy={HierarchyPath(hud.transform)}");
                sb.AppendLine($"      activeSelf={hud.gameObject.activeSelf} activeInHierarchy={hud.gameObject.activeInHierarchy} " +
                              $"enabled={hud.enabled} isInstance={ReferenceEquals(HandCardHud.Instance, hud)}");
                sb.AppendLine($"      hasLayout={hud.HasLayout} layoutTicks={hud.LayoutTicks}");
                sb.AppendLine($"      settings={(settings != null ? settings.name : "null")} " +
                              $"left={(left != null ? left.name : "null")} right={(right != null ? right.name : "null")} " +
                              $"cardRoot={(cardRoot != null ? cardRoot.name : "null")} dropZones={dropZones}");
                sb.AppendLine($"      hand={(Services.Hand != null ? Services.Hand.GetHandWithTemporary(ControlledCharacterId()).Count.ToString() : "no system")} " +
                              $"cardRootChildren={(cardRoot != null ? cardRoot.childCount : -1)} " +
                              $"cardRootWidth={(cardRoot != null ? cardRoot.rect.width : -1f):0.#}");

                Transform missing = FirstInactiveAncestor(hud.transform);
                if (missing != null) sb.AppendLine($"      ★ 最近一个 inactive 的祖先：{missing.name}（它会让 Update 停止）");
            }

            Debug.LogWarning(sb.ToString());
        }

        // ---------------------------------------------------------------------
        //  共用
        // ---------------------------------------------------------------------
        private static string ControlledCharacterId()
        {
            return GameManager.Instance != null && GameManager.Instance.State != null
                ? GameManager.Instance.State.ControlledCharacterId
                : null;
        }

        private static void Deal(int count)
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[Cards] 这个菜单只在 Play 模式里用。");
                return;
            }

            var hand = Services.Hand;
            if (hand == null)
            {
                Debug.LogWarning("[Cards] 手牌系统还没注册。");
                return;
            }
            string characterId = ControlledCharacterId();
            var handList = hand.GetHandList(characterId);
            if (handList == null)
            {
                Debug.LogWarning("[Cards] 当前角色没有手牌列表。");
                return;
            }

            var catalog = Resources.Load<CardCatalog>(CardCatalog.DefaultResourcePath);
            if (catalog == null || catalog.Count == 0)
            {
                Debug.LogWarning("[Cards] 找不到 CardCatalog（Resources/EventData/CardCatalog.asset）或它是空的。");
                return;
            }

            int added = 0;
            for (int i = 0; i < count; i++)
            {
                var data = catalog.Cards[i % catalog.Count];
                if (data == null) continue;
                if (hand.Create(data, handList, CardZone.Hand) != null) added++;
            }

            Debug.Log($"[Cards] 测试发牌：+{added} 张，当前手牌 {handList.Count} 张。");
        }

        private static HandCardHud FindHud(out string where)
        {
            where = null;

            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.prefabContentsRoot != null)
            {
                var inStage = stage.prefabContentsRoot.GetComponentInChildren<HandCardHud>(true);
                if (inStage != null)
                {
                    where = "Prefab Mode：" + stage.assetPath;
                    return inStage;
                }
            }

            var all = Object.FindObjectsOfType<HandCardHud>(true);
            if (all == null || all.Length == 0) return null;

            where = "场景 " + all[0].gameObject.scene.name;
            if (all.Length > 1)
            {
                where += $"（场景里有 {all.Length} 份 HandCardHud，只接了第一份）";
                Debug.LogWarning($"[Cards] 场景里有 {all.Length} 份 HandCardHud，只处理了 {all[0].name}。");
            }
            return all[0];
        }

        private static HandScrollZone EnsureZone(RectTransform panel, string name, int direction)
        {
            Transform existing = panel.Find(name);
            GameObject go;

            if (existing != null)
            {
                go = existing.gameObject;
            }
            else
            {
                go = new GameObject(name, typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(go, "Create " + name);
                go.transform.SetParent(panel, false);
            }

            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(44f, 210f);
            rt.anchoredPosition = Vector2.zero;

            // 清理同名重复节点（常见于"预制体里已经有一套、场景里又加了一套"）
            for (int i = panel.childCount - 1; i >= 0; i--)
            {
                Transform child = panel.GetChild(i);
                if (child == null || child == go.transform) continue;
                if (child.name != name) continue;
                Debug.LogWarning($"[Cards] 发现重复的 {name}（{child.name}），已删除多余的一份。");
                Undo.DestroyObjectImmediate(child.gameObject);
            }

            var zone = go.GetComponent<HandScrollZone>();
            if (zone == null) zone = Undo.AddComponent<HandScrollZone>(go);
            zone.Configure(direction);

            var image = go.GetComponent<Image>();
            if (image == null) image = Undo.AddComponent<Image>(go);
            image.color = new Color(0f, 0f, 0f, 0f);   // 全透明，只接射线
            image.raycastTarget = true;

            return zone;
        }

        private static Transform FirstInactiveAncestor(Transform t)
        {
            Transform cur = t;
            while (cur != null)
            {
                if (!cur.gameObject.activeSelf) return cur;
                cur = cur.parent;
            }
            return null;
        }

        private static string HierarchyPath(Transform t)
        {
            var sb = new StringBuilder(t.name);
            Transform cur = t.parent;
            while (cur != null) { sb.Insert(0, cur.name + "/"); cur = cur.parent; }
            return sb.ToString();
        }
    }
}

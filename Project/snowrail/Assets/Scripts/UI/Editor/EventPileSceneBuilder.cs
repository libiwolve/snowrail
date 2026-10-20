// =============================================================================
//  EventPileSceneBuilder.cs —— 把「事件牌堆」一键摆进当前场景（Editor only）
//  归属：UI/Editor（跟 InteriorHudBuilder / EventCardPopupBuilder 同一个套路）。
//
//  ★ 为什么需要它：EventPileView 现在是一个**普通场景组件** ——
//    "哪个场景挂了它，哪个场景就有事件 UI"。手动摆要先建空物体、再 AddComponent、再改名，
//    这个菜单一步到位。
//
//  ★ 它**不做**的事：
//    · 不建 Canvas —— EventPileView 自己会在运行时建（编辑模式里建了也看不到内容）
//    · 不建 UnityEngine.EventSystems.EventSystem —— 那是 D6 决定不管的东西，只提示
//    · 不碰任何事件逻辑
// =============================================================================
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Snowrail.UI.EditorTools
{
    public static class EventPileSceneBuilder
    {
        private const string RootName = "[EventUI]";
        private const string UndoLabel = "加事件 UI";

        [MenuItem("Tools/Snowrail/给当前场景加「事件 UI」", false, 60)]
        public static void AddToCurrentScene()
        {
            var existing = Object.FindObjectOfType<EventUIHost>();
            if (existing != null)
            {
                Selection.activeGameObject = existing.gameObject;
                Debug.LogWarning($"[UI] 当前场景已经有事件 UI 宿主了（{existing.name}），已帮你选中。", existing);
                return;
            }

            // 预制体不存在就先生成（和 InteriorUI 一样：一个预制体，运行时 Load 进来）
            var prefab = EventUIPrefabBuilder.EnsurePrefab();
            if (prefab == null) return;

            var go = new GameObject(RootName, typeof(RectTransform));
            var host = go.AddComponent<EventUIHost>();
            Undo.RegisterCreatedObjectUndo(go, UndoLabel);

            // 用 SerializedObject 连线 —— 和 InteriorHudBuilder 的 Ref() 同一个做法
            var so = new SerializedObject(host);
            var prop = so.FindProperty("_prefab");
            if (prop != null)
            {
                prop.objectReferenceValue = prefab;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.MarkSceneDirty(go.scene);
            Selection.activeGameObject = go;

            Debug.Log($"[UI] 已给当前场景加「{RootName}」⇒ 运行时用 Services.UI.LoadUIPrefab 加载 {prefab.name}。");
        }

        [MenuItem("Tools/Snowrail/清除事件 UI（当前场景）", false, 61)]
        public static void RemoveFromCurrentScene()
        {
            var hosts = Object.FindObjectsOfType<EventUIHost>();
            if (hosts == null || hosts.Length == 0)
            {
                Debug.LogWarning("[UI] 当前场景里没有事件 UI 宿主。");
                return;
            }

            for (int i = 0; i < hosts.Length; i++) Undo.DestroyObjectImmediate(hosts[i].gameObject);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[UI] 已移除 {hosts.Length} 个事件 UI 宿主。");
        }
    }
}

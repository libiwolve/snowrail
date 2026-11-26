using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>所有探险棋子共用一个 hy3d 模型：节点图、棋盘行走、兜底地图都从这里取。</summary>
    public static class ExplorerPawnArt
    {
        public const string ResourcePath = "Expedition/ExplorerToken";

        public static GameObject Create()
        {
            var prefab = Resources.Load<GameObject>(ResourcePath);
            if (prefab != null)
            {
                var pawn = Object.Instantiate(prefab);
                pawn.name = "ExplorerToken";
                return pawn;
            }

            // 资源缺失时的最小兜底，保证流程不因美术缺失中断。
            var root = new GameObject("ExplorerTokenFallback");
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.42f, 0f);
            body.transform.localScale = new Vector3(0.42f, 0.42f, 0.42f);
            Object.Destroy(body.GetComponent<Collider>());
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            body.GetComponent<Renderer>().sharedMaterial = new Material(shader) { color = new Color(0.35f, 0.45f, 0.55f) };
            return root;
        }
    }
}

// =============================================================================
//  CardStageDiagnostics.cs —— 渲染层诊断（Editor only，Play 模式下用）
//  归属：Cards/Editor
//
//  ★ 干什么
//    一次性打印“RT 链路”上的所有关键数值，用来定位“卡没出现 / 位置不对 / 颜色不对”。
//    不修改任何东西。
//
//  ★ 怎么用
//    Play → 菜单「Tools/Snowrail/卡牌 3D：④ 渲染层诊断」，然后把 Console 里 [Diag] 开头的行贴回来。
// =============================================================================
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.Cards.EditorTools
{
    public static class CardStageDiagnostics
    {
        [MenuItem("Tools/Snowrail/卡牌 3D：④ 渲染层诊断（Play 模式）", false, 63)]
        public static void Run()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[Diag] 先进入 Play 模式。");
                return;
            }

            var sb = new StringBuilder();
            sb.AppendLine($"[Diag] 屏幕 {Screen.width}×{Screen.height}");

            // 0) 最容易踩：占位卡资源在不在（不在 = 没模型的卡直接不画）
            var placeholder = Resources.Load<GameObject>("Cards/Card_Placeholder");
            sb.AppendLine($"[Diag] 占位卡 Resources/Cards/Card_Placeholder = " +
                          $"{(placeholder != null ? "有" : "★缺失（重跑「① 生成 8 张原型的 Prefab」）")}");

            var hud = Object.FindFirstObjectByType<HandCardHud>();
            if (hud == null)
            {
                sb.AppendLine("[Diag] 场景里没有 HandCardHud（这个场景没有手牌）。");
                Debug.Log(sb.ToString());
                return;
            }

            var stage = hud.Stage;
            if (stage == null)
            {
                sb.AppendLine("[Diag] HandCardHud.Stage 为空 —— Awake 里的 EnsureStage() 没成功（看有没有 Canvas 报错）。");
                Debug.Log(sb.ToString());
                return;
            }

            // ---- 相机 / RT ----
            var cam = stage.Cam;
            sb.AppendLine($"[Diag] Stage={stage.name} cam={(cam != null ? "有" : "无")}");
            if (cam != null)
            {
                sb.AppendLine($"[Diag]   相机 enabled={cam.enabled} orthographic={cam.orthographic} " +
                              $"size={cam.orthographicSize:0.####} cullingMask={cam.cullingMask} (CardLayer={1 << LayerMask.NameToLayer(CardStageRenderer.CardLayerName)})");
            }
            var rt = stage.Target;
            sb.AppendLine($"[Diag]   RT={(rt != null ? $"{rt.width}×{rt.height}" : "空")}，" +
                          $"Surface.texture={(stage.Surface != null && stage.Surface.texture != null ? stage.Surface.texture.name : "空")}");

            // ---- RawImage 在屏幕上的位置 ----
            if (stage.Surface != null)
            {
                var corners = new Vector3[4];
                stage.Surface.rectTransform.GetWorldCorners(corners);
                sb.AppendLine($"[Diag] Surface 世界四角：{corners[0]:0} {corners[1]:0} {corners[2]:0} {corners[3]:0}");

                var canvas = stage.Surface.canvas;
                sb.AppendLine($"[Diag] Surface 所在 Canvas：{(canvas != null ? canvas.name : "无")} " +
                              $"order={canvas?.sortingOrder} override={canvas?.overrideSorting} " +
                              $"raycastTarget={stage.Surface.raycastTarget}");
            }

            // ---- 3D 卡实例 ----
            var root = stage.StageRoot;
            sb.AppendLine($"[Diag] StageRoot 下 {root.childCount} 个 3D 卡：");
            for (int i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i);
                var renderers = child.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0)
                {
                    sb.AppendLine($"[Diag]   [{i}] {child.name} ★没有 Renderer");
                    continue;
                }

                var b = renderers[0].bounds;
                for (int r = 1; r < renderers.Length; r++) b.Encapsulate(renderers[r].bounds);

                var mat = renderers[0].sharedMaterial;
                sb.AppendLine($"[Diag]   [{i}] {child.name} layer={child.gameObject.layer} " +
                              $"pos={child.localPosition:0.####} scale={child.localScale.x:0.####} " +
                              $"bounds.size={b.size:0.####} center={b.center:0.####}");
                sb.AppendLine($"[Diag]        材质={(mat != null ? mat.name : "空")} " +
                              $"shader={(mat != null && mat.shader != null ? mat.shader.name : "空")} " +
                              $"贴图={(mat != null && mat.GetTexture("_BaseMap") != null ? mat.GetTexture("_BaseMap").name : "无")}");
            }

            // ---- UI 代理 ----
            var cardRoot = hud.CardRoot;
            sb.AppendLine($"[Diag] Cards 下 {cardRoot.childCount} 个透明代理：");
            for (int i = 0; i < cardRoot.childCount; i++)
            {
                var proxy = cardRoot.GetChild(i) as RectTransform;
                if (proxy == null) continue;

                var corners = new Vector3[4];
                proxy.GetWorldCorners(corners);
                var size = new Vector2(corners[2].x - corners[0].x, corners[2].y - corners[0].y);
                var image = proxy.GetComponent<Image>();
                sb.AppendLine($"[Diag]   [{i}] {proxy.name} 屏幕中心={(corners[0] + corners[2]) * 0.5f} " +
                              $"尺寸={size:0} image.alpha={(image != null ? image.color.a : -1f):0.##}");
            }

            Debug.Log(sb.ToString());
        }
    }
}

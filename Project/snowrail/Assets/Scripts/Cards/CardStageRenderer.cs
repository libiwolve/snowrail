// =============================================================================
//  CardStageRenderer.cs —— 卡牌的「独立渲染层」（把 3D 卡画成一张 2D 贴图贴回 UI）
//  归属：Cards
//  设计文档：Assets/Scripts/UI/Plan/2026-11-06-手牌3D化设计.md（三·六 / 4.2 / 4.4 / 4.8）
//
//  ★ 干什么
//    一个正交相机只照 CardLayer，把 3D 卡渲染进 RenderTexture，
//    再用一层 RawImage 贴到 UI 上。于是：
//      · 手牌不跟主相机走 —— 屏幕缩放/相机移动都只改正交相机参数
//      · 交互完全留在 uGUI（HandCardView / HandCardDropZone 一行不改）
//
//  ★ 为什么要“每方一个”
//    三层排序没法用一个 RawImage 表达：手牌在 Canvas 100、牌堆在 110、拖拽要在 130 之上。
//    所以手牌一个实例、牌堆另一个实例，各自把自己的 RawImage 放在正确的排序层里。
//
//  ★ 用法（调用方）
//    var stage = CardStageRenderer.Create("[CardStage-Hand]", surfaceParent: canvasRect, fullscreen: true);
//    stage.Place(cardRoot, proxyRect, siblingIndex);   // 每帧丢进 LateUpdate 之前调即可
//    stage.SetDirty();                                  // 内容变了才重渲
//
//  ★ 坐标系：只有“像素”
//    Stage 的本地坐标以 RT 中心为原点，1 像素 = UnitsPerPixel 世界单位。
//    代理的 rect 用 TransformPoint 取世界坐标 —— Screen Space-Overlay 的 Canvas 下
//    世界坐标**就是屏幕像素**，缩放已经含在里面（所以不用管 canvas.scaleFactor）。
// =============================================================================
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.Cards
{
    [DisallowMultipleComponent]
    public sealed class CardStageRenderer : MonoBehaviour
    {
        /// <summary>1 RT 像素 = 这么多世界单位。相机 orthographicSize 与它保持一致。</summary>
        public const float UnitsPerPixel = 0.001f;

        /// <summary>卡与卡之间的 Z 间隔（世界单位）。必须 ≥ 卡厚（场景里约 3e-4），否则会穿模。
        /// 文档：卡厚 × 1.2 ≈ 3.6e-4；这里取大一点的 0.002 更安全（视觉上仍是“贴在一起”）。</summary>
        private const float ZStep = 0.002f;

        /// <summary>卡牌专用 Layer 名（Project Settings → Tags and Layers 里的 index 8）。</summary>
        public const string CardLayerName = "CardLayer";

        public Camera Cam { get; private set; }
        public Transform StageRoot { get; private set; }
        public RawImage Surface { get; private set; }
        public RenderTexture Target { get; private set; }

        /// <summary>拖拽时的嵌套 Canvas 排序值：要比 DragLayer(130) 高，拖着牌经过牌桌也能看见。</summary>
        public const int ElevatedOrder = 140;

        private RectTransform _surfaceParent;
        private bool _fullscreen;
        private bool _dirty = true;
        private readonly CardStageMaterials _materials = new CardStageMaterials();
        private Vector2Int _size;
        private readonly List<Renderer> _all = new List<Renderer>();

        /// <summary>CardLayer 的位掩码（要能从别的相机里剔掉）。</summary>
        private int _cardMask;

        /// <summary>本 Stage 占用的世界坐标槽位（-1 = 未占用）。★ 必页：Stage 之间必须错开。</summary>
        private int _slot = -1;

        /// <summary>已被占用的槽位（牌桌窗反复消建也能回收，不会让坐标越飘越大）。</summary>
        private static readonly HashSet<int> _usedSlots = new HashSet<int>();

        /// <summary>相邻两个 Stage 的世界间距（正交视野只有 ±0.25，20 足够）。</summary>
        private const float StageSpacing = 20f;

        /// <summary>RawImage 自己的 Canvas（默让父 Canvas 排；拖拽时改成 overrideSorting 抬到最上）。</summary>
        private Canvas _surfaceCanvas;

        /// <summary>每张卡的自带高度（未缩放的基准）。★ 不能用实时 bounds 算，否则会缩放反馈循环。</summary>
        private readonly Dictionary<Transform, float> _baseHeights = new Dictionary<Transform, float>();
        private readonly Dictionary<Transform, Quaternion> _baseRotations = new Dictionary<Transform, Quaternion>();

        /// <summary>创建一套完整的手牌/牌堆渲染层（自建场景根节点，不进任何 prefab）。</summary>
        /// <param name="name">根节点名，例如 "[CardStage-Hand]"。</param>
        /// <param name="surfaceParent">RawImage 的父节点。★ 不要传布局组里（会被当成一张卡排）。</param>
        /// <param name="fullscreen">true = RT 覆盖全屏（手牌要拖拽）；false = 只覆盖 surfaceParent 区域（牌堆）。</param>
        public static CardStageRenderer Create(string name, RectTransform surfaceParent, bool fullscreen)
        {
            var go = new GameObject(name);
            var stage = go.AddComponent<CardStageRenderer>();
            stage.Initialize(surfaceParent, fullscreen);
            return stage;
        }

        private void Initialize(RectTransform surfaceParent, bool fullscreen)
        {
            _surfaceParent = surfaceParent;
            _fullscreen = fullscreen;

            // 3D 卡的父节点：所有卡的“位置/缩放/Z”都相对它
            var root = new GameObject("StageRoot");
            root.transform.SetParent(transform, false);
            StageRoot = root.transform;

            // 正交相机：只照 CardLayer，输出到 RT
            var camGo = new GameObject("CardCamera");
            camGo.transform.SetParent(transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0f, -1f);
            camGo.transform.localRotation = Quaternion.identity;

            Cam = camGo.AddComponent<Camera>();
            Cam.orthographic = true;
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = new Color(0f, 0f, 0f, 0f);   // ★ 透明底，RT 贴到 UI 上才不挡东西
            Cam.nearClipPlane = 0.01f;
            Cam.farClipPlane = 10f;
            Cam.allowHDR = false;
            Cam.allowMSAA = true;      // 卡边更干净
            Cam.depth = -100;          // 不参与主相机的排序

            _cardMask = LayerMaskFor(CardLayerName);
            Cam.cullingMask = _cardMask;

            // ★ 双保险一：把整个 Stage 挪到离场景很远的地方（主相机看不到），
            //   而且**每个 Stage 错开一个 X**：三套 Stage 如果都在 (0,-5000,0) 重叠，
            //   各自的相机就会把别人的卡也照进自己的 RT（牌桌上凭空多出一大一小两张卡）。
            //   正交相机的视野只有 ±0.25 单位，隔 20 单位就彻底互不可见。
            //   相机是子节点，跟着走，正交大小不受影响。
            transform.position = new Vector3(ClaimSlot() * StageSpacing, -5000f, 0f);

            // ★ 双保险二：每次其它相机渲染前，把 CardLayer 从它的 cullingMask 里剔掉。
            //   只在创建时改一次不够 —— 切场景后主相机会换人。
            Camera.onPreCull += CullFromOtherCameras;

            // RawImage：贴 RT。★ raycastTarget = false，否则全屏面片会把下面所有 UI 的点击全吃掉
            var surfaceGo = new GameObject("CardSurface", typeof(RectTransform), typeof(RawImage));
            var surfaceRect = (RectTransform)surfaceGo.transform;
            surfaceRect.SetParent(surfaceParent, false);
            surfaceRect.anchorMin = Vector2.zero;
            surfaceRect.anchorMax = Vector2.one;
            surfaceRect.offsetMin = Vector2.zero;
            surfaceRect.offsetMax = Vector2.zero;

            Surface = surfaceGo.GetComponent<RawImage>();
            Surface.raycastTarget = false;

            // 自带一个嵌套 Canvas：平时 overrideSorting=false（随父 Canvas 排 100），
            // 拖拽时临时抬到 ElevatedOrder(140)，让“手牌区的卡”也能盖在牌桌窗口上。
            _surfaceCanvas = surfaceGo.AddComponent<Canvas>();
            _surfaceCanvas.overrideSorting = false;

            SyncSize(force: true);
        }

        /// <summary>拖拽时抬到所有 UI 之上；松手后回到原来的排序层。</summary>
        public void SetElevated(bool elevated)
        {
            if (_surfaceCanvas == null) return;

            _surfaceCanvas.overrideSorting = elevated;
            if (elevated) _surfaceCanvas.sortingOrder = ElevatedOrder;
        }

        private void OnDestroy()
        {
            _materials.Dispose();
            Camera.onPreCull -= CullFromOtherCameras;

            if (_slot >= 0)
            {
                _usedSlots.Remove(_slot);
                _slot = -1;
            }

            if (Target != null)
            {
                Target.Release();
                Destroy(Target);
                Target = null;
            }
        }

        /// <summary>拿一个最小的空闲槽位（牌桌窗会反复建/拆）。</summary>
        private int ClaimSlot()
        {
            int slot = 0;
            while (_usedSlots.Contains(slot)) slot++;
            _usedSlots.Add(slot);
            _slot = slot;
            return slot;
        }

        /// <summary>把 CardLayer 从其它相机（主相机 / UI 相机 / 反射探头）里全部剔掉。</summary>
        /// <remarks>
        /// ★ 别的 Stage 相机<b>不能剔</b>：它们照的也是 CardLayer。
        ///   早期只有手牌+牌堆两个 Stage 时，谁被剔谁就永远渲不出卡（cullingMask 是永久改的），
        ///   多一个牌桌 Stage 之后冲突概率大增 ⇒ 必须显式跳过。
        /// </remarks>
        private void CullFromOtherCameras(Camera other)
        {
            if (other == null || other == Cam || _cardMask == 0) return;

            // 同行（另一个 Stage 的相机）不算“其它相机”
            if (other.GetComponentInParent<CardStageRenderer>() != null) return;

            other.cullingMask &= ~_cardMask;
        }

        private void LateUpdate()
        {
            if (!SyncSize(false)) return;

            // 脏才渲染：开一帧 enabled，渲完就关。静态手牌不占 GPU。
            Cam.enabled = _dirty;
            _dirty = false;
        }

        /// <summary>内容变了（新建/销毁卡、拖拽、悬停、入场动画中）调一次。</summary>
        public void SetDirty() => _dirty = true;

        /// <summary>
        /// 排障用：Play 时选中 [CardStage-*] 节点 → 组件右上角 ⋮ → 「诊断：打印本渲染层」。
        /// 不走全局菜单（占了菜单就一堆东西找不到）。
        /// </summary>
        [ContextMenu("诊断：打印本渲染层")]
        private void LogDiagnostics()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"[CardStage] {name}  屏幕 {Screen.width}×{Screen.height}");

            if (Cam != null)
                sb.AppendLine($"  相机 enabled={Cam.enabled} ortho={Cam.orthographic} " +
                              $"size={Cam.orthographicSize:0.####} mask={Cam.cullingMask}");

            sb.AppendLine($"  RT={(Target != null ? $"{Target.width}×{Target.height}" : "空")} dirty={_dirty} " +
                          $"已登记 {_baseHeights.Count} 张卡");

            if (Surface != null)
            {
                var corners = new Vector3[4];
                Surface.rectTransform.GetWorldCorners(corners);
                sb.AppendLine($"  Surface {corners[0]:0} → {corners[2]:0} raycast={Surface.raycastTarget}");
            }

            if (StageRoot != null)
            {
                sb.AppendLine($"  StageRoot 下 {StageRoot.childCount} 个卡：");
                for (int i = 0; i < StageRoot.childCount; i++)
                {
                    var child = StageRoot.GetChild(i);
                    var renderers = child.GetComponentsInChildren<Renderer>(true);
                    if (renderers.Length == 0)
                    {
                        sb.AppendLine($"    [{i}] {child.name} ★没有 Renderer");
                        continue;
                    }

                    var bounds = renderers[0].bounds;
                    for (int r = 1; r < renderers.Length; r++) bounds.Encapsulate(renderers[r].bounds);

                    var mat = renderers[0].sharedMaterial;
                    sb.AppendLine($"    [{i}] {child.name} layer={child.gameObject.layer} " +
                                  $"pos={child.localPosition:0.####} scale={child.localScale.x:0.##} " +
                                  $"bounds={bounds.size:0.####}");
                    sb.AppendLine($"         材质={(mat != null ? mat.name : "空")} " +
                                  $"shader={(mat != null && mat.shader != null ? mat.shader.name : "空")}");
                }
            }

            Debug.Log(sb.ToString());
        }

        /// <summary>诊断用：已经登记过基准尺寸的卡数量。</summary>
        public int TrackedCount => _baseHeights.Count;

        /// <summary>
        /// 登记一张 3D 卡。★ 必须在卡还是**未缩放**状态时调（刚实例化、还没被 Place 写过 scale）。
        /// 这里量一次基准高度存起来，以后 Place 都用它算缩放。
        /// </summary>
        public void Track(Transform card)
        {
            if (card == null) return;
            _materials.Track(card);

            _baseHeights[card] = MeasureHeight(card);
            _baseRotations[card] = card.localRotation;

            // ★ 顺手把整棵树改成 CardLayer：相机只照这一层，忘了设就是“卡不见了”
            var layer = LayerMask.NameToLayer(CardLayerName);
            if (layer >= 0) SetLayerRecursive(card.gameObject, layer);

            SetDirty();
        }

        /// <summary>卡被销毁时调（不调也不会崩，只是字典里留一个空引用）。</summary>
        public void Untrack(Transform card)
        {
            if (card == null) return;
            _materials.Untrack(card);
            _baseHeights.Remove(card);
            _baseRotations.Remove(card);
            SetDirty();
        }

        /// <summary>
        /// 把一张 3D 卡摆到某个 UI 代理的位置与大小上。
        /// </summary>
        /// <param name="card">3D 卡根节点（必须是 StageRoot 的子节点）。</param>
        /// <param name="proxy">透明 UI 代理（HandCardView 所在的 RectTransform）。</param>
        /// <param name="order">排序序号：越大越靠前（一般传代理的 GetSiblingIndex）。</param>
        public void Place(Transform card, RectTransform proxy, int order, bool followProxyRoll = false)
        {
            if (card == null || proxy == null) return;
            if (followProxyRoll && _baseRotations.TryGetValue(card, out var baseRotation))
            {
                var rotation = Quaternion.AngleAxis(proxy.eulerAngles.z, Vector3.forward) * baseRotation;
                if (card.localRotation != rotation) { card.localRotation = rotation; _dirty = true; }
            }

            // 代理中心的世界坐标 = 屏幕像素（Overlay Canvas）
            var center = proxy.TransformPoint(proxy.rect.center);
            var local = ScreenToStage(center);

            // ★ 只有真的变了才置脏：手牌静态时完全不重渲
            var position = new Vector3(local.x, local.y, -order * ZStep);
            if (card.localPosition != position)
            {
                card.localPosition = position;
                _dirty = true;
            }

            // 尺寸也完全由代理驱动：悬停放大 1.08、布局组尺寸变化都自动跟上
            if (_baseHeights.TryGetValue(card, out var baseHeight) && baseHeight > 1e-6f)
            {
                var worldHeight = ProxyScreenSize(proxy).y * UnitsPerPixel;
                var scale = worldHeight / baseHeight;
                var target = new Vector3(scale, scale, scale);
                if (card.localScale != target)
                {
                    card.localScale = target;
                    _dirty = true;
                }
            }
        }

        /// <summary>代理在屏幕上的宽高（像素，已含 Canvas 缩放）。</summary>
        public Vector2 ProxyScreenSize(RectTransform proxy)
        {
            var corners = new Vector3[4];
            proxy.GetWorldCorners(corners);
            return new Vector2(Vector3.Distance(corners[0], corners[3]), Vector3.Distance(corners[0], corners[1]));
        }

        private Vector2 ProxyWorldSize(RectTransform proxy) =>
            ProxyScreenSize(proxy) * UnitsPerPixel;
        /// <summary>屏幕像素 → Stage 本地坐标（原点在 RT 中心）。</summary>
        public Vector2 ScreenToStage(Vector2 screen)
        {
            var corners = new Vector3[4];
            Surface.rectTransform.GetWorldCorners(corners);

            var min = corners[0];
            var width = corners[2].x - corners[0].x;
            var height = corners[2].y - corners[0].y;
            if (width <= 0f || height <= 0f) return Vector2.zero;

            var u = (screen.x - min.x) / width;
            var v = (screen.y - min.y) / height;

            return new Vector2(
                (u - 0.5f) * _size.x * UnitsPerPixel,
                (v - 0.5f) * _size.y * UnitsPerPixel);
        }

        /// <summary>RT 分辨率 / 相机尺寸跟着屏幕变；返回 true = 本帧可以渲染。</summary>
        private bool SyncSize(bool force)
        {
            var want = DesiredSize();
            if (!force && want == _size && Target != null) return true;

            _size = want;
            ApplySurfaceSize();
            EnsureTarget();

            Cam.orthographicSize = _size.y * 0.5f * UnitsPerPixel;
            Surface.texture = Target;
            _dirty = true;
            return true;
        }

        /// <summary>
        /// RawImage 的尺寸要跟 RT 严格 1:1，否则贴图会被拉伸、卡的位置也会跟着偏。
        /// 非全屏时以父节点中心为锚，放大 1.15 倍（悬停放大不会被裁）。
        /// </summary>
        private void ApplySurfaceSize()
        {
            var rect = Surface.rectTransform;

            if (_fullscreen)
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
                return;
            }

            var scale = _surfaceParent != null ? _surfaceParent.lossyScale.x : 1f;
            if (scale <= 0f) scale = 1f;

            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(_size.x, _size.y) / scale;   // px → UI 本地单位
        }

        private Vector2Int DesiredSize()
        {
            if (_fullscreen)
                return new Vector2Int(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));

            var size = ProxyScreenSize(_surfaceParent);
            return new Vector2Int(Mathf.Max(1, Mathf.CeilToInt(size.x * 1.15f)),
                                  Mathf.Max(1, Mathf.CeilToInt(size.y * 1.15f)));
        }

        private void EnsureTarget()
        {
            if (Target != null && Target.width == _size.x && Target.height == _size.y) return;

            if (Target != null)
            {
                Target.Release();
                Destroy(Target);
            }

            Target = new RenderTexture(_size.x, _size.y, 24, RenderTextureFormat.ARGB32)
            {
                name = name + "_RT",
                antiAliasing = 4,
            };
            Target.Create();
            Cam.targetTexture = Target;
        }

        /// <summary>量一次卡的自带高度当缩放基准（不写死 0.09，换模型也不会崩）。</summary>
        private float MeasureHeight(Transform card)
        {
            _all.Clear();
            card.GetComponentsInChildren(true, _all);

            var found = false;
            var bounds = new Bounds();
            for (int i = 0; i < _all.Count; i++)
            {
                var r = _all[i];
                if (r == null || !r.enabled) continue;
                if (!found)
                {
                    bounds = r.bounds;
                    found = true;
                }
                else bounds.Encapsulate(r.bounds);
            }
            return found ? bounds.size.y : 0f;
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform) SetLayerRecursive(child.gameObject, layer);
        }

        private static int LayerMaskFor(string layerName)
        {
            var layer = LayerMask.NameToLayer(layerName);
            if (layer >= 0) return 1 << layer;

            Debug.LogError($"[Cards] 找不到 Layer「{layerName}」（Project Settings → Tags and Layers）。" +
                           "卡牌不会被渲染。");
            return 0;
        }
    }
}

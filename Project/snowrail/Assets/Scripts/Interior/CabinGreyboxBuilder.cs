// =============================================================================
//  CabinGreyboxBuilder.cs —— 按 CabinLayout 生成灰盒场景（不开建模软件也能开始调光）
//
//  为什么用"代码生成几何"而不是手摆：
//    · 一切进版本库、可 review、可回滚（手摆的 .unity 场景 diff 几乎没法看）
//    · 尺寸和摆位全部来自 CabinLayout 这一个数据源，改了数据几何就跟着变
//    · 生成是幂等的：改完数据重新生成一次即可，不会残留旧物件
//
//  它生成什么：
//    · 车厢外壳（地板/天花/四面墙）+ 两扇窗（嵌在墙里）
//    · 沙盘台 + 桌腿
//    · 火车模型 3 节 / 煤油灯 / 钟表 / 温度计 / 天气球 / 锅炉火口
//    · 一个空物体 [MapAnchor]：2D 手绘沙盘地图的挂载点
//
//  ⚠️ 全部是 URP 自带 Cube，**没有任何模型**。这是有意的 ——
//     美术规范已定：风格来自贴图 + 描边 shader，不来自模型精度。
//     这一轮要定的是【尺寸 / 摆位 / 光源位置】，不是外形。
// =============================================================================
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Core;
using Snowrail.Intro;   // CabinMaterials：透明窗玻璃与不透明灰盒的材质工厂

namespace Snowrail.Interior
{
    [DisallowMultipleComponent]
    public class CabinGreyboxBuilder : MonoBehaviour
    {
        [Header("生成")]
        [Tooltip("运行时是否自动生成。编辑器里用菜单「Snowrail/开场/生成灰盒场景」更省事。")]
        [SerializeField] private bool _buildOnAwake = false;

        [Tooltip("每次生成前先清掉上一次生成的子物体（幂等，推荐勾上）。")]
        [SerializeField] private bool _clearBeforeBuild = true;

        [Header("外观")]
        [SerializeField] private float _emissiveBoost = 2.2f;

        [Tooltip("窗玻璃的不透明度（0=全透明，1=不透明）。0.25~0.35 之间比较像玻璃。")]
        [Range(0f, 1f)]
        [SerializeField] private float _glassAlpha = 0.30f;

        /// <summary>窗玻璃的不透明度（给别处读）。</summary>
        public float GlassAlpha => _glassAlpha;

        [Header("★ 保留手摆位置")]
        [Tooltip("勾上 = 重新生成前先记下现有物件的位置/旋转/缩放，生成后按名字还原。\n" +
                 "这样你在 Unity 里手拖过的位置、缩放过的摆件，刷新灰盒时不会归零。")]
        [SerializeField] private bool _preserveTransforms = true;

        /// <summary>生成出来的根节点。</summary>
        public GameObject Root { get; private set; }

        private readonly Dictionary<string, Material> _materialCache = new Dictionary<string, Material>();

        /// <summary>生成前抓下来的"手摆变换"快照：物件名 → 世界变换。</summary>
        private readonly Dictionary<string, (Vector3 pos, Quaternion rot, Vector3 scale)> _snapshot
            = new Dictionary<string, (Vector3, Quaternion, Vector3)>();

        private int _lastRestoredCount;

        /// <summary>上一次生成后，实际还原了多少个物件的手摆变换。</summary>
        public int LastRestoredCount => _lastRestoredCount;

        private void Awake()
        {
            if (_buildOnAwake) Build();
        }

        /// <summary>★ 生成（或重新生成）整个灰盒。可反复调用。</summary>
        public GameObject Build()
        {
            // ★ 先抓一份"现在长什么样"的快照，生成完再按名字还原 ——
            //   否则每次刷新都会把用户在 Unity 里手拖的位置/缩放抹掉（用户实测被坑过）。
            if (_preserveTransforms) CaptureTransforms();

            if (_clearBeforeBuild) Clear();

            if (Root == null)
            {
                Root = new GameObject("CabinGreybox");
                Root.transform.SetParent(transform, false);
            }

            // 分组，方便在 Hierarchy 里找
            var gStructure = NewGroup("00_结构");
            var gFurniture = NewGroup("01_家具");
            var gProps = NewGroup("02_摆件");
            var gLights = NewGroup("03_光源");
            var gEmissive = NewGroup("04_自发光");
            var gAnchors = NewGroup("05_锚点");

            var items = CabinLayout.BuildItems();

            foreach (var it in items)
            {
                switch (it.Kind)
                {
                    case CabinItemKind.Anchor:
                        BuildAnchor(it, gAnchors);
                        break;
                    case CabinItemKind.Structure:
                        BuildBox(it, gStructure);
                        break;
                    case CabinItemKind.Furniture:
                        BuildBox(it, gFurniture);
                        break;
                    case CabinItemKind.Prop:
                        BuildBox(it, gProps);
                        break;
                    case CabinItemKind.Window:
                        BuildBox(it, gStructure);
                        break;
                    case CabinItemKind.Light:
                        BuildBox(it, gLights);
                        break;
                    case CabinItemKind.Emissive:
                        BuildBox(it, gEmissive);
                        break;
                }
            }

            // ★ 按名字把手摆变换还原回去（必须在所有物件都建好之后）
            RestoreTransforms();

            Debug.Log($"[CabinGreyboxBuilder] 已生成 {items.Count} 个占位物件（车厢内腔 {CabinLayout.InteriorHeight}m 高 × " +
                      $"{CabinLayout.InteriorHalfLength * 2f}m 长）。" +
                      (_preserveTransforms
                          ? $"已还原 {_lastRestoredCount} 个物件的手摆位置（勾掉「保留手摆位置」可恢复代码默认布局）。"
                          : "布局取自 CabinLayout.cs（未保留手摆位置）。"));
            return Root;
        }

        /// <summary>
        /// 抓快照：把当前灰盒下所有物件（按名字）的世界变换记下来。
        /// 只抓非结构的？不 —— 全抓，但"还原"时同样按名字匹配，
        /// 所以结构里新增/删除的部件自然不会被错误还原。
        /// </summary>
        private void CaptureTransforms()
        {
            _snapshot.Clear();

            var existing = transform.Find("CabinGreybox");
            if (existing == null) return;

            var all = existing.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                var t = all[i];
                if (t == null || t == existing) continue;
                if (_snapshot.ContainsKey(t.name)) continue;   // 同名取第一个
                _snapshot[t.name] = (t.position, t.rotation, t.lossyScale);
            }
        }

        /// <summary>还原：按名字把快照里的世界变换写回新生成的物件。</summary>
        private void RestoreTransforms()
        {
            _lastRestoredCount = 0;
            if (_snapshot.Count == 0 || Root == null) return;

            var all = Root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                var t = all[i];
                if (t == null || t == Root.transform) continue;
                if (!_snapshot.TryGetValue(t.name, out var saved)) continue;

                t.position = saved.pos;
                t.rotation = saved.rot;
                t.localScale = saved.scale;   // 父级缩放为 1 时 lossyScale == localScale
                _lastRestoredCount++;
            }
        }

        /// <summary>清掉上一次生成的内容。</summary>
        public void Clear()
        {
            var existing = transform.Find("CabinGreybox");
            if (existing == null) return;

            if (Application.isPlaying) Destroy(existing.gameObject);
            else DestroyImmediate(existing.gameObject);

            Root = null;
        }

        private Transform NewGroup(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Root.transform, false);
            return go.transform;
        }

        /// <summary>用一个 Cube 表示一个占位盒。Unity 的 Cube 原始尺寸是 1×1×1，所以 scale 直接等于尺寸。</summary>
        private GameObject BuildBox(CabinItem it, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = $"{it.Id}_{it.DisplayName}";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(it.Box.CenterX, it.Box.CenterY, it.Box.CenterZ);
            go.transform.localScale = new Vector3(
                Mathf.Max(0.001f, it.Box.SizeX),
                Mathf.Max(0.001f, it.Box.SizeY),
                Mathf.Max(0.001f, it.Box.SizeZ));

            // ★ 窗玻璃用【透明】材质：否则从室内看不到外面，也没法观察阳光进来的效果。
            bool transparent = it.Kind == CabinItemKind.Window;
            float alpha = transparent ? _glassAlpha : 1f;
            var color = new Color(it.ColorR, it.ColorG, it.ColorB, alpha);
            var rend = go.GetComponent<Renderer>();
            if (rend != null) rend.sharedMaterial = GetMaterial(color, it.Emissive, transparent);

            return go;
        }

        /// <summary>沙盘地图锚点：一个空物体 + 一块薄板示意"2D 手绘地图要贴在这里"。</summary>
        private GameObject BuildAnchor(CabinItem it, Transform parent)
        {
            var go = new GameObject("MapAnchor");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(it.Box.X, it.Box.Y, it.Box.Z);

            // 薄板只是给人看"地图铺在哪"，真正的 2D 手绘图以后挂到这个空物体下面
            var plate = GameObject.CreatePrimitive(PrimitiveType.Quad);
            plate.name = "地图占位薄板(1.10 × 0.50 m)";
            plate.transform.SetParent(go.transform, false);
            plate.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // 平躺
            plate.transform.localPosition = new Vector3(0.55f, 0.002f, 0.25f);
            plate.transform.localScale = new Vector3(1.10f, 0.50f, 1f);

            var rend = plate.GetComponent<Renderer>();
            if (rend != null) rend.sharedMaterial = GetMaterial(new Color(0.72f, 0.66f, 0.52f), false, false);

            return go;
        }

        /// <summary>
        /// 按颜色 + 是否透明缓存材质，避免生成几百个材质实例。
        /// ★ 透明材质（窗玻璃）与不透明材质分开缓存，且由 `CabinMaterials` 统一设置
        ///   URP 的透明四项属性 + keyword + renderQueue（少一项就不透明）。
        /// </summary>
        private Material GetMaterial(Color color, bool emissive, bool transparent)
        {
            string key = $"{ColorUtility.ToHtmlStringRGB(color)}_{color.a:0.00}_{(emissive ? "E" : "L")}{(transparent ? "T" : "O")}";
            if (_materialCache.TryGetValue(key, out var cached) && cached != null) return cached;

            Material mat = transparent
                ? CabinMaterials.Transparent($"Greybox_{key}", color)
                : CabinMaterials.Opaque($"Greybox_{key}", color, emissive, _emissiveBoost);

            _materialCache[key] = mat;
            return mat;
        }

        /// <summary>给菜单/自检用：报告生成了什么（不实际创建物体）。</summary>
        public static string DescribePlan()
        {
            var items = CabinLayout.BuildItems();
            int structure = 0, furniture = 0, prop = 0, light = 0, window = 0, emissive = 0, anchor = 0;
            foreach (var it in items)
            {
                switch (it.Kind)
                {
                    case CabinItemKind.Structure: structure++; break;
                    case CabinItemKind.Furniture: furniture++; break;
                    case CabinItemKind.Prop: prop++; break;
                    case CabinItemKind.Light: light++; break;
                    case CabinItemKind.Window: window++; break;
                    case CabinItemKind.Emissive: emissive++; break;
                    case CabinItemKind.Anchor: anchor++; break;
                }
            }
            return $"将生成：结构 {structure} / 家具 {furniture} / 摆件 {prop} / 窗 {window} / " +
                   $"光源 {light} / 自发光 {emissive} / 锚点 {anchor}（共 {items.Count}）";
        }
    }
}

// =============================================================================
//  CameraMoveAside.cs —— ★【运镜期间让挡路的道具让开】
//  归属：Scripts/Intro/
//
//  用户 2026-09-23：「我们把镜头从起始位置往前推的时候，镜头会使得旁边的**瓶瓶罐罐穿模**」
//  ⇒ 那些「前景·XXX（待摆）」道具本来是**为静止构图摆的前景遮挡**（镜头贴着它们取景）；
//    镜头一动，它们就必然穿帮（实测：瓶瓶罐罐离镜头只有 **0.32m**，而 near clip = 0.3m）。
//
//  ---------------------------------------------------------------------------
//  ★ 为什么是"让开"而不是"隐藏"或"淡出"
//    · **淡出**：这些道具是不透明的灰盒材质（URP/Lit），alpha 根本不起作用；
//      要真淡出得换透明材质 + 材质实例 ⇒ 又有材质泄漏的坑。**不做。**
//    · **隐藏**：它们在 t=0（镜头刚起步时）**就在画面里**（离视线中心约 34°）⇒
//      一隐藏就是**一眼可见的跳变** ✗
//    · **让开**：不需要材质、不需要隐藏，读作「东西挪开了」；而且——
//  ★★ 关键：**每一帧都从 `进度` 重新算，不是"累计位移"**
//      ⇒ 确定性（同一进度永远同一位置）+ **可逆**（进度拖回去，道具自己回原位）。
//        所以你在编辑器里拖进度滑块预览时，看到的位置和 Play 时**完全一致**。
//
//  ★★ 位移填的是【世界方向】（X=车宽 / Y=高 / Z=车长），不是你那个父容器的局部方向！
//     原因：这些道具的父容器**绕 Y 轴转了 90°**（实测），按局部坐标填会往意想不到的方向跑。
//     本组件直接写 `transform.position`（世界），所以你填 +Y 就是真的往上。
//
//  ---------------------------------------------------------------------------
//  怎么用（三步）：
//    ① 建一个空物体 `[运镜让路]`，挂上本组件
//    ② 把要"让开"的道具拖进列表（Size 加号），每项给一个**世界位移**：
//         · 往上：`(0, 0.6, 0)`  ← 默认值，最保险
//         · 往侧面：`(±0.7, 0, 0)`
//       `起/止` 是进度区间（默认 0 → 0.25：镜头一动就开始让，走到 1/4 处让完）
//    ③ 拖 `CameraMoveDriver` 的进度滑块预览 —— 道具会跟着让开/回位
//
//  ⚠️ 它**不管车厢的墙**：墙不能让开。镜头起点在车厢外（Z=−3.792，前墙在 −3.6）那件事
//     得靠**把起点挪进墙内**解决，不要指望这个组件。
// =============================================================================
using System;
using UnityEngine;

namespace Snowrail.Intro
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/开场/运镜期间让道具让开 (CameraMoveAside)")]
    [ExecuteAlways]     // ★ 编辑模式也要生效 —— 拖进度滑块时要能看见道具让开
    public class CameraMoveAside : MonoBehaviour
    {
        [Serializable]
        public class Entry
        {
            [Tooltip("要让它让开的道具（拖物体进来）。")]
            public Transform target;

            [Tooltip("★ **世界方向**的位移（X=车宽 / Y=高 / Z=车长），不是父容器的局部方向。\n" +
                     "(0, 0.6, 0) = 往上抬 0.6 米（默认，最保险）；\n" +
                     "(0.7, 0, 0) = 往 +X 挪 0.7 米；\n" +
                     "对于**贴镜头的那些前景件**，让它**远离镜头所在那条线**即可。")]
            public Vector3 worldOffset = new Vector3(0f, 0.6f, 0f);

            [Tooltip("从运镜的哪个进度开始让（0 = 一开始就让）。")]
            [Range(0f, 1f)] public float from = 0f;

            [Tooltip("到哪个进度让完。0.25 表示走到全程 1/4 处就已经让开了。")]
            [Range(0f, 1f)] public float to = 0.25f;
        }

        [Header("要让它让开的道具")]
        [SerializeField] private Entry[] _entries = new Entry[0];

        [Header("开关")]
        [Tooltip("关掉 = 道具一律停在原位（完全不动它们）。")]
        [SerializeField] private bool _drive = true;

        // ---------------------------------------------------------------------
        //  运行态
        // ---------------------------------------------------------------------
        private CameraMoveDriver _driver;
        private Vector3[] _baseWorld;
        private Vector3[] _lastApplied;
        private bool _captured;

        public bool Drive { get => _drive; set => _drive = value; }
        public int EntryCount => _entries == null ? 0 : _entries.Length;

        /// <summary>一行摘要（面板/Inspector 用）。</summary>
        public string OneLine()
        {
            int n = EntryCount;
            if (_driver == null) return "没找到 CameraMoveDriver（场景里得有它才有「进度」可跟）";

            float moved = 0f;
            if (n > 0 && _baseWorld != null && _lastApplied != null &&
                _baseWorld.Length > 0 && _lastApplied.Length > 0)
                moved = (_lastApplied[0] - _baseWorld[0]).magnitude;

            return $"{n} 个道具 / 进度 {_driver.Progress:0.###} / 第 1 项让开 {moved:0.##} 米";
        }

        // ---------------------------------------------------------------------
        //  生命周期
        // ---------------------------------------------------------------------

        private void OnEnable()
        {
            _driver = FindObjectOfType<CameraMoveDriver>();
            Recapture();
            Apply();
        }

        private void OnValidate()
        {
            if (_driver == null) _driver = FindObjectOfType<CameraMoveDriver>();
            if (!_captured) Recapture();
            Apply();
        }

        private void Update()
        {
            if (!_captured) Recapture();
            Apply();
        }

        /// <summary>把"当前位置"记成基准（让开的起点）。道具已被挪开时别调用它，否则基准就错了。</summary>
        [ContextMenu("把当前姿态记为基准（让开的起点）")]
        public void Recapture()
        {
            int n = EntryCount;
            _baseWorld = new Vector3[n];
            _lastApplied = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                var e = _entries[i];
                _baseWorld[i] = (e != null && e.target != null) ? e.target.position : Vector3.zero;
                _lastApplied[i] = _baseWorld[i];
            }
            _captured = true;
        }

        // ---------------------------------------------------------------------
        //  求值
        // ---------------------------------------------------------------------

        private void Apply()
        {
            if (!_drive || _entries == null) return;
            if (_driver == null) return;
            if (!_captured || _baseWorld == null || _baseWorld.Length != _entries.Length) return;

            float progress = _driver.Progress;

            for (int i = 0; i < _entries.Length; i++)
            {
                var e = _entries[i];
                if (e == null || e.target == null) continue;

                // 归一化到 0~1（手算 InverseLerp，免得再给桩加成员）
                float span = e.to - e.from;
                float k = span <= 1e-4f
                    ? (progress >= e.to ? 1f : 0f)
                    : Mathf.Clamp01((progress - e.from) / span);

                // 平滑一下（起步/落定都不那么生硬）
                k = k * k * (3f - 2f * k);

                Vector3 want = _baseWorld[i] + e.worldOffset * k;

                // ★ 没变就不写 —— 否则编辑模式下每帧都把场景标脏
                if ((want - _lastApplied[i]).sqrMagnitude < 1e-8f) continue;

                e.target.position = want;
                _lastApplied[i] = want;
            }
        }
    }
}

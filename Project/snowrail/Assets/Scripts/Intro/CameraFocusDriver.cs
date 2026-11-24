// =============================================================================
//  CameraFocusDriver.cs —— ★【运镜摇焦】让景深的焦点跟着相机飞
//  归属：Scripts/Intro/
//
//  用户 2026-09-24：「再最后加一个景深，就是近处比较模糊，只有我们的视觉点比较清晰」
//    → 场景里已经建好「景深」那个物体（Volume：layer 0 / weight 1 /
//      Profile = Assets/Settings/Pof.asset，里面 Depth Of Field：
//      Mode = Bokeh / Focus 3.3 / Aperture 2.8 / Focal Length 85）
//    → 但**一个固定焦点必然一头糊**：起点离沙盘台面 3.33m、终点只有 0.90m，差 3.7 倍。
//    → 用户 2026-09-25 拍板选 C（让焦点跟着运镜走）⇒ 就是本组件。
//
//  ---------------------------------------------------------------------------
//  ★ 它挂在哪、写什么
//
//      新建空物体「[摇焦]」 ← **本组件**
//          _volume → 拖场景里那个叫「景深」的物体（它身上有 Volume 组件）
//          _target → 拖 `table_沙盘台面`
//          _move   → 留空自动找（CameraMoveDriver）
//
//      焦点 = **相机到 _target 的距离**（每帧算）
//      ⇒ 运镜飞过去焦点自己跟过去；你以后挪相机、挪桌子都不用重测。
//
//  ★ 为什么 Volume 必须 weight = 1（这条最坑）：
//      weight < 1 时 URP 会把**每个参数**从「默认值」往你填的值插值
//      （VolumeManager.OverrideData → VolumeParameter.Interp）。
//      focusDistance 的默认值是 10m ⇒ weight 0.614 时**焦点下限只能到 3.92m**，
//      根本够不到台面。本组件会当场警告。
//
//  ★ 编辑模式默认「只算不写」：因为 `Volume.profile` 会 clone 一份 Profile 实例、
//    被存进场景，之后改 Pof.asset 就不生效了（Unity 的标准行为）。
//    想边拖进度边看就勾 _driveInEditMode；或者直接 Play（Play 写的是内存副本，不弄脏资产）。
//
//  ★ 层次分工（和摇晃、运镜各写一层，互不打架）：
//      CabinShake      ← CabinShakeDriver 写它（摇晃）
//         └ Main Camera ← CameraMoveDriver 写它（运镜）
//      本组件**不碰任何 transform**，只写 Volume 里的一个数字。
// =============================================================================
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Snowrail.Intro
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/开场/运镜摇焦 (CameraFocusDriver)")]
    public class CameraFocusDriver : MonoBehaviour
    {
        // ---------------------------------------------------------------------
        //  接线
        // ---------------------------------------------------------------------
        [Header("接线")]
        [Tooltip("景深所在的 Volume（场景里那个叫「景深」的物体）。★它必须是 weight = 1。")]
        [SerializeField] private Volume _volume;

        [Tooltip("运镜驱动。留空 = 自动在场景里找。")]
        [SerializeField] private CameraMoveDriver _move;

        [Tooltip("相机。留空 = Camera.main。")]
        [SerializeField] private Camera _camera;

        // ---------------------------------------------------------------------
        //  焦点怎么算
        // ---------------------------------------------------------------------
        [Header("焦点怎么算")]
        [Tooltip("焦点目标：一般拖 table_沙盘台面。填了就每帧按「相机到这个物体的距离」算焦点 —— 运镜飞过去焦点自动跟过去，你以后挪相机、挪桌子也都不用重测。")]
        [SerializeField] private Transform _target;

        [Tooltip("偏移（米）。正数 = 焦点推到目标后面一点。")]
        [SerializeField] private float _offset = 0f;

        [Tooltip("焦点距离下限（米）。")]
        [SerializeField] private float _minFocus = 0.3f;

        [Tooltip("焦点距离上限（米）。防止接线出问题时算出一个离谱的值。")]
        [SerializeField] private float _maxFocus = 300f;

        // ---------------------------------------------------------------------
        //  点击前鼠标聚焦
        // ---------------------------------------------------------------------
        [Header("点击前鼠标聚焦")]
        [Tooltip("开场点击前，焦点跟着鼠标走；点击开始运镜后自动回到目标焦点。")]
        [SerializeField] private bool _mouseFocusBeforeStart = true;

        [Tooltip("点击开始触发器。留空 = 自动找。")]
        [SerializeField] private CameraMoveTrigger _trigger;

        [Tooltip("鼠标射线检测哪些层。")]
        [SerializeField] private LayerMask _mouseMask = ~0;

        [Tooltip("鼠标射线最远距离（米）。")]
        [SerializeField] private float _mouseMaxDistance = 30f;

        [Tooltip("鼠标焦点平滑时间（秒）。0 = 硬跟。")]
        [SerializeField] private float _mouseFocusSmooth = 0.08f;

        [Tooltip("点击前光圈。数值越小，其余深度越失焦。")]
        [SerializeField] private float _mouseAperture = 2f;

        [Tooltip("点击后光圈，回到原来的景深强度。")]
        [SerializeField] private float _targetAperture = 2.8f;

        [Header("没填目标时的备用（手填两端距离）")]
        [Tooltip("进度 0 时的焦点距离（米）。起点姿态到沙盘台面 = 3.33。")]
        [SerializeField] private float _fallbackStartFocus = 3.33f;

        [Tooltip("进度 1 时的焦点距离（米）。终点姿态到沙盘台面 = 0.90。")]
        [SerializeField] private float _fallbackEndFocus = 0.90f;

        // ---------------------------------------------------------------------
        //  开关
        // ---------------------------------------------------------------------
        [Header("开关")]
        [Tooltip("编辑模式也真推。\n⚠️ 打开后 Unity 会在场景里生成一份 Volume Profile 副本，之后改 Pof.asset 就不再生效（这是 Volume.profile 的标准行为）。\n默认关：编辑模式只算不写 —— 数字看 Console / 焦点圈看 Scene 视图。")]
        [SerializeField] private bool _driveInEditMode;

        [Tooltip("自动把 Depth Of Field 的 Mode 设成 Bokeh、并把 focusDistance 打上勾。不设的话你填的数字完全不生效（Mode = Off 时 URP 连深度通道都不会开）。")]
        [SerializeField] private bool _ensureMode = true;

        [Tooltip("Play 开始时在 Console 报一次「起 → 落」的焦点范围。")]
        [SerializeField] private bool _logOnStart = true;

        // ---------------------------------------------------------------------
        //  运行态
        // ---------------------------------------------------------------------
        private bool _autoPickedVolume;
        private bool _warnedNoVolume, _warnedNoDof, _warnedWeight, _warnedModeOff;
        private float _smoothedMouseFocus;
        private bool _hasSmoothedMouseFocus;

        // ---------------------------------------------------------------------
        //  读数（只读；日志与以后的工具都读这几个）
        // ---------------------------------------------------------------------
        /// <summary>这一帧推到 Volume 上的焦点距离（米）。</summary>
        public float CurrentFocus { get; private set; }

        /// <summary>相机到 _target 的实测距离（米）；没填目标时是 -1。</summary>
        public float CameraToTarget { get; private set; }

        /// <summary>当前运镜进度（0~1）。</summary>
        public float Progress => _move != null ? _move.Progress : 0f;

        /// <summary>一行摘要。</summary>
        public string OneLine()
        {
            string src = _target != null
                ? $"目标 {_target.name}（相机到它 {CameraToTarget:0.##}m）"
                : $"备用两端距离 {_fallbackStartFocus:0.##}→{_fallbackEndFocus:0.##}m";
            string vol = _volume != null ? $"Volume「{_volume.gameObject.name}」weight {_volume.weight:0.###}" : "Volume 没接线";
            return $"摇焦：焦点 {CurrentFocus:0.##}m ｜ {src} ｜ 进度 {Progress:0.###} ｜ {vol}";
        }

        /// <summary>起 / 落两个姿态下的焦点距离（给日志和自检看）。</summary>
        public string DescribeRange()
        {
            var cam = Cam;
            if (cam == null || _move == null) return "（相机或运镜驱动还没接线，算不出起落范围）";
            if (_target != null)
            {
                float d0 = Vector3.Distance(_move.StartWorld, _target.position);
                float d1 = Vector3.Distance(_move.EndWorld, _target.position);
                return $"起（进度 0）焦点 {d0:0.##}m → 落（进度 1）焦点 {d1:0.##}m，目标 = {_target.name}";
            }
            return $"起（进度 0）焦点 {_fallbackStartFocus:0.##}m → 落（进度 1）焦点 {_fallbackEndFocus:0.##}m（备用两端距离）";
        }

        // ---------------------------------------------------------------------
        //  生命周期
        // ---------------------------------------------------------------------
        private Camera Cam
        {
            get
            {
                if (_camera == null) _camera = Camera.main;
                return _camera;
            }
        }

        /// <summary>编辑模式下要不要真写进 Volume（见顶部说明）。</summary>
        private bool ShouldPush => Application.isPlaying || _driveInEditMode;

        private void Reset() { Resolve(); Compute(); }

        private void OnEnable()
        {
            Resolve();
            Compute();
            if (ShouldPush) Push();
        }

        private void OnValidate()
        {
            if (!isActiveAndEnabled) return;
            Resolve();
            Compute();
            if (ShouldPush) Push();
        }

        private void Start()
        {
            if (!Application.isPlaying) return;
            Compute();
            if (_logOnStart) Debug.Log($"[摇焦] {DescribeRange()}");
        }

        /// <summary>
        /// ★ 用 LateUpdate：运镜在 Update 里把相机挪完，焦点再按**最终的相机位置**算。
        ///   两边错开一帧的话，飞到最后那一帧焦点会差一点。
        /// </summary>
        private void LateUpdate()
        {
            Compute();
            if (ShouldPush) Push();
        }

        // ---------------------------------------------------------------------
        //  算 & 推
        // ---------------------------------------------------------------------
        private void Resolve()
        {
            if (_camera == null) _camera = Camera.main;
            if (_move == null) _move = FindObjectOfType<CameraMoveDriver>();
            if (_trigger == null) _trigger = FindObjectOfType<CameraMoveTrigger>();
            if (_volume == null) _volume = FindVolumeWithDepthOfField();
        }

        /// <summary>没接线时退而求其次：找一个 Profile 里带 Depth Of Field 的 Volume（并向用户报明是哪个）。</summary>
        private Volume FindVolumeWithDepthOfField()
        {
            float best = -1f;
            Volume picked = null;
            foreach (var v in FindObjectsOfType<Volume>())
            {
                if (v == null || v.sharedProfile == null) continue;
                if (!v.sharedProfile.Has<DepthOfField>()) continue;
                if (v.weight > best) { best = v.weight; picked = v; }
            }
            if (picked != null && !_autoPickedVolume)
            {
                _autoPickedVolume = true;
                Debug.Log($"[摇焦] _volume 留空 ⇒ 自动选中了「{picked.gameObject.name}」（Profile 里有 Depth Of Field，weight {picked.weight:0.###}）。想指定别的就自己拖一个进去。");
            }
            return picked;
        }

        private void Compute()
        {
            var cam = Cam;
            float raw;

            if (MouseFocusActive && cam != null)
            {
                CameraToTarget = _target != null
                    ? Vector3.Distance(cam.transform.position, _target.position)
                    : -1f;
                raw = MouseFocusDepth(cam) + _offset;

                if (!_hasSmoothedMouseFocus)
                {
                    _smoothedMouseFocus = raw;
                    _hasSmoothedMouseFocus = true;
                }
                else if (_mouseFocusSmooth > 0.0001f)
                {
                    float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / _mouseFocusSmooth);
                    _smoothedMouseFocus = Mathf.Lerp(_smoothedMouseFocus, raw, k);
                }
                else
                {
                    _smoothedMouseFocus = raw;
                }

                raw = _smoothedMouseFocus;
            }
            else
            {
                _hasSmoothedMouseFocus = false;

                if (_target != null && cam != null)
                {
                    CameraToTarget = Vector3.Distance(cam.transform.position, _target.position);
                    raw = CameraToTarget + _offset;
                }
                else
                {
                    CameraToTarget = -1f;
                    // 没填目标时退回「两端手填距离」，用和运镜**同一个缓动**插值
                    float u = CameraMoveProfile.Ease(Progress, _move != null ? _move.EasePower : CameraMoveProfile.DefaultEasePower);
                    raw = Mathf.Lerp(_fallbackStartFocus, _fallbackEndFocus, u) + _offset;
                }
            }

            CurrentFocus = Mathf.Clamp(raw, _minFocus, _maxFocus);
        }

        private bool MouseFocusActive =>
            _mouseFocusBeforeStart && Application.isPlaying &&
            _trigger != null && !_trigger.HasFired;

        private float MouseFocusDepth(Camera cam)
        {
            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit, _mouseMaxDistance, _mouseMask,
                    QueryTriggerInteraction.Ignore))
            {
                // URP 的 focusDistance 是沿相机前方的深度，不是射线长度。
                float depth = Vector3.Dot(hit.point - cam.transform.position, cam.transform.forward);
                if (depth > 0.01f) return depth;
            }

            if (_target != null)
                return Vector3.Distance(cam.transform.position, _target.position);

            return _fallbackStartFocus;
        }

        private void Push()
        {
            if (_volume == null)
            {
                WarnOnce(ref _warnedNoVolume, "[摇焦] 没接线 Volume，也没在场景里找到带 Depth Of Field 的 Volume ⇒ 摇焦不生效。把场景里那个「景深」物体拖到 _volume 上。");
                return;
            }
            if (_volume.weight < 0.999f)
            {
                WarnOnce(ref _warnedWeight, $"[摇焦] 这个 Volume 的 weight = {_volume.weight:0.###}（< 1）⇒ URP 会把 focusDistance 从默认 10m 往你写的值插值，近处根本调不到（下限 3.92m）。请把 weight 改成 1。");
            }

            var profile = _volume.profile;      // ★ 这一句会 clone（运行期无所谓；见顶部说明）
            if (profile == null) return;

            DepthOfField dof;
            if (!profile.TryGet(out dof) || dof == null)
            {
                WarnOnce(ref _warnedNoDof, "[摇焦] 这个 Volume 的 Profile 里没有 Depth Of Field 覆盖 ⇒ 摇焦不生效。在 Profile 面板里 Add Override → Post-processing → Depth Of Field。");
                return;
            }

            if (_ensureMode)
            {
                dof.active = true;
                dof.mode.overrideState = true;
                dof.mode.value = DepthOfFieldMode.Bokeh;
            }
            else if (dof.mode.value == DepthOfFieldMode.Off)
            {
                WarnOnce(ref _warnedModeOff, "[摇焦] Depth Of Field 的 Mode = Off ⇒ 写了也不生效（URP 连深度通道都不会开）。勾上 _ensureMode，或自己把 Mode 改成 Bokeh。");
            }

            dof.focusDistance.overrideState = true;
            dof.focusDistance.value = CurrentFocus;
            dof.aperture.overrideState = true;
            dof.aperture.value = MouseFocusActive ? _mouseAperture : _targetAperture;
        }

        private void WarnOnce(ref bool flag, string msg)
        {
            if (flag) return;
            flag = true;
            Debug.LogWarning(msg);
        }

        // ---------------------------------------------------------------------
        //  右键菜单（不用进 Play 也能查）
        // ---------------------------------------------------------------------
#if UNITY_EDITOR
        [ContextMenu("打印当前读数")]
        private void PrintReadoutNow()
        {
            Resolve();
            Compute();
            Debug.Log($"[摇焦] {OneLine()}");
            Debug.Log($"[摇焦] {DescribeRange()}");
        }
#endif

        [ContextMenu("按当前进度推一次到 Volume")]
        private void PushOnceNow()
        {
            Resolve();
            Compute();
            Push();
            Debug.Log($"[摇焦] 已推一次：{OneLine()}（⚠️ 编辑模式下这一下会让场景里留下 Profile 副本，之后改 Pof.asset 不再生效）");
        }

        // ---------------------------------------------------------------------
        //  Scene 视图：绿圈 = 焦点落点，橙线 = 相机到你选的目标
        // ---------------------------------------------------------------------
        private void OnDrawGizmosSelected()
        {
            var cam = Cam;
            if (cam == null) return;
            Compute();

            Vector3 from = cam.transform.position;
            Vector3 at = from + cam.transform.forward * CurrentFocus;

            Gizmos.color = new Color(0.35f, 1f, 0.55f, 0.9f);
            Gizmos.DrawLine(from, at);
            Gizmos.DrawWireSphere(at, Mathf.Max(0.03f, CurrentFocus * 0.04f));

            if (_target != null)
            {
                Gizmos.color = new Color(1f, 0.75f, 0.2f, 0.9f);
                Gizmos.DrawLine(from, _target.position);
            }
        }
    }
}

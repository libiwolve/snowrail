// =============================================================================
//  ClockHandDriver.cs —— ★【桌面三件套 · ① 钟表】指针跟着游戏时间走
//  归属：Scripts/Interior/
//
//  数据流（单向，只读 —— 架构四原则里的"单一数据源 + 读自由"）：
//
//      GameManager.AdvanceOneMinute()          ← 时间的唯一写入者（已有，不用改）
//              │  每游戏分钟（1 现实秒 = 1 游戏分钟）
//              ├─ 写 State.World.HourOfDay
//              └─ GameEvents.RaiseTimeAdvanced(day, hour)
//                        │
//                        ▼
//                  本组件（表现层）
//                    hour → DeskInstrumentMath.HourHandAngle / MinuteHandAngle
//                         → 时针 / 分针 的 localRotation
//
//  ⚠️ 本组件【不写】任何状态、也不推进时间。想让表走得快/慢 → 改 GameManager 的时间口径，
//     不要改这里。算角度的是 DeskInstrumentMath（纯逻辑，有断言钉着）。
//
//  ---------------------------------------------------------------------------
//  ★ 挂法（三步，做完就能在编辑器里拖滑块看指针转）
//    1) 在钟表物体下建两个**空物体** `hour_hand` / `minute_hand`，**原点放在指针的转轴**上
//       （指针网格自己偏移出去），分别拖进「时针」「分针」两个字段；
//    2) 「旋转轴」= 表盘朝哪边：表盘贴墙朝相机 → Z；平放在桌上朝上 → Y；
//    3) 若指针模型的 12 点方向不是物体的局部 +Y，填「12 点偏移角」补正（转多少度自己试）。
//    验证：勾着「手动预览」，在 Inspector 里拖「手动小时」滑块 —— 指针应当连续转，
//          拖到 8:30 时时针应停在 8 和 9 正中间（= 255°，不是正对 8）。
//  ---------------------------------------------------------------------------
using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Interior
{
    [DisallowMultipleComponent]
    // ★ 与 TimeLightingDriver 同理：不加 ExecuteAlways，MonoBehaviour 只在 Play 里跑，
    //   编辑器里拖时间滑块指针不会动（"改了没反应"的经典来源）。
    [ExecuteAlways]
    public class ClockHandDriver : MonoBehaviour
    {
        public enum HandAxis { X = 0, Y = 1, Z = 2 }

        [Header("指针（★ 原点必须在转轴上）")]
        [SerializeField] private Transform _hourHand;
        [SerializeField] private Transform _minuteHand;

        [Header("表盘朝向")]
        [Tooltip("指针绕哪根**局部轴**转：表盘朝相机（贴墙）= Z；平放朝上 = Y。")]
        [SerializeField] private HandAxis _faceAxis = HandAxis.Z;

        [Tooltip("−1 = 反向转（模型建反 / 从背面看表盘时用）。")]
        [SerializeField] private float _clockwise = 1f;

        [Tooltip("时针的 12 点偏移角（度）：指针模型的 12 点方向不是局部 +Y 时补正。")]
        [SerializeField] private float _hourOffsetDeg = 0f;

        [Tooltip("分针的 12 点偏移角（度）。")]
        [SerializeField] private float _minuteOffsetDeg = 0f;

        [Header("分针走法")]
        [Tooltip("勾上 = 连续爬（电动表）；不勾 = 每满一分钟跳一格（机械表）。")]
        [SerializeField] private bool _smoothMinute = true;

        [Header("手动预览（不接游戏时钟，直接看某个时刻）")]
        [Tooltip("勾上后时间由「手动时刻」决定，忽略游戏时钟 —— 调试时用它在一天里来回拖。")]
        [SerializeField] private bool _useManualHour = true;

        [Range(0f, 24f)]
        [SerializeField] private float _manualHour = 8f;

        [Tooltip("不勾手动、且游戏时钟还没起来（GameManager 为空）时的兜底时刻。")]
        [Range(0f, 24f)]
        [SerializeField] private float _fallbackHour = 8f;

        private Quaternion _hourBase = Quaternion.identity;
        private Quaternion _minuteBase = Quaternion.identity;
        private bool _basesCaptured;
        private float _hour;

        // ---------------------------------------------------------------------
        //  给面板 / 别的脚本看的只读读数
        // ---------------------------------------------------------------------

        /// <summary>当前生效的时刻（手动模式返回手动值）。</summary>
        public float CurrentHour => _useManualHour ? _manualHour : _hour;

        /// <summary>"08:30" 这样的读数，方便面板显示 / 排查。</summary>
        public string Readout
        {
            get
            {
                float h = DeskInstrumentMath.Wrap24(CurrentHour);
                int hh = (int)h;
                int mm = (int)((h - hh) * 60f);
                return hh.ToString("00") + ":" + mm.ToString("00");
            }
        }

        public bool UsingManual => _useManualHour;

        // ---------------------------------------------------------------------
        //  事件接线（事件驱动，不轮询）
        // ---------------------------------------------------------------------

        private void OnEnable()
        {
            CaptureBases();
            _hour = ReadGameHour();
            Apply();

            // ★ 只在 Play 里订阅：编辑模式下 GameManager 不存在，订阅了也没人来叫。
            if (Application.isPlaying)
            {
                GameEvents.TimeAdvanced += OnTimeAdvanced;
                GameEvents.WorldChanged += OnWorldChanged;
            }
        }

        private void OnDisable()
        {
            GameEvents.TimeAdvanced -= OnTimeAdvanced;
            GameEvents.WorldChanged -= OnWorldChanged;
        }

        private void OnTimeAdvanced(int day, float hour)
        {
            _hour = hour;
            if (!_useManualHour) Apply();
        }

        private void OnWorldChanged(WorldState world)
        {
            if (world == null) return;
            _hour = world.HourOfDay;
            if (!_useManualHour) Apply();
        }

#if UNITY_EDITOR
        // 编辑器里改字段立刻重算（不用进 Play）—— 纯预览便利，不影响运行期逻辑。
        private void OnValidate()
        {
            if (!isActiveAndEnabled) return;
            if (Application.isPlaying) return;
            CaptureBases();
            Apply();
        }
#endif

        // ---------------------------------------------------------------------
        //  手动预览 / 交还游戏时钟（面板按钮走这两个）
        // ---------------------------------------------------------------------

        /// <summary>切成手动模式并跳到某个时刻。</summary>
        public void SetManualHour(float hour)
        {
            _useManualHour = true;
            _manualHour = DeskInstrumentMath.Wrap24(hour);
            Apply();
        }

        /// <summary>切回自动（跟随游戏时钟）。</summary>
        public void UseGameClock()
        {
            _useManualHour = false;
            _hour = ReadGameHour();
            Apply();
        }

        // ---------------------------------------------------------------------
        //  实现
        // ---------------------------------------------------------------------

        private float ReadGameHour()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.World == null) return _fallbackHour;
            return gm.State.World.HourOfDay;
        }

        /// <summary>记住"没被驱动时"的旋转（指针模型的默认朝向），驱动时在它基础上叠加。</summary>
        private void CaptureBases()
        {
            if (_basesCaptured) return;
            if (_hourHand != null) _hourBase = _hourHand.localRotation;
            if (_minuteHand != null) _minuteBase = _minuteHand.localRotation;
            _basesCaptured = true;
        }

        private void Apply()
        {
            float h = DeskInstrumentMath.Wrap24(CurrentHour);

            if (_hourHand != null)
            {
                float angle = DeskInstrumentMath.AngleWithOffset(
                    DeskInstrumentMath.HourHandAngle(h), _hourOffsetDeg);
                _hourHand.localRotation = _hourBase * Quaternion.Euler(EulerFor(angle));
            }

            if (_minuteHand != null)
            {
                float angle = DeskInstrumentMath.AngleWithOffset(
                    DeskInstrumentMath.MinuteHandAngle(h, _smoothMinute), _minuteOffsetDeg);
                _minuteHand.localRotation = _minuteBase * Quaternion.Euler(EulerFor(angle));
            }
        }

        /// <summary>把角度放到选定的那根局部轴上（其余两根为 0）。</summary>
        private Vector3 EulerFor(float angleDeg)
        {
            float a = _clockwise < 0f ? -angleDeg : angleDeg;
            switch (_faceAxis)
            {
                case HandAxis.X: return new Vector3(a, 0f, 0f);
                case HandAxis.Y: return new Vector3(0f, a, 0f);
                default: return new Vector3(0f, 0f, a);
            }
        }

        /// <summary>由构造场景的脚本调用，接好指针引用（也可在 Inspector 里手动拖）。</summary>
        public void BindHands(Transform hourHand, Transform minuteHand)
        {
            _hourHand = hourHand;
            _minuteHand = minuteHand;
            _basesCaptured = false;
            CaptureBases();
            Apply();
        }
    }
}

// =============================================================================
//  ThermometerDriver.cs —— ★【桌面三件套 · ② 温度计】水银柱跟着 GameState 的温度走
//  归属：Scripts/Interior/
//
//  数据流（单向，只读）：
//
//      GameManager（温度的唯一写入者）
//              │  State.World.OutsideTemperature  ← 车外温度（开局 −30℃）
//              ├─ GameEvents.RaiseWorldChanged(world)
//              └─ GameEvents.RaiseTimeAdvanced(day, hour)
//                        │
//                        ▼
//                  本组件（表现层）
//                    temp → DeskInstrumentMath.ColumnLength(...)
//                         → 水银柱的 localScale（★ 沿柱子的生长轴，原点必须在柱子**最下端**）
//
//  ⚠️ 本组件【不写】任何状态。要改量程 → 改下面的「最低/最高温度」，不要改 GameState。
//
//  ---------------------------------------------------------------------------
//  ★ 挂法
//    1) 把温度计的"水银柱"做成**单独的物体**（或让模型里那根柱子单独成一个子物体），
//       **原点放在柱子最下端**（这样缩放才会从下端往上长，而不是从中间往两头长）；
//    2) 拖进「水银柱」字段；「生长轴」选柱子朝上的那根轴（竖着 = Y）；
//    3) 填量程：「最低温度 −60」「最高温度 20」；再填两端的**缩放值**
//       （0.04 ~ 1.0 ⇒ 柱子在最低温时只有满长的 4%，最高温时满长）。
//       模型柱子网格的真实长度 × 这个缩放 = 屏幕上的柱长，例：网格长 0.10 m ⇒ 0.04 缩放 = 4 mm。
//    验证：勾「手动预览」，拖「手动温度」滑块 —— 柱子应从短到长连续变；
//          填 −30 时柱长应是量程的 37.5%（−60~20 的量程），不是一半、也不是满格。
//  ---------------------------------------------------------------------------
using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Interior
{
    [DisallowMultipleComponent]
    [ExecuteAlways]
    public class ThermometerDriver : MonoBehaviour
    {
        public enum ColumnAxis { X = 0, Y = 1, Z = 2 }

        [Header("水银柱（★ 原点必须在柱子最下端）")]
        [SerializeField] private Transform _column;

        [Tooltip("柱子朝上的那根**局部轴**：竖着的温度计 = Y。")]
        [SerializeField] private ColumnAxis _columnAxis = ColumnAxis.Y;

        [Header("量程（℃）")]
        [SerializeField] private float _minTempC = -60f;
        [SerializeField] private float _maxTempC = 20f;

        [Header("两端缩放（模型柱子网格的长度 = 1.0）")]
        [Tooltip("最低温时的缩放。★ 别填 0：填 0 时最低温柱子会彻底消失、看着像坏了；留 0.03~0.05。")]
        [SerializeField] private float _scaleAtMinTemp = 0.04f;

        [Tooltip("最高温时的缩放（1.0 = 满长）。")]
        [SerializeField] private float _scaleAtMaxTemp = 1f;

        [Header("可选：柱子上色（冷蓝 ↔ 暖红）")]
        [Tooltip("留空 = 不上色。填了之后**只在 Play 里**改颜色（运行时材质实例，工程里的材质球不会被改）。")]
        [SerializeField] private Renderer _columnRenderer;
        [SerializeField] private bool _tintByTemperature = true;
        [SerializeField] private Color _coldColor = new Color(0.45f, 0.62f, 0.95f, 1f);
        [SerializeField] private Color _warmColor = new Color(0.95f, 0.35f, 0.30f, 1f);

        [Header("手动预览（不接 GameState，直接看某个温度）")]
        [SerializeField] private bool _manualTemperature = true;
        [SerializeField] private float _manualTemperatureC = -30f;
        [Tooltip("不勾手动、且游戏状态还没起来时的兜底温度。")]
        [SerializeField] private float _fallbackTemperatureC = -30f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private Color _baseColor = Color.white;
        private bool _baseColorCached;
        private float _temperatureC;

        // ---------------------------------------------------------------------
        //  只读读数（面板 / 排查用）
        // ---------------------------------------------------------------------

        public float CurrentTemperatureC => _manualTemperature ? _manualTemperatureC : _temperatureC;

        /// <summary>当前填充比例（0 = 最低温，1 = 最高温）。</summary>
        public float FillFraction =>
            DeskInstrumentMath.ColumnFraction(CurrentTemperatureC, _minTempC, _maxTempC);

        // ---------------------------------------------------------------------
        //  事件接线
        // ---------------------------------------------------------------------

        private void OnEnable()
        {
            CacheBaseColor();
            _temperatureC = ReadGameTemperature();
            Apply();

            if (Application.isPlaying)
            {
                GameEvents.WorldChanged += OnWorldChanged;
                GameEvents.TimeAdvanced += OnTimeAdvanced;
            }
        }

        private void OnDisable()
        {
            GameEvents.WorldChanged -= OnWorldChanged;
            GameEvents.TimeAdvanced -= OnTimeAdvanced;
        }

        private void OnWorldChanged(WorldState world)
        {
            if (world == null) return;
            _temperatureC = world.OutsideTemperature;
            if (!_manualTemperature) Apply();
        }

        private void OnTimeAdvanced(int day, float hour)
        {
            // 温度可能按小时/按天变化 ⇒ 顺手重读一次（不轮询，仍是事件驱动）。
            _temperatureC = ReadGameTemperature();
            if (!_manualTemperature) Apply();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (!isActiveAndEnabled) return;
            if (Application.isPlaying) return;
            Apply();
        }
#endif

        // ---------------------------------------------------------------------
        //  手动预览 / 交还游戏状态
        // ---------------------------------------------------------------------

        public void SetManualTemperature(float celsius)
        {
            _manualTemperature = true;
            _manualTemperatureC = celsius;
            Apply();
        }

        public void UseGameTemperature()
        {
            _manualTemperature = false;
            _temperatureC = ReadGameTemperature();
            Apply();
        }

        // ---------------------------------------------------------------------
        //  实现
        // ---------------------------------------------------------------------

        private float ReadGameTemperature()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.World == null) return _fallbackTemperatureC;
            return gm.State.World.OutsideTemperature;
        }

        private void CacheBaseColor()
        {
            if (_baseColorCached || _columnRenderer == null) return;
            var mat = _columnRenderer.sharedMaterial;
            if (mat != null && mat.HasProperty(BaseColorId)) _baseColor = mat.GetColor(BaseColorId);
            _baseColorCached = true;
        }

        private void Apply()
        {
            float temp = CurrentTemperatureC;
            float fill = DeskInstrumentMath.ColumnFraction(temp, _minTempC, _maxTempC);

            if (_column != null)
            {
                float len = DeskInstrumentMath.ColumnLength(
                    temp, _minTempC, _maxTempC, _scaleAtMinTemp, _scaleAtMaxTemp);

                Vector3 s = _column.localScale;
                switch (_columnAxis)
                {
                    case ColumnAxis.X: s.x = len; break;
                    case ColumnAxis.Z: s.z = len; break;
                    default: s.y = len; break;
                }
                _column.localScale = s;
            }

            // 颜色只在 Play 里写：accessing renderer.material 会当场生成一个运行时实例，
            // 在编辑模式下写它会把场景弄脏（这也是 FlameFlicker 的老规矩）。
            if (Application.isPlaying && _tintByTemperature && _columnRenderer != null)
            {
                CacheBaseColor();
                var mat = _columnRenderer.material;
                if (mat != null)
                {
                    // ★ 不用 Color.Lerp：自检的 Unity 桩里没有它（真 Unity 有，但编不过就白搭），
                    //   而且逐通道插值本来就更直白 —— 用的是我们自己那份纯数学。
                    float r = DeskInstrumentMath.Lerp(_coldColor.r, _warmColor.r, fill);
                    float g = DeskInstrumentMath.Lerp(_coldColor.g, _warmColor.g, fill);
                    float b = DeskInstrumentMath.Lerp(_coldColor.b, _warmColor.b, fill);
                    // 与基准色相乘：既保留模型本来的明度，又能看出冷暖
                    mat.SetColor(BaseColorId, new Color(r * _baseColor.r, g * _baseColor.g,
                                                        b * _baseColor.b, _baseColor.a));
                }
            }
        }

        /// <summary>由构造场景的脚本调用，接好柱子引用。</summary>
        public void BindColumn(Transform column, Renderer columnRenderer = null)
        {
            _column = column;
            _columnRenderer = columnRenderer;
            _baseColorCached = false;
            CacheBaseColor();
            Apply();
        }
    }
}

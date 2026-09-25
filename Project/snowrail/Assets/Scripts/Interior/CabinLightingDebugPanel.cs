// =============================================================================
//  CabinLightingDebugPanel.cs —— 屏幕上那个「拖一下就能看光变」的滑块
//
//  为什么要有它：
//    你要的是"能调一调数值看一看效果"。时序上光的变化如果不是亲眼拖出来的，
//    就只是我一厢情愿的猜测。这个面板让**时间**变成一个可以来回拖的量，
//    于是"夜里到底有多暗""黄昏该多暖"变成你能当场判断的事。
//
//  它长什么样（左上角，用 OnGUI 画，不需要搭 Canvas，零场景依赖）：
//    [X] 手动  [ ] 跟随游戏时钟
//    时间  08:00  ●———————————————————————  (0~24)
//    [黎明5] [清晨7] [正午12] [日落17] [黄昏19] [入夜21] [深夜23]
//    日照 0.35 灯 0.38 环境 0.34
//
//  ⚠️ 它只调表现，不写任何游戏状态。点"跟随游戏时钟"就交还给 GameManager。
// =============================================================================
using UnityEngine;
using Snowrail.Core;
using Snowrail.Intro;            // LightingProfile / LightingState（光照曲线）

namespace Snowrail.Interior
{
    [DisallowMultipleComponent]
    // ★ 必须 ExecuteAlways：否则只在 Play 模式才画面板，编辑器里拖不到滑块。
    [ExecuteAlways]
    public class CabinLightingDebugPanel : MonoBehaviour
    {
        [Header("引用")]
        [SerializeField] private TimeLightingDriver _driver;

        [Header("面板")]
        [SerializeField] private bool _visible = true;
        [SerializeField] private KeyCode _toggleKey = KeyCode.F1;

        [Tooltip("面板位置（屏幕像素，左上角原点）")]
        [SerializeField] private Vector2 _origin = new Vector2(12f, 12f);
        [SerializeField] private float _width = 360f;

        /// <summary>常用时刻的快捷跳转（时刻, 按钮字）。</summary>
        private static readonly (float hour, string label)[] Presets =
        {
            (5f, "黎明5"), (7f, "清晨7"), (12f, "正午12"), (15f, "午后15"),
            (17f, "日落17"), (19f, "黄昏19"), (21f, "入夜21"), (23f, "深夜23"),
        };

        private void Awake()
        {
            if (_driver == null) _driver = FindObjectOfType<TimeLightingDriver>();
        }

        private void Update()
        {
            if (Input.GetKeyDown(_toggleKey)) _visible = !_visible;
        }

        private void OnGUI()
        {
            if (!_visible) return;
            if (_driver == null)
            {
                GUI.Label(new Rect(_origin.x, _origin.y, _width, 22f),
                    $"时间光照面板：没找到 TimeLightingDriver（按 {_toggleKey} 隐藏）");
                return;
            }

            var box = new Rect(_origin.x, _origin.y, _width, 0f);
            GUILayout.BeginArea(new Rect(box.x, box.y, box.width, 260f), GUI.skin.box);

            GUILayout.Label("开场列车长室 · 时间 → 光照");
            GUILayout.Label($"按 {_toggleKey} 隐藏/显示面板");

            // ---- 模式 ----
            GUILayout.BeginHorizontal();
            bool manualNow = GUILayout.Toggle(_driver.ManualMode, " 手动预览（拖动看效果）", GUILayout.Width(190f));
            if (manualNow != _driver.ManualMode)
            {
                if (manualNow) _driver.SetManualHour(_driver.ManualHour);
                else _driver.UseGameClock();
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            // ---- 时间滑块 ----
            float hour = _driver.ManualMode ? _driver.ManualHour : _driver.CurrentHour;
            GUILayout.BeginHorizontal();
            GUILayout.Label($"时间 {LightingProfile.FormatClock(hour)}", GUILayout.Width(90f));
            float newHour = GUILayout.HorizontalSlider(hour, 0f, 24f);
            GUILayout.EndHorizontal();

            if (Mathf.Abs(newHour - hour) > 1e-4f)
            {
                // 拖滑块 → 进入手动模式并立刻应用（不用进 Play 也能在编辑器里拖）
                _driver.SetManualHour(newHour);
            }

            // ---- 预设时刻 ----
            GUILayout.BeginHorizontal();
            int perRow = 4;
            for (int i = 0; i < Presets.Length; i++)
            {
                if (i > 0 && i % perRow == 0)
                {
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                }
                if (GUILayout.Button(Presets[i].label, GUILayout.Width(80f)))
                {
                    _driver.SetManualHour(Presets[i].hour);
                }
            }
            GUILayout.EndHorizontal();

            // ---- 读数 ----
            var st = _driver.CurrentState;
            GUILayout.Label($"时段「{st.Label}」   日照 {st.SunIntensity:0.00} {st.SunColor.ToHex()}   " +
                            $"灯 {st.LampIntensity:0.00} {st.LampColor.ToHex()}");
            GUILayout.Label($"环境光 {st.AmbientIntensity:0.00} {st.AmbientColor.ToHex()}   " +
                            $"光位：从{(st.SunDirX < 0f ? "左" : "右")}{(st.SunDirZ > 0f ? "后" : "前")}上方来");

            GUILayout.Label("想改一天的光？改 LightingProfile.Keyframes，不要改场景。");
            GUILayout.EndArea();
        }
    }
}

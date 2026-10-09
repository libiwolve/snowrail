// =============================================================================
//  WeatherDebugPanel.cs（Editor）—— ★【Play 里切天气】
//  菜单：Snowrail / 开场 / 天气调试面板（Play 里切天气）
//
//  用户 2026-10-06 原话：「我想在play模式下也可以调天气」
//
//  ★ 这个面板只做一件事：调 `GameManager.SetWeather(档位)`。
//    天气的「唯一写者」永远是 GameManager —— 它改 State 并广播 WeatherChanged，
//    于是天气球（WeatherBallDriver：晶体升落 / 发光色 / 球内粒子的速率与下落速度）
//    自己就跟着变，**不需要面板挨个去通知**。
//
//  ★ 为什么按钮只在 Play 里亮：编辑模式没有 GameManager（它是 Play 时自动引导出来的单例）。
//    编辑模式下想试效果，请去 `weather_ball_天气球` 的 WeatherBallDriver 上
//    勾「手动天气」+ 选档位，或用它的手动时刻滑杆。
//
//  ★ 2026-10-06 修正（用户原话）：「我只想管玻璃球那个天气系统……你咋把所有的 particle
//    都要挂驱动啊，这不是多此一举么」⇒ 本面板**不再**提供"给粒子挂天气驱动"的功能，
//    球内粒子的响应全部收在 WeatherBallDriver 自己身上（第 ③ 节那两张 8 格表）。
// =============================================================================
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Snowrail.Core;               // GameManager / WeatherType
using Snowrail.Interior;           // WeatherBallDriver

namespace Snowrail.EditorTools
{
    /// <summary>菜单入口 + 切天气。逻辑只有一份，面板按钮也调它。</summary>
    public static class WeatherDebugMenu
    {
        /// <summary>8 档天气的名字，按 WeatherType 的顺序。</summary>
        public static readonly string[] Names =
        {
            "晴朗", "小雪（开局）", "暴雪", "暴风雪", "冰雹", "冰雾", "极光夜", "月光夜"
        };

        /// <summary>当前天气（不在 Play / 没有 GameManager 时返回 null）。</summary>
        public static WeatherType? Current()
        {
            if (!Application.isPlaying) return null;
            var gm = GameManager.Instance;
            if (gm == null || gm.State == null) return null;
            return gm.State.World.Weather;
        }

        /// <summary>切天气 —— 走 GameManager，唯一写者。</summary>
        public static void SetWeather(WeatherType w)
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("切天气只在 Play 里生效：编辑模式下没有 GameManager。" +
                                 "想在编辑模式试效果，就去天气球的 WeatherBallDriver 上勾「手动天气」。");
                return;
            }

            var gm = GameManager.Instance;
            if (gm == null)
            {
                Debug.LogWarning("找不到 GameManager（它应该在 Play 时自动引导出来）。");
                return;
            }

            gm.SetWeather(w);
            Debug.Log("天气 → " + w + "。订阅了 WeatherChanged 的表现层（天气球：晶体 / 发光 / 球内粒子）会一起跟着变。");
        }

        [MenuItem("Snowrail/开场/天气调试面板（Play 里切天气）", false, 34)]
        public static void OpenPanel()
        {
            var w = EditorWindow.GetWindow<WeatherWindow>(false, "天气调试");
            w.minSize = new Vector2(460f, 240f);
            w.Show();
        }
    }

    /// <summary>8 个天气按钮 + 场景里每个天气球当前的响应，一屏搞定。</summary>
    public class WeatherWindow : EditorWindow
    {
        private void OnGUI()
        {
            EditorGUILayout.LabelField("天气 · Play 里切档位（走 GameManager，全局一起变）", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "点下面 8 个按钮 = 调 GameManager.SetWeather(档位)。\n" +
                "它改 State 并广播 WeatherChanged ⇒ 天气球上的晶体 / 发光色 / 球内粒子一起跟着变。\n\n" +
                "⚠ 只在 Play 里有效（编辑模式没有 GameManager）。\n" +
                "编辑模式想看效果：选中 weather_ball_天气球 → WeatherBallDriver → 勾「手动天气」再选档位。",
                MessageType.Info);

            var now = WeatherDebugMenu.Current();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField(now.HasValue ? ("当前天气：" + now.Value) : "当前天气：（不在 Play）", EditorStyles.boldLabel);

            EditorGUILayout.Space();
            for (int i = 0; i < WeatherDebugMenu.Names.Length; i++)
            {
                string label = WeatherDebugMenu.Names[i];
                bool isNow = now.HasValue && (int)now.Value == i;
                if (isNow) label = "▶ " + label;

                if (GUILayout.Button(label))
                    WeatherDebugMenu.SetWeather((WeatherType)i);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("场景里的天气球（WeatherBallDriver）", EditorStyles.boldLabel);

            var balls = Object.FindObjectsOfType<WeatherBallDriver>();
            if (balls == null || balls.Length == 0)
            {
                EditorGUILayout.HelpBox(
                    "没找到 WeatherBallDriver —— 确认场景打开着，且 weather_ball_天气球 上挂着这个脚本。",
                    MessageType.Warning);
                Repaint();
                return;
            }

            foreach (var b in balls)
            {
                if (b == null) continue;

                float fall = b.CurrentMoteFallSpeed;
                string fallText = float.IsNaN(fall) ? "没配（保持粒子面板里的值）" : (fall.ToString("0.000") + " m/s");

                EditorGUILayout.LabelField("　　" + b.gameObject.name
                    + "　当前天气 " + b.CurrentWeather
                    + "　球内雪下落 " + fallText
                    + (b.IsWeatherManual ? "　（手动预览中，不跟全局）" : ""), EditorStyles.miniLabel);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("球内粒子的两张 8 格表在 WeatherBallDriver 的第 ③ 节：发射速率 + 下落速度（Velocity 的 Z）。", EditorStyles.miniLabel);

            Repaint();
        }
    }
}
#endif

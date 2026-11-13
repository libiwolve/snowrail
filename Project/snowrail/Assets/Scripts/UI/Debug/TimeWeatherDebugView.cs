// =============================================================================
// TimeWeatherDebugView.cs —— 只读调试 HUD：实时游戏时间 + 天气（纯文字）
//
// 用法：把 Assets/Prefabs/UI/Debug/TimeWeatherDebug.prefab 拖进任意场景即可；
//       不想要就删掉/禁用那个物体。没有 Canvas、不依赖 TMP/字体资产，
//       用 IMGUI 画一行字，所以任何场景都能独立挂载。
//
// ★ 只读：只读 GameState.World，不写任何状态。
// ★ 不常驻：不做 DontDestroyOnLoad，场景里放了才有。
// =============================================================================
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/调试/时间天气 HUD")]
    public sealed class TimeWeatherDebugView : MonoBehaviour
    {
        public enum Corner
        {
            TopLeft = 0,
            TopRight = 1,
            BottomLeft = 2,
            BottomRight = 3,
        }

        [Header("位置")]
        [Tooltip("贴在屏幕哪个角。默认右上。")]
        [SerializeField] private Corner _corner = Corner.TopRight;
        [Tooltip("距离屏幕边的像素。")]
        [SerializeField] private Vector2 _margin = new Vector2(12f, 12f);

        [Header("文字")]
        [SerializeField] private int _fontSize = 20;
        [SerializeField] private Color _textColor = Color.white;
        [SerializeField] private Color _backgroundColor = new Color(0f, 0f, 0f, 0.55f);
        [Tooltip("是否显示“第 N 天”。")]
        [SerializeField] private bool _showDay = true;
        [Tooltip("是否显示天气名。")]
        [SerializeField] private bool _showWeather = true;

        private GUIStyle _style;

        private void OnGUI()
        {
            EnsureStyle();

            var content = new GUIContent(BuildText());
            Vector2 textSize = _style.CalcSize(content);

            const float pad = 8f;
            var rect = Place(new Vector2(textSize.x + pad * 2f, textSize.y + pad * 2f));

            Color old = GUI.color;
            GUI.color = _backgroundColor;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;

            GUI.Label(new Rect(rect.x + pad, rect.y + pad, textSize.x, textSize.y), content, _style);
        }

        private void EnsureStyle()
        {
            if (_style == null) _style = new GUIStyle(GUI.skin.label);

            _style.fontSize = Mathf.Max(8, _fontSize);
            _style.alignment = TextAnchor.MiddleLeft;
            _style.normal.textColor = _textColor;
            _style.wordWrap = false;
        }

        private Rect Place(Vector2 size)
        {
            float x = _corner == Corner.TopRight || _corner == Corner.BottomRight
                ? Screen.width - size.x - _margin.x
                : _margin.x;
            float y = _corner == Corner.BottomLeft || _corner == Corner.BottomRight
                ? Screen.height - size.y - _margin.y
                : _margin.y;

            return new Rect(x, y, size.x, size.y);
        }

        private string BuildText()
        {
            var manager = GameManager.Instance;
            if (manager == null || manager.State == null || manager.State.World == null)
                return "时间/天气：GameManager 未就绪（进 Play 才有）";

            var world = manager.State.World;

            int hour = Mathf.FloorToInt(world.HourOfDay);
            int minute = Mathf.FloorToInt((world.HourOfDay - hour) * 60f);
            if (minute >= 60) { minute = 0; hour++; }
            if (hour >= 24) hour -= 24;

            string text = "";
            if (_showDay) text += $"第 {world.DayCount} 天   ";
            text += $"{hour:00}:{minute:00}";
            if (_showWeather) text += $"   {WeatherName(world.Weather)}";

            // 方便确认当前是自动/手动/暂停
            string mode = !manager.IsAuto ? "手动" : manager.IsPaused ? "自动（暂停）" : "自动";
            text += $"   [{mode}]";

            return text;
        }

        private static string WeatherName(WeatherType weather)
        {
            switch (weather)
            {
                case WeatherType.Clear: return "晴朗";
                case WeatherType.LightSnow: return "小雪";
                case WeatherType.Snowstorm: return "暴雪";
                case WeatherType.Blizzard: return "暴风雪";
                case WeatherType.Hail: return "冰雹";
                case WeatherType.IceFog: return "冰雾";
                case WeatherType.Aurora: return "极光";
                case WeatherType.MoonlitNight: return "月光夜";
                default: return weather.ToString();
            }
        }
    }
}

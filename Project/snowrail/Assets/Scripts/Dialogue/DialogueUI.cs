using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.Dialogue
{
    /// <summary>
    /// 對話框（單例）。有兩種用法：
    ///
    /// **A. 你在 Canvas 裡自己做（建議）**
    ///   - 在 UiRoot 底下做一個面板：`[對話框]` → 底圖 + 名字 Text + 內容 Text
    ///   - 面板掛上這個 `DialogueUI` 元件，把底圖／名字／內容拖進欄位
    ///   - 平時把面板 SetActive(false)；程式會自動開關
    ///
    /// **B. 不做，直接跑**
    ///   - 場景裡找不到 `DialogueUI` 時，會**自動建一個簡易版**（半透明底 + 白字），能立刻測
    ///   - 之後你把 A 做好、掛上去，就會優先用你做的
    ///
    /// 效能重點（不是「代碼 or prefab」的問題）：
    ///   - 文字每改一次就會觸發 Canvas 重建；所以打字機不要每字都改 `.text`
    ///     → 有 TMP 時用 `TMP_Text.maxVisibleCharacters`（不重建字串）
    ///     → 用 legacy Text 時才退而求其次用 `Substring`（短句、30 字/秒還很便宜）
    ///   - 對話框只有**一個 Canvas**、只有開關時才 SetActive，不要每幀刷新
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DialogueUI : MonoBehaviour
    {
        static DialogueUI instance;

        /// <summary>任何對話框關閉時通知（最後一句按完、Esc/自動關閉、程式 HideAll 都會走到）。</summary>
        public static event System.Action Hidden;
        public static event System.Action Shown;
        public static bool IsAnyShowing => instance && instance.IsShowing;

        [Header("面板（留空 = 用自己這個物件）")]
        public GameObject panel;

        [Header("文字（二選一，有 TMP 優先）")]
        public TMPro.TMP_Text tmpLabel;
        public TMPro.TMP_Text tmpSpeaker;
        public Text label;
        public Text speaker;

        [Header("打字機")]
        [Tooltip("每秒顯示幾個字；0 = 直接全部顯示。")]
        public float charsPerSecond = 30f;

        [Tooltip("打完字後，按鍵要間隔多久才算下一句（避免連按跳過）。")]
        public float advanceCooldown = 0.15f;

        [Header("操作")]
        [Tooltip("推進／關閉對話的鍵（也可以滑鼠左鍵）。")]
        public KeyCode advanceKey = KeyCode.Space;

        [Tooltip("最後一句講完後，等幾秒自動關掉（0 = 要按鍵才關）。")]
        public float autoCloseSeconds = 0f;

        public bool IsShowing { get; private set; }

        string[] _lines;
        int _index;
        float _revealed;
        float _nextAdvanceTime;
        bool _typing;

        /// <summary>取得（必要時建立）唯一對話框。</summary>
        public static DialogueUI Ensure()
        {
            if (instance != null) return instance;

            // ★ 要含「未啟用」的物件：常見做法是「控制器一直開著、面板關著」，
            //   但如果有人把整個控制器也關了，這裡仍然找得到它並唤醒（見 Wake）。
            DialogueUI found = null;
            DialogueUI[] all = Resources.FindObjectsOfTypeAll<DialogueUI>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                if (all[i].gameObject.scene.IsValid() == false) continue;   // 排除 prefab 資產
                found = all[i];
                break;
            }

            if (found != null)
            {
                instance = found;
                return instance;
            }

            instance = CreateFallback();
            return instance;
        }

        /// <summary>一行台詞。</summary>
        public static void Say(string line)
        {
            Say(null, new[] { line });
        }

        /// <summary>多行台詞（會一句一句推進）。</summary>
        public static void Say(string speakerName, string[] lines)
        {
            Ensure().Show(speakerName, lines);
        }

        public static void HideAll()
        {
            if (instance != null) instance.Hide();
        }

        public void Show(string speakerName, string[] lines)
        {
            if (lines == null || lines.Length == 0) return;
            instance = this;
            Shown?.Invoke();

            // 控制器如果被關掉（放在面板底下很容易發生），先喚醒它，否則協程不會跑
            if (!gameObject.activeInHierarchy)
            {
                Transform t = transform;
                while (t != null && !t.gameObject.activeSelf) t.gameObject.SetActive(true);
                t = transform.parent;
                while (t != null && !t.gameObject.activeInHierarchy) { t.gameObject.SetActive(true); t = t.parent; }
            }

            _lines = lines;
            _index = 0;
            IsShowing = true;

            ResolvePanel();
            if (panel != null) panel.SetActive(true);
            SetSpeaker(speakerName);
            StartLine();
        }

        public void Hide()
        {
            bool wasShowing = IsShowing;
            IsShowing = false;
            _typing = false;
            StopAllCoroutines();
            ResolvePanel();
            if (panel != null) panel.SetActive(false);
            if (wasShowing) Hidden?.Invoke();
        }

        void StartLine()
        {
            _revealed = 0f;
            _typing = true;
            _nextAdvanceTime = Time.unscaledTime + advanceCooldown;
            Render(0);
            StopAllCoroutines();
            StartCoroutine(TypeLine());
        }

        IEnumerator TypeLine()
        {
            string line = _lines[_index];
            int total = line != null ? line.Length : 0;

            if (charsPerSecond <= 0f)
            {
                Render(total);
                _typing = false;
            }
            else
            {
                while (_revealed < total)
                {
                    _revealed += charsPerSecond * Time.unscaledDeltaTime;
                    Render(Mathf.Min(total, Mathf.FloorToInt(_revealed)));
                    yield return null;
                }
                _typing = false;
                Render(total);
            }

            if (autoCloseSeconds > 0f && _index >= _lines.Length - 1)
            {
                yield return new WaitForSecondsRealtime(autoCloseSeconds);
                Hide();
            }
        }

        void Render(int visibleChars)
        {
            string line = _lines != null && _index < _lines.Length ? _lines[_index] : string.Empty;

            if (tmpLabel != null)
            {
                // ★ 不重建字串：只改「顯示到第幾個字」
                if (tmpLabel.text != line) tmpLabel.text = line;
                tmpLabel.maxVisibleCharacters = visibleChars;
            }
            else if (label != null)
            {
                label.text = string.IsNullOrEmpty(line) ? string.Empty : line.Substring(0, Mathf.Min(visibleChars, line.Length));
            }
        }

        /// <summary>
        /// 面板留空時的處理：用**第一個子物件**當面板，絕不用自己。
        /// （用自己就等於把整個控制器關掉 → 打字機協程會停。）
        /// </summary>
        void ResolvePanel()
        {
            if (panel != null) return;
            if (transform.childCount > 0)
            {
                panel = transform.GetChild(0).gameObject;
                Debug.Log("[對話] Panel 沒填，自動用第一個子物件「" + panel.name + "」當面板。（不要把控制器本身當面板）");
            }
        }

        void SetSpeaker(string speakerName)
        {
            bool has = !string.IsNullOrEmpty(speakerName);
            if (tmpSpeaker != null) { tmpSpeaker.text = has ? speakerName : string.Empty; tmpSpeaker.gameObject.SetActive(has); }
            if (speaker != null) { speaker.text = has ? speakerName : string.Empty; speaker.gameObject.SetActive(has); }
        }

        void Update()
        {
            if (!IsShowing) return;
            if (Time.unscaledTime < _nextAdvanceTime) return;

            bool pressed = Input.GetKeyDown(advanceKey)
                        || Input.GetKeyDown(KeyCode.E)
                        || Input.GetMouseButtonDown(0);
            if (!pressed) return;

            if (_typing)
            {
                // 打字中就先把這句全部顯示
                _typing = false;
                StopAllCoroutines();
                Render(_lines[_index] != null ? _lines[_index].Length : 0);
                _nextAdvanceTime = Time.unscaledTime + advanceCooldown;
                return;
            }

            _index++;
            if (_index >= _lines.Length) { Hide(); return; }

            StartLine();
        }

        /// <summary>沒有手做面板時的簡易版：半透明底 + 白字。</summary>
        static DialogueUI CreateFallback()
        {
            var canvasGo = new GameObject("[對話框 Canvas]");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            canvasGo.AddComponent<CanvasScaler>();
            canvasGo.AddComponent<GraphicRaycaster>();

            var panel = new GameObject("Panel");
            panel.transform.SetParent(canvasGo.transform, false);
            var rt = panel.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.12f, 0.06f);
            rt.anchorMax = new Vector2(0.88f, 0.30f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var bg = panel.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.72f);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(panel.transform, false);
            var textRt = textGo.AddComponent<RectTransform>();
            textRt.anchorMin = new Vector2(0.03f, 0.08f);
            textRt.anchorMax = new Vector2(0.97f, 0.92f);
            textRt.offsetMin = Vector2.zero;
            textRt.offsetMax = Vector2.zero;

            var label = textGo.AddComponent<Text>();
            label.font = font;
            label.fontSize = 24;
            label.color = Color.white;
            label.alignment = TextAnchor.UpperLeft;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.supportRichText = true;

            var ui = canvasGo.AddComponent<DialogueUI>();
            ui.panel = panel;
            ui.label = label;
            ui.charsPerSecond = 30f;
            ui.autoCloseSeconds = 0f;

            Debug.Log("[對話] 場景裡沒有 DialogueUI，已自動建立簡易版對話框（做一個自己的面板掛 DialogueUI 就會優先使用）");
            return ui;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}

using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    /// <summary>通用提示窗口；挂在 UiRoot 下，沙盘和探险都可以复用。</summary>
    [DisallowMultipleComponent]
    public sealed class UiPromptWindowView : MonoBehaviour
    {
        [SerializeField] private GameObject _panel;
        [SerializeField] private Text _title;
        [SerializeField] private Text _message;
        [SerializeField] private Button _close;

        private void Awake()
        {
            if (_panel == null) _panel = gameObject;
            if (_close != null) _close.onClick.AddListener(Close);
            Close();
        }

        private void OnDestroy()
        {
            if (_close != null) _close.onClick.RemoveListener(Close);
        }

        public void Show(string title, string message)
        {
            if (_title != null) _title.text = title;
            if (_message != null) _message.text = message;
            if (_panel != null) _panel.SetActive(true);
        }

        public void Close()
        {
            if (_panel != null) _panel.SetActive(false);
        }
    }
}

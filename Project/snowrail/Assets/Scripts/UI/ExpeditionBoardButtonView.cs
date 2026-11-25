using Snowrail.Core;
using Snowrail.Exploration;
using Snowrail.Map.Regions;
using Snowrail.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    /// <summary>
    /// 探险上车按钮 / 沙盘回车内按钮：
    /// 探险里只在 CanBoardNow 时显示；沙盘里只在沙盘视角 B 时显示。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ExpeditionBoardButtonView : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private UiPromptWindowView _prompt;

        private bool _boarding;
        private SandboxTrainBridge _sandbox;

        private void Awake()
        {
            if (_button == null) _button = GetComponent<Button>();
            if (_group == null) _group = GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
            if (_prompt == null) _prompt = FindObjectOfType<UiPromptWindowView>(true);
            if (_button != null) _button.onClick.AddListener(OnClick);
            ApplyVisible(false);
        }

        private void OnDestroy()
        {
            if (_button != null) _button.onClick.RemoveListener(OnClick);
        }

        private void Update()
        {
            var exploration = Services.Exploration as ExplorationSystem;
            bool visible = false;

            if (exploration != null && exploration.IsExploring)
            {
                visible = string.IsNullOrEmpty(ExpeditionContextSlot.Station?.Profile.boardingActionCardId) && !_boarding && (exploration.CanBoardNow ||
                    (exploration.AtBoardingPoint && !exploration.BoardingVisitsComplete && !RepairOpeningSession.Active));
            }
            else if (GameManager.Instance != null &&
                     GameManager.Instance.State.CurrentScene == GameSceneId.MainMap)
            {
                if (_sandbox == null) _sandbox = FindObjectOfType<SandboxTrainBridge>();
                visible = !_boarding && _sandbox != null && !_sandbox.IsFirstPerson;
            }

            ApplyVisible(visible);
        }

        public void OnClick()
        {
            if (_boarding) return;

            var exploration = Services.Exploration as ExplorationSystem;
            if (exploration != null && exploration.IsExploring)
            {
                TryBoard(exploration);
                return;
            }

            if (_sandbox == null) _sandbox = FindObjectOfType<SandboxTrainBridge>();
            if (_sandbox != null && !_sandbox.IsFirstPerson)
                _sandbox.SetFirstPerson(true);
        }

        private void TryBoard(ExplorationSystem exploration)
        {
            var director = Services.Director;
            if (director == null || director.IsTransitioning)
            {
                ShowPrompt("无法返回沙盘", "场景切换尚未就绪，请稍后再试。");
                return;
            }
            if (!exploration.CanBoardNow)
            {
                exploration.GetComponent<ExpeditionGuidance>()?.SpeakBoardingBlocked();
                ShowPrompt("无法上车", exploration.BoardingBlockReason);
                return;
            }

            if (!exploration.TryExitExpedition())
            {
                ShowPrompt("无法上车", exploration.BoardingBlockReason);
                return;
            }

            _boarding = true;
            ApplyVisible(false);
            SandboxSceneEntry.RequestCabinOnNextSandbox();

            director.RequestSwitch(GameSceneId.MainMap, Color.black);
        }

        private void ApplyVisible(bool visible)
        {
            if (_group == null) return;
            _group.alpha = visible ? 1f : 0f;
            _group.interactable = visible;
            _group.blocksRaycasts = visible;
        }

        private void ShowPrompt(string title, string message)
        {
            if (_prompt == null) _prompt = FindObjectOfType<UiPromptWindowView>(true);
            if (_prompt != null) _prompt.Show(title, message);
            else Debug.LogWarning("[UI] " + title + "：" + message, this);
        }
    }
}

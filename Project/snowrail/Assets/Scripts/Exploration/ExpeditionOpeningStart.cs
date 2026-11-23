using System;
using Snowrail.Core;
using Snowrail.Intro;
using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>First Intro arrival only: retain the authored departure, prepare A1 explicitly.</summary>
    [DefaultExecutionOrder(-10000)]
    [DisallowMultipleComponent]
    public sealed class ExpeditionOpeningStart : MonoBehaviour
    {
        [SerializeField] CameraMoveDriver _move;
        [SerializeField] IntroCabinSceneView _cabin;
        [SerializeField] IntroCabinDisembarkButton _manualDeparture;
        [SerializeField] IntroOutroDirector _departure;
        bool firstArrival, departed, buttonWasEnabled, previousHudSuppression;
        string failure;
        const string ClockReason = "工业区开场演出";
        GameManager clock;
        public bool OwnsFirstArrival => firstArrival;
        public bool DepartureStarted => departed;

        void Awake()
        {
            if (!enabled) return;
            firstArrival = !IntroCabinSceneView.HasPlayedIntroMove;
            if (!firstArrival) return;
            if (!_move || !_cabin || !_manualDeparture || !_departure)
            {
                firstArrival = false;
                Debug.LogError("[Opening] 开局接线不完整，保留原下车入口。", this);
                return;
            }
            buttonWasEnabled = _manualDeparture.enabled;
            previousHudSuppression = _cabin.SuppressArrivalHud;
            _manualDeparture.enabled = false;
            _cabin.SuppressArrivalHud = true;
            _move.Finished += ContinueToIndustrial;
        }

        void Start()
        {
            if (!firstArrival) return;
            clock = GameManager.Instance;
            if (clock) clock.SetTimePause(true, ClockReason);
        }

        public void ContinueToIndustrial()
        {
            if (!isActiveAndEnabled || !firstArrival || departed) return;
            try
            {
                if (!_departure.isActiveAndEnabled || _departure.Destination != GameSceneId.Exploration)
                    throw new InvalidOperationException("下车转场必须启用并指向探险场景。");
                if (Services.Director == null || Services.Director.IsTransitioning || GameManager.Instance == null)
                    throw new InvalidOperationException("场景管理器尚未就绪，请稍后重试。");
                // Prepare replaces stale lakeside/roadside context only after a valid
                // industrial capture. It does not reset inventory, story history or saves.
                ExpeditionStationEntry.Prepare(false);
                _departure.Play();
                departed = _departure.IsPlaying;
                if (!departed) throw new InvalidOperationException("下车转场未启动。");
                failure = null;
            }
            catch (Exception exception)
            {
                failure = "暂时无法进入工业区，请重试";
                Debug.LogError("[Opening] " + exception.Message, this);
            }
        }

        void OnGUI()
        {
            if (string.IsNullOrEmpty(failure) || departed) return;
            var rect = new Rect(Screen.width * .5f - 180, Screen.height * .7f, 360, 72);
            GUI.Box(rect, failure);
            if (GUI.Button(new Rect(rect.x + 90, rect.y + 32, 180, 30), "进入工业区")) ContinueToIndustrial();
        }

        void OnDestroy()
        {
            if (clock) clock.SetTimePause(false, ClockReason);
            if (_move) _move.Finished -= ContinueToIndustrial;
            if (!firstArrival) return;
            if (_cabin) _cabin.SuppressArrivalHud = previousHudSuppression;
            if (_manualDeparture) _manualDeparture.enabled = buttonWasEnabled;
        }
    }
}

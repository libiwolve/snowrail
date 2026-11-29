using System.Collections;
using Snowrail.Core;
using Snowrail.Facilities;
using Snowrail.Interaction;
using Snowrail.Map.Regions;
using Snowrail.Player;
using Snowrail.UI;
using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>沙盘场景的固定顺序指引。</summary>
    public sealed class SandboxGuideFlow : MonoBehaviour
    {
        [SerializeField] private GuideSetDefinition guideSet;
        [SerializeField] private GuideView guideView;
        [Min(0)] [SerializeField] private float gapSeconds = .6f;

        private GameGuideDirector director;
        private SandboxTrainBridge bridge;
        private TrainControlView trainControl;
        private PlayerFirstPerson player;
        private WarehouseInteractable warehouse;
        private StoveInteractable stove;
        private SandboxTableInteractable sandboxTable;
        private bool routePanelShown;
        private bool routePanelHidden;

        private IEnumerator Start()
        {
            if (guideSet == null)
                guideSet = Resources.Load<GuideSetDefinition>("Expedition/Guides/SandboxGuides");
            if (guideView == null) guideView = FindObjectOfType<GuideView>(true);
            if (guideView == null)
            {
                var go = new GameObject("GuideView", typeof(RectTransform), typeof(Canvas));
                guideView = go.AddComponent<GuideView>();
            }
            if (guideSet == null || guideView == null)
            {
                Debug.LogWarning("[Guide] Sandbox guide set or GuideView missing.", this);
                yield break;
            }

            director = GetComponent<GameGuideDirector>();
            if (director == null) director = gameObject.AddComponent<GameGuideDirector>();
            director.Bind(guideSet, guideView);

            yield return null;
            bridge = FindObjectOfType<SandboxTrainBridge>(true);
            player = FindObjectOfType<PlayerFirstPerson>(true);
            warehouse = FindObjectOfType<WarehouseInteractable>(true);
            stove = FindObjectOfType<StoveInteractable>(true);
            sandboxTable = FindObjectOfType<SandboxTableInteractable>(true);
            SetAllFacilities(false);
            trainControl = FindObjectOfType<TrainControlView>(true);
            if (trainControl != null)
            {
                routePanelShown = trainControl.SwitchPanelVisible;
                trainControl.SwitchPanelShown += OnRouteShown;
                trainControl.SwitchPanelHidden += OnRouteHidden;
            }
            yield return WaitCursor();
            yield return WaitMove();
            yield return WaitFacility("warehouse", "train.warehouse", warehouse);
            yield return WaitFacility("stove", "train.stove", stove);
            yield return WaitSandboxTable();
            SetAllFacilities(true);
            yield return WaitCabin();
            yield return WaitThrottle();
            yield return WaitRoute();
        }

        private void OnRouteShown()
        {
            routePanelShown = true;
        }

        private void OnRouteHidden()
        {
            if (routePanelShown) routePanelHidden = true;
        }

        private void SetAllFacilities(bool value)
        {
            if (warehouse != null) warehouse.SetInteractionEnabled(value);
            if (stove != null) stove.SetInteractionEnabled(value);
            if (sandboxTable != null) sandboxTable.SetInteractionEnabled(value);
        }

        private IEnumerator WaitCursor()
        {
            var guide = director.Get("cursor");
            if (guide == null || guide.HasTriggered) yield break;
            guide.Trigger();
            yield return new WaitUntil(() => CursorController.TemporaryFree ||
                Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt));
            guide.Close();
            yield return Gap();
        }

        private IEnumerator WaitMove()
        {
            var guide = director.Get("move");
            if (guide == null || guide.HasTriggered) yield break;
            while (player == null)
            {
                player = FindObjectOfType<PlayerFirstPerson>(true);
                if (player == null) yield return null;
            }
            guide.Trigger();
            yield return new WaitUntil(() => player != null && player.inputEnabled &&
                (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.A) ||
                 Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.D)));
            guide.Close();
            yield return Gap();
        }

        private IEnumerator WaitFacility(string guideId, string facilityId,
            InteractableBase target)
        {
            var guide = director.Get(guideId);
            if (guide == null || guide.HasTriggered) yield break;
            SetAllFacilities(false);
            if (target != null) target.SetInteractionEnabled(true);

            if (InteractWindowHost.CurrentFacilityId == facilityId)
            {
                guide.CompleteSilently();
                yield return new WaitUntil(() => !InteractWindowHost.IsOpen);
                SetAllFacilities(false);
                yield break;
            }

            bool opened = false;
            void OnOpened(string id)
            {
                if (id == facilityId) opened = true;
            }
            InteractWindowHost.Opened += OnOpened;
            guide.Trigger();
            yield return new WaitUntil(() => opened || guide == null || !guide.IsOpen);
            InteractWindowHost.Opened -= OnOpened;
            if (guide != null && guide.IsOpen) guide.Close();
            yield return new WaitUntil(() => !InteractWindowHost.IsOpen);
            SetAllFacilities(false);
            yield return Gap();
        }

        private IEnumerator WaitSandboxTable()
        {
            var guide = director.Get("sandbox-table");
            if (guide == null || guide.HasTriggered) yield break;
            if (bridge == null) bridge = FindObjectOfType<SandboxTrainBridge>(true);
            SetAllFacilities(false);
            if (sandboxTable != null) sandboxTable.SetInteractionEnabled(true);
            if (bridge != null && !bridge.IsFirstPerson)
            {
                guide.CompleteSilently();
                yield break;
            }

            bool entered = false;
            void OnView(bool cabin)
            {
                if (!cabin) entered = true;
            }
            if (bridge != null) bridge.ViewChanged += OnView;
            guide.Trigger();
            if (bridge != null && !bridge.IsFirstPerson) entered = true;
            yield return new WaitUntil(() => entered || guide == null || !guide.IsOpen);
            if (bridge != null) bridge.ViewChanged -= OnView;
            if (guide != null && guide.IsOpen) guide.Close();
            SetAllFacilities(false);
            yield return Gap();
        }

        private IEnumerator WaitCabin()
        {
            var guide = director.Get("cabin");
            if (guide == null || guide.HasTriggered) yield break;
            if (bridge == null) bridge = FindObjectOfType<SandboxTrainBridge>(true);
            if (bridge == null || bridge.IsFirstPerson)
            {
                guide.CompleteSilently();
                yield break;
            }

            bool entered = false;
            void OnView(bool cabin)
            {
                if (cabin) entered = true;
            }
            bridge.ViewChanged += OnView;
            guide.Trigger();
            yield return new WaitUntil(() => entered || guide == null || !guide.IsOpen);
            bridge.ViewChanged -= OnView;
            if (guide != null && guide.IsOpen) guide.Close();
            yield return Gap();
        }

        private IEnumerator WaitThrottle()
        {
            var guide = director.Get("throttle");
            if (guide == null || guide.HasTriggered) yield break;
            if (trainControl == null) trainControl = FindObjectOfType<TrainControlView>(true);
            if (trainControl == null)
            {
                guide.CompleteSilently();
                yield break;
            }

            var journey = FindObjectOfType<RegionAtlasJourney>(true);
            if (journey != null && !journey.Paused)
            {
                guide.CompleteSilently();
                yield break;
            }

            bool started = false;
            void OnStarted() => started = true;
            trainControl.ThrottleStarted += OnStarted;
            guide.Trigger();
            yield return new WaitUntil(() => started || guide == null || !guide.IsOpen);
            trainControl.ThrottleStarted -= OnStarted;
            if (guide != null && guide.IsOpen) guide.Close();
            yield return Gap();
        }

        private IEnumerator WaitRoute()
        {
            var guide = director.Get("route");
            if (guide == null || guide.HasTriggered) yield break;
            if (trainControl == null) trainControl = FindObjectOfType<TrainControlView>(true);
            if (trainControl == null)
            {
                guide.CompleteSilently();
                yield break;
            }

            if (routePanelShown && !trainControl.SwitchPanelVisible)
            {
                guide.CompleteSilently();
                yield break;
            }

            yield return new WaitUntil(() => routePanelShown);
            guide.Trigger();
            if (!trainControl.SwitchPanelVisible) routePanelHidden = true;
            yield return new WaitUntil(() => routePanelHidden || guide == null || !guide.IsOpen);
            if (guide != null && guide.IsOpen) guide.Close();
            yield return Gap();
        }

        private IEnumerator Gap()
        {
            if (gapSeconds > 0f) yield return new WaitForSecondsRealtime(gapSeconds);
        }

        private void OnDestroy()
        {
            if (trainControl == null) return;
            trainControl.SwitchPanelShown -= OnRouteShown;
            trainControl.SwitchPanelHidden -= OnRouteHidden;
        }
    }
}

using System.Collections;
using Snowrail.Core;
using Snowrail.Facilities;
using Snowrail.Interaction;
using Snowrail.Map.Regions;
using Snowrail.Player;
using Snowrail.Train;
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
        private WarehouseWindowView warehouseWindow;
        private StoveWindowView stoveWindow;
        private RegionAtlasView atlasView;
        private TrainConvoy convoy;
        private SandboxDoorInteractable door;
        private float departureProgress;
        private bool hasDeparted;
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
            if (GetComponent<ExpeditionHandFanGuide>() == null)
                gameObject.AddComponent<ExpeditionHandFanGuide>();

            yield return null;
            bridge = FindObjectOfType<SandboxTrainBridge>(true);
            player = FindObjectOfType<PlayerFirstPerson>(true);
            warehouse = FindObjectOfType<WarehouseInteractable>(true);
            stove = FindObjectOfType<StoveInteractable>(true);
            sandboxTable = FindObjectOfType<SandboxTableInteractable>(true);
            warehouseWindow = FindObjectOfType<WarehouseWindowView>(true);
            stoveWindow = FindObjectOfType<StoveWindowView>(true);
            atlasView = FindObjectOfType<RegionAtlasView>(true);
            door = FindObjectOfType<SandboxDoorInteractable>(true);
            var journey = FindObjectOfType<RegionAtlasJourney>(true);
            convoy = journey != null ? journey.Convoy : null;
            departureProgress = convoy != null ? convoy.Progress : 0f;
            hasDeparted = convoy != null && !convoy.Stopped;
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
            yield return WaitWarehouse();
            yield return WaitStove();
            yield return WaitSandboxTable();
            SetAllFacilities(true);
            yield return WaitZoom();
            yield return WaitCabin();
            yield return WaitThrottle();
            yield return WaitRoute();
            yield return WaitDoor();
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

        private IEnumerator WaitWarehouse()
        {
            var guide = director.Get("warehouse");
            if (guide == null || guide.HasTriggered) yield break;

            SetAllFacilities(false);
            if (warehouse != null) warehouse.SetInteractionEnabled(true);

            if (InteractWindowHost.CurrentFacilityId == "train.warehouse")
            {
                guide.CompleteSilently();
            }
            else
            {
                bool opened = false;
                void OnOpened(string id)
                {
                    if (id == "train.warehouse") opened = true;
                }
                InteractWindowHost.Opened += OnOpened;
                guide.Trigger();
                yield return new WaitUntil(() => opened || guide == null || !guide.IsOpen);
                InteractWindowHost.Opened -= OnOpened;
                if (guide != null && guide.IsOpen) guide.Close();
            }

            if (warehouseWindow == null) warehouseWindow = FindObjectOfType<WarehouseWindowView>(true);
            yield return WaitWoodTake();
            yield return new WaitUntil(() => !InteractWindowHost.IsOpen);
            SetAllFacilities(false);
            yield return Gap();
        }

        private IEnumerator WaitWoodTake()
        {
            var guide = director.Get("wood-take");
            if (guide == null || guide.HasTriggered) yield break;
            if (WoodInHand() || !WoodInWarehouse())
            {
                guide.CompleteSilently();
                yield break;
            }
            if (warehouseWindow == null) warehouseWindow = FindObjectOfType<WarehouseWindowView>(true);
            if (warehouseWindow == null)
            {
                guide.CompleteSilently();
                yield break;
            }

            warehouseWindow.ShowAllCards();
            bool taken = false;
            void OnTaken(CardInstance card)
            {
                if (card != null && card.Data != null && card.Data.Id == "ITM-firewood")
                    taken = true;
            }
            warehouseWindow.CardTaken += OnTaken;
            guide.Trigger();
            yield return new WaitUntil(() => taken || !InteractWindowHost.IsOpen ||
                guide == null || !guide.IsOpen);
            warehouseWindow.CardTaken -= OnTaken;
            if (!taken) guide.CompleteSilently();
            if (guide != null && guide.IsOpen) guide.Close();
            yield return Gap();
        }

        private IEnumerator WaitStove()
        {
            var guide = director.Get("stove");
            if (guide == null || guide.HasTriggered) yield break;

            SetAllFacilities(false);
            if (stove != null) stove.SetInteractionEnabled(true);

            if (InteractWindowHost.CurrentFacilityId == "train.stove")
            {
                guide.CompleteSilently();
            }
            else
            {
                bool opened = false;
                void OnOpened(string id)
                {
                    if (id == "train.stove") opened = true;
                }
                InteractWindowHost.Opened += OnOpened;
                guide.Trigger();
                yield return new WaitUntil(() => opened || guide == null || !guide.IsOpen);
                InteractWindowHost.Opened -= OnOpened;
                if (guide != null && guide.IsOpen) guide.Close();
            }

            if (stoveWindow == null) stoveWindow = FindObjectOfType<StoveWindowView>(true);
            yield return WaitLoadWood();
            yield return new WaitUntil(() => !InteractWindowHost.IsOpen);
            SetAllFacilities(false);
            yield return Gap();
        }

        private IEnumerator WaitLoadWood()
        {
            var guide = director.Get("load-wood");
            if (guide == null || guide.HasTriggered) yield break;
            if (WoodInStove() || !WoodInHand())
            {
                guide.CompleteSilently();
                yield break;
            }
            if (stoveWindow == null) stoveWindow = FindObjectOfType<StoveWindowView>(true);
            if (stoveWindow == null)
            {
                guide.CompleteSilently();
                yield break;
            }

            bool added = false;
            void OnFuelAdded(CardInstance card)
            {
                if (card != null && card.Data != null && card.Data.Id == "ITM-firewood")
                    added = true;
            }
            stoveWindow.FuelAdded += OnFuelAdded;
            guide.Trigger();
            yield return new WaitUntil(() => added || !InteractWindowHost.IsOpen ||
                guide == null || !guide.IsOpen);
            stoveWindow.FuelAdded -= OnFuelAdded;
            if (!added) guide.CompleteSilently();
            if (guide != null && guide.IsOpen) guide.Close();
            yield return Gap();
        }

        private static bool WoodInHand()
        {
            var hand = Services.Hand;
            var manager = GameManager.Instance;
            if (hand == null || manager == null || manager.State == null) return false;
            var cards = hand.GetHandList(manager.State.ControlledCharacterId);
            if (cards == null) return false;
            for (int i = 0; i < cards.Count; i++)
                if (cards[i] != null && cards[i].Data != null && cards[i].Data.Id == "ITM-firewood")
                    return true;
            return false;
        }

        private static bool WoodInWarehouse()
        {
            var cards = Services.Facilities != null ? Services.Facilities.Warehouse?.Cards : null;
            if (cards == null) return false;
            for (int i = 0; i < cards.Count; i++)
                if (cards[i] != null && cards[i].Data != null && cards[i].Data.Id == "ITM-firewood")
                    return true;
            return false;
        }

        private static bool WoodInStove()
        {
            var fuel = Services.Facilities != null ? Services.Facilities.Stove?.FuelSlot : null;
            if (fuel == null) return false;
            for (int i = 0; i < fuel.Count; i++)
                if (fuel[i] != null && fuel[i].Data != null && fuel[i].Data.Id == "ITM-firewood")
                    return true;
            return false;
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

        private IEnumerator WaitZoom()
        {
            var guide = director.Get("zooming");
            if (guide == null || guide.HasTriggered) yield break;
            if (bridge != null && bridge.IsFirstPerson)
            {
                guide.CompleteSilently();
                yield break;
            }
            if (atlasView == null) atlasView = FindObjectOfType<RegionAtlasView>(true);
            if (atlasView == null)
            {
                guide.CompleteSilently();
                yield break;
            }

            bool zoomed = false;
            void OnZoomed() => zoomed = true;
            atlasView.Zoomed += OnZoomed;
            guide.Trigger();
            yield return new WaitUntil(() => zoomed || guide == null || !guide.IsOpen);
            atlasView.Zoomed -= OnZoomed;
            if (guide != null && guide.IsOpen) guide.Close();
            yield return Gap();
        }

        private IEnumerator WaitDoor()
        {
            var guide = director.Get("door");
            if (guide == null || guide.HasTriggered) yield break;
            if (convoy == null)
            {
                var journey = FindObjectOfType<RegionAtlasJourney>(true);
                convoy = journey != null ? journey.Convoy : null;
            }
            if (door == null) door = FindObjectOfType<SandboxDoorInteractable>(true);
            if (convoy == null || door == null)
            {
                guide.CompleteSilently();
                yield break;
            }

            if (convoy.Progress > departureProgress + .5f) hasDeparted = true;
            while (!hasDeparted)
            {
                if (!convoy.Stopped) hasDeparted = true;
                if (!hasDeparted) yield return null;
            }

            bool stopped = convoy.Stopped;
            bool interacted = false;
            void OnStation(TrainStation station) => stopped = true;
            void OnInteracted() => interacted = true;
            convoy.StationStopped += OnStation;
            door.Interacted += OnInteracted;

            yield return new WaitUntil(() => stopped);
            guide.Trigger();
            yield return new WaitUntil(() => interacted || guide == null || !guide.IsOpen);
            convoy.StationStopped -= OnStation;
            door.Interacted -= OnInteracted;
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

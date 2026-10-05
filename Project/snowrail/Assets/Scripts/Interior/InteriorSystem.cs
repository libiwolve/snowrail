using System;
using Snowrail.Core;
using TMPro;
using UnityEngine;

namespace Snowrail.Interior
{
    /// <summary>Presentation only. Keep this component outside the root it hides.</summary>
    [DisallowMultipleComponent]
    public sealed class InteriorSystem : MonoBehaviour, IInteriorSystem
    {
        [Serializable]
        public struct TerrainView
        {
            public TerrainType Terrain;
            public GameObject Root;
        }

        [Serializable]
        public struct WeatherView
        {
            public WeatherType Weather;
            public GameObject Root;
        }

        [Header("Scene and carriage")]
        [SerializeField] private GameObject _cutawayRoot;
        [SerializeField] private string[] _carriageIds = { "passenger-01" };
        [SerializeField] private TMP_Text _carriageLabel;
        [SerializeField] private string _carriageTitle = "Passenger carriage";
        [SerializeField] private bool _requireStopped = true;

        [Header("Hotspots")]
        [SerializeField] private UnityEngine.UI.Button _curtainButton;
        [SerializeField] private UnityEngine.UI.Button _bedButton;
        [SerializeField] private UnityEngine.UI.Button _storageButton;
        [SerializeField] private UnityEngine.UI.Button _storageExitButton;
        [SerializeField] private UnityEngine.UI.Button _leaveButton;
        [SerializeField] private GameObject _curtain;
        [SerializeField] private bool _curtainInitiallyClosed;
        [SerializeField] private GameObject _storageRoom;
        [SerializeField] private TMP_Text _feedback;

        [Header("World presentation")]
        [SerializeField] private UnityEngine.UI.Image _sky;
        [SerializeField] private UnityEngine.UI.Image _nightShade;
        [SerializeField] private UnityEngine.UI.Image _windowShade;
        [SerializeField] private UnityEngine.UI.Image _storageShade;
        [SerializeField] private GameObject _sun;
        [SerializeField] private GameObject _moon;
        [SerializeField] private TMP_Text _worldLabel;
        [SerializeField] private Color _daySky = new Color(0.68f, 0.77f, 0.83f);
        [SerializeField] private Color _nightSky = new Color(0.06f, 0.09f, 0.17f);
        [SerializeField, Range(0f, 1f)] private float _nightOpacity = 0.58f;
        [SerializeField] private AnimationCurve _daylight = new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(5f, 0f), new Keyframe(8f, 1f),
            new Keyframe(17f, 1f), new Keyframe(20f, 0f), new Keyframe(24f, 0f));
        [SerializeField] private TerrainView[] _terrains;
        [SerializeField] private GameObject _unknownTerrain;
        [SerializeField] private WeatherView[] _weatherViews;

        public string SystemName => "Interior";
        public string CurrentCarriageId { get; private set; }
        internal float Daylight => GameManager.Instance == null ? 1f :
            Mathf.Clamp01(_daylight.Evaluate(Mathf.Repeat(GameManager.Instance.State.World.HourOfDay, 24f)));
        internal Color SkyColor => Color.Lerp(_nightSky, _daySky, Daylight);
        internal Color NightTint => new Color(_nightSky.r, _nightSky.g, _nightSky.b, (1f - Daylight) * _nightOpacity);
        public event Action<string> HotspotClicked;
        // The isolated demo handles this only when UI and Director are absent.
        public event Action<GameSceneId> SceneSwitchRequested;
        private bool _started;

        private void Start()
        {
            _started = true;
            Register();
            SyncVisibility();
        }

        private void OnEnable()
        {
            GameEvents.WorldChanged += OnWorldChanged;
            GameEvents.TimeAdvanced += OnTimeAdvanced;
            GameEvents.WeatherChanged += OnWeatherChanged;
            GameEvents.TrainEnteredHex += OnTrainEnteredHex;
            GameEvents.SceneChanged += OnSceneChanged;
            if (_curtainButton != null) _curtainButton.onClick.AddListener(ClickCurtain);
            if (_bedButton != null) _bedButton.onClick.AddListener(ClickBed);
            if (_storageButton != null) _storageButton.onClick.AddListener(ClickStorage);
            if (_storageExitButton != null) _storageExitButton.onClick.AddListener(ExitStorage);
            if (_leaveButton != null) _leaveButton.onClick.AddListener(LeaveCarriage);
            if (_started) Register();
            SyncVisibility();
        }

        private void OnDisable()
        {
            GameEvents.WorldChanged -= OnWorldChanged;
            GameEvents.TimeAdvanced -= OnTimeAdvanced;
            GameEvents.WeatherChanged -= OnWeatherChanged;
            GameEvents.TrainEnteredHex -= OnTrainEnteredHex;
            GameEvents.SceneChanged -= OnSceneChanged;
            if (_curtainButton != null) _curtainButton.onClick.RemoveListener(ClickCurtain);
            if (_bedButton != null) _bedButton.onClick.RemoveListener(ClickBed);
            if (_storageButton != null) _storageButton.onClick.RemoveListener(ClickStorage);
            if (_storageExitButton != null) _storageExitButton.onClick.RemoveListener(ExitStorage);
            if (_leaveButton != null) _leaveButton.onClick.RemoveListener(LeaveCarriage);
            if (GameManager.Instance != null) GameManager.Instance.UnregisterSystem(this);
            if (ReferenceEquals(Services.Interior, this)) Services.Unregister<IInteriorSystem>();
            if (_cutawayRoot != null) _cutawayRoot.SetActive(false);
        }

        private void Register()
        {
            if (GameManager.Instance != null) GameManager.Instance.RegisterSystem(this);
        }

        public void OnRegister(GameManager manager) => Services.Register<IInteriorSystem>(this);

        public void EnterCarriage(string carriageId)
        {
            if (!isActiveAndEnabled || GameManager.Instance == null) return;
            if (string.IsNullOrWhiteSpace(carriageId) || _carriageIds == null || Array.IndexOf(_carriageIds, carriageId) < 0)
            {
                Report("Unknown carriage: " + carriageId);
                return;
            }
            if (_requireStopped && !(Services.Train?.IsStopped ??
                GameManager.Instance.State.Train.Motion == TrainMotion.Stopped))
            {
                Report("Stop the train before entering the carriage.");
                return;
            }
            if (CurrentCarriageId != carriageId)
            {
                CurrentCarriageId = carriageId;
                if (_curtain != null) _curtain.SetActive(_curtainInitiallyClosed);
                SetStorageOpen(false);
            }
            if (_carriageLabel != null) _carriageLabel.text = _carriageTitle;
            RequestScene(GameSceneId.InteriorCutaway);
        }

        public void LeaveCarriage()
        {
            if (!CanInteract()) return;
            RequestScene(GameSceneId.MainMap);
        }

        private void RequestScene(GameSceneId target)
        {
            var manager = GameManager.Instance;
            if (manager == null || manager.State.CurrentScene == target) return;
            if (Services.Director?.IsTransitioning == true) return;
            if (Services.UI != null) Services.UI.RequestSceneSwitch(target);
            else if (Services.Director != null)
                Services.Director.PlayTransition(manager.State.CurrentScene, target, () =>
                {
                    if (this != null && manager != null && isActiveAndEnabled) manager.SetScene(target);
                });
            else if (SceneSwitchRequested != null) SceneSwitchRequested.Invoke(target);
            else Report("Scene switch needs Services.UI or Services.Director.");
        }

        // GameManager calls this and broadcasts SceneChanged. Applying visibility is idempotent.
        public void OnSceneChanged(GameSceneId from, GameSceneId to) => SyncVisibility();

        private void SyncVisibility()
        {
            bool visible = GameManager.Instance != null &&
                GameManager.Instance.State.CurrentScene == GameSceneId.InteriorCutaway;
            bool entering = visible && _cutawayRoot != null && !_cutawayRoot.activeSelf;
            if (_cutawayRoot != null) _cutawayRoot.SetActive(visible);
            if (entering && _leaveButton != null) Focus(_leaveButton);
            if (!visible) SetStorageOpen(false);
            RefreshWorld();
        }

        private void OnWorldChanged(WorldState _) => RefreshWorld();
        private void OnTimeAdvanced(int day, float hour) => RefreshWorld();
        private void OnWeatherChanged(WeatherType _) => RefreshWorld();
        private void OnTrainEnteredHex(HexCoord _) => RefreshWorld();

        public void RefreshWorld()
        {
            if (GameManager.Instance == null) return;
            var world = GameManager.Instance.State.World;
            if (_sky != null) _sky.color = SkyColor;
            if (_nightShade != null) _nightShade.color = NightTint;
            if (_windowShade != null) _windowShade.color = NightTint;
            if (_storageShade != null) _storageShade.color = NightTint;
            if (_sun != null) _sun.SetActive(Daylight > 0.5f);
            if (_moon != null) _moon.SetActive(Daylight <= 0.5f);

            var map = Services.Map;
            TerrainType? terrain = map != null ? map.GetTerrain(world.CurrentHex) : (TerrainType?)null;
            bool matched = false;
            if (_terrains != null)
                foreach (var view in _terrains)
                {
                    bool active = terrain.HasValue && view.Terrain == terrain.Value;
                    if (view.Root != null) { view.Root.SetActive(active); matched |= active; }
                }
            if (_unknownTerrain != null) _unknownTerrain.SetActive(!matched);
            if (_weatherViews != null)
                foreach (var view in _weatherViews)
                    if (view.Root != null) view.Root.SetActive(view.Weather == world.Weather);
            if (_worldLabel != null)
            {
                int minutes = Mathf.FloorToInt(Mathf.Repeat(world.HourOfDay, 24f) * 60f);
                _worldLabel.text = $"Day {world.DayCount:00}   {minutes / 60:00}:{minutes % 60:00}   ·   " +
                    $"{DisplayName(world.Weather)}   ·   {world.OutsideTemperature:0}°C   ·   " +
                    (terrain.HasValue ? DisplayName(terrain.Value) : "Unknown terrain");
            }
        }

        internal static string DisplayName(Enum value) =>
            System.Text.RegularExpressions.Regex.Replace(value.ToString(), "(?<!^)([A-Z])", " $1");

        private bool CanInteract() => isActiveAndEnabled && GameManager.Instance != null &&
            GameManager.Instance.State.CurrentScene == GameSceneId.InteriorCutaway &&
            Services.Director?.IsTransitioning != true;

        public void ClickCurtain()
        {
            if (!CanUseCarriageHotspots()) return;
            if (_curtain != null) _curtain.SetActive(!_curtain.activeSelf);
            Emit("curtain", _curtain != null && _curtain.activeSelf ? "Curtain closed." : "Curtain open. Look outside.");
        }

        public void ClickBed()
        {
            if (CanUseCarriageHotspots()) Emit("bed", "Rest requested.");
        }

        public void ClickStorage()
        {
            if (!CanUseCarriageHotspots()) return;
            SetStorageOpen(true);
            if (_storageExitButton != null) Focus(_storageExitButton);
            Emit("storage", "Entered the supply compartment.");
        }

        public void ExitStorage()
        {
            if (!CanInteract() || _storageRoom == null || !_storageRoom.activeSelf) return;
            SetStorageOpen(false);
            if (_storageButton != null) Focus(_storageButton);
            Emit("storage_exit", "Back in the carriage.");
        }

        private bool CanUseCarriageHotspots() => CanInteract() && (_storageRoom == null || !_storageRoom.activeSelf);

        private void SetStorageOpen(bool open)
        {
            if (_storageRoom != null) _storageRoom.SetActive(open);
            if (_curtainButton != null) _curtainButton.interactable = !open;
            if (_bedButton != null) _bedButton.interactable = !open;
            if (_storageButton != null) _storageButton.interactable = !open;
        }

        private void Emit(string id, string message)
        {
            Report(message);
            HotspotClicked?.Invoke(id);
        }

        private static void Focus(UnityEngine.UI.Button button)
        {
            if (UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(button.gameObject);
        }

        private void Report(string message)
        {
            if (_feedback != null) _feedback.text = message;
            Debug.Log("[Interior] " + message, this);
        }
    }
}

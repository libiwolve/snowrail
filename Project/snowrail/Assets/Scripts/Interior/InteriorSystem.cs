using System;
using System.Collections.Generic;
using Snowrail.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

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

        /// <summary>A window aperture that shows the shared terrain, weather and daylight.</summary>
        [Serializable]
        public struct SceneryWindow
        {
            public UnityEngine.UI.Image Sky;
            public UnityEngine.UI.Image Shade;
            public GameObject Sun;
            public GameObject Moon;
            public GameObject Unknown;
            public TerrainView[] Terrains;
            public WeatherView[] Weathers;
        }

        /// <summary>A clickable object that emits its ID and shows a short message.</summary>
        [Serializable]
        public struct HotspotView
        {
            public string Id;
            public UnityEngine.UI.Button Button;
            public string Message;
        }

        /// <summary>One carriage in train order, front to back.</summary>
        [Serializable]
        public struct CarriageView
        {
            public string Id;
            public string Title;
            public GameObject Root;
            public UnityEngine.UI.Image NightShade;
            public UnityEngine.UI.Button StripButton;
            [Tooltip("Locked until GameState.Train.ReverseLocomotiveUnlocked is true.")]
            public bool RequiresReverseLocomotive;
            public GameObject LockedOverlay;
            public HotspotView[] Hotspots;
            public SceneryWindow[] Windows;
        }

        /// <summary>A bunk shows whichever on-train character the roster assigns to it.</summary>
        [Serializable]
        public struct BunkView
        {
            public UnityEngine.UI.Button Button;
            public GameObject Sleeper;
            public TMP_Text NameLabel;
        }

        public const string GaugeHotspot = "gauge";
        public const string BunkPrefix = "bunk:";
        public const string EmptyBunk = "bunk_empty";

        [Header("Scene and carriage")]
        [SerializeField] private GameObject _cutawayRoot;
        [SerializeField] private CarriageView[] _carriages;
        [SerializeField] private string _defaultCarriageId = "passenger-01";
        [SerializeField] private TMP_Text _carriageLabel;
        [SerializeField] private bool _requireStopped = true;

        [Header("Walking between carriages")]
        [SerializeField] private UnityEngine.UI.Button _previousButton;
        [SerializeField] private UnityEngine.UI.Button _nextButton;
        [SerializeField] private Color _stripCurrent = new Color32(218, 170, 100, 255);
        [SerializeField] private Color _stripOther = new Color32(62, 64, 61, 255);
        [SerializeField] private Color _stripLocked = new Color32(40, 44, 48, 255);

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
        [SerializeField] private BunkView[] _bunks;
        [SerializeField] private UnityEngine.UI.Image _fireGlow;
        [SerializeField] private Color _fireLit = new Color(1f, 0.71f, 0.31f, 0.8f);
        [SerializeField] private Color _fireLow = new Color(1f, 0.71f, 0.31f, 0.12f);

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
        private readonly List<(UnityEngine.UI.Button button, UnityAction action)> _bound =
            new List<(UnityEngine.UI.Button, UnityAction)>();
        private string[] _occupants = Array.Empty<string>();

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
            Bind(_curtainButton, ClickCurtain);
            Bind(_bedButton, ClickBed);
            Bind(_storageButton, ClickStorage);
            Bind(_storageExitButton, ExitStorage);
            Bind(_leaveButton, LeaveCarriage);
            Bind(_previousButton, WalkBackward);
            Bind(_nextButton, WalkForward);
            if (_carriages != null)
                for (int i = 0; i < _carriages.Length; i++)
                {
                    string id = _carriages[i].Id;
                    Bind(_carriages[i].StripButton, () => WalkTo(id));
                    if (_carriages[i].Hotspots == null) continue;
                    foreach (var hotspot in _carriages[i].Hotspots)
                        Bind(hotspot.Button, () => ClickHotspot(hotspot));
                }
            if (_bunks != null)
                for (int i = 0; i < _bunks.Length; i++)
                {
                    int index = i;
                    Bind(_bunks[i].Button, () => ClickBunk(index));
                }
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
            foreach (var (button, action) in _bound)
                if (button != null) button.onClick.RemoveListener(action);
            _bound.Clear();
            if (GameManager.Instance != null) GameManager.Instance.UnregisterSystem(this);
            if (ReferenceEquals(Services.Interior, this)) Services.Unregister<IInteriorSystem>();
            if (_cutawayRoot != null) _cutawayRoot.SetActive(false);
        }

        private void Bind(UnityEngine.UI.Button button, UnityAction action)
        {
            if (button == null) return;
            button.onClick.AddListener(action);
            _bound.Add((button, action));
        }

        private void Register()
        {
            if (GameManager.Instance != null) GameManager.Instance.RegisterSystem(this);
        }

        public void OnRegister(GameManager manager) => Services.Register<IInteriorSystem>(this);

        /// <summary>Carriage IDs in train order, front to back.</summary>
        public IReadOnlyList<string> CarriageIds
        {
            get
            {
                var ids = new List<string>();
                if (_carriages != null) foreach (var c in _carriages) ids.Add(c.Id);
                return ids;
            }
        }

        public void EnterCarriage(string carriageId)
        {
            if (!isActiveAndEnabled || GameManager.Instance == null) return;
            int index = IndexOf(carriageId);
            if (index < 0)
            {
                Report("Unknown carriage: " + carriageId);
                return;
            }
            // Already inside: walking through the gangway does not change scene.
            if (GameManager.Instance.State.CurrentScene == GameSceneId.InteriorCutaway)
            {
                WalkTo(carriageId);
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
                if (_curtain != null) _curtain.SetActive(_curtainInitiallyClosed);
                SetStorageOpen(false);
            }
            ShowCarriage(index);
            RequestScene(GameSceneId.InteriorCutaway);
        }

        public void LeaveCarriage()
        {
            if (!CanInteract()) return;
            RequestScene(GameSceneId.MainMap);
        }

        /// <summary>Walk to another carriage while inside. Blocked by storage, transitions and hidden scenes.</summary>
        public void WalkTo(string carriageId)
        {
            int index = IndexOf(carriageId);
            if (index < 0 || !CanUseCarriageHotspots() || carriageId == CurrentCarriageId) return;
            ShowCarriage(index);
            Report(IsLocked(_carriages[index]) ? _carriages[index].Title + ". The door is frozen shut." : _carriages[index].Title + ".");
            Focus(StepButton());
        }

        public void WalkForward() => Step(1);
        public void WalkBackward() => Step(-1);

        private void Step(int direction)
        {
            int index = IndexOf(CurrentCarriageId) + direction;
            if (_carriages != null && index >= 0 && index < _carriages.Length) WalkTo(_carriages[index].Id);
        }

        private UnityEngine.UI.Button StepButton()
        {
            if (_nextButton != null && _nextButton.gameObject.activeSelf) return _nextButton;
            return _previousButton != null && _previousButton.gameObject.activeSelf ? _previousButton : _leaveButton;
        }

        private int IndexOf(string carriageId)
        {
            if (string.IsNullOrWhiteSpace(carriageId) || _carriages == null) return -1;
            for (int i = 0; i < _carriages.Length; i++)
                if (_carriages[i].Id == carriageId) return i;
            return -1;
        }

        private void ShowCarriage(int index)
        {
            CurrentCarriageId = _carriages[index].Id;
            ApplyCarriage();
        }

        private void ApplyCarriage()
        {
            if (_carriages == null) return;
            int current = IndexOf(CurrentCarriageId);
            for (int i = 0; i < _carriages.Length; i++)
            {
                var carriage = _carriages[i];
                if (carriage.Root != null) carriage.Root.SetActive(i == current);
                bool locked = IsLocked(carriage);
                if (carriage.LockedOverlay != null) carriage.LockedOverlay.SetActive(locked);
                if (carriage.StripButton != null)
                {
                    var image = carriage.StripButton.targetGraphic as UnityEngine.UI.Image;
                    if (image != null) image.color = i == current ? _stripCurrent : locked ? _stripLocked : _stripOther;
                }
            }
            if (current < 0) return;
            if (_carriageLabel != null) _carriageLabel.text = _carriages[current].Title;
            SetStep(_previousButton, current - 1);
            SetStep(_nextButton, current + 1);
            RefreshBunks();
        }

        private void SetStep(UnityEngine.UI.Button button, int index)
        {
            if (button == null) return;
            bool exists = index >= 0 && index < _carriages.Length;
            button.gameObject.SetActive(exists);
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (exists && label != null)
                label.text = button == _previousButton ? "<  " + _carriages[index].Title : _carriages[index].Title + "  >";
        }

        private bool IsLocked(CarriageView carriage) => carriage.RequiresReverseLocomotive &&
            GameManager.Instance != null && !GameManager.Instance.State.Train.ReverseLocomotiveUnlocked;

        private void RequestScene(GameSceneId target)
        {
            var manager = GameManager.Instance;
            if (manager == null || manager.State.CurrentScene == target) return;
            if (Services.Director?.IsTransitioning == true) return;
            if (Services.UI != null) Services.UI.RequestSceneSwitch(target);
            else if (Services.Director != null)
                Services.Director.PlayTransition(manager.State.CurrentScene, target, Color.black, () =>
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
            // A scene change made elsewhere still needs one carriage on screen.
            if (visible && IndexOf(CurrentCarriageId) < 0 && IndexOf(_defaultCarriageId) >= 0)
                CurrentCarriageId = _defaultCarriageId;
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
            var state = GameManager.Instance.State;
            var world = state.World;
            var tint = NightTint;
            if (_nightShade != null) _nightShade.color = tint;
            if (_storageShade != null) _storageShade.color = tint;

            var map = Services.Map;
            TerrainType? terrain = map != null ? map.GetTerrain(world.CurrentHex) : (TerrainType?)null;
            ApplyWindow(new SceneryWindow
            {
                Sky = _sky, Shade = _windowShade, Sun = _sun, Moon = _moon, Unknown = _unknownTerrain,
                Terrains = _terrains, Weathers = _weatherViews
            }, terrain, world.Weather, tint);
            if (_carriages != null)
                foreach (var carriage in _carriages)
                {
                    if (carriage.NightShade != null) carriage.NightShade.color = tint;
                    if (carriage.Windows != null)
                        foreach (var window in carriage.Windows) ApplyWindow(window, terrain, world.Weather, tint);
                }
            if (_fireGlow != null) _fireGlow.color = state.Train.Fuel > 0f ? _fireLit : _fireLow;
            ApplyCarriage();
            if (_worldLabel != null)
            {
                int minutes = Mathf.FloorToInt(Mathf.Repeat(world.HourOfDay, 24f) * 60f);
                _worldLabel.text = $"Day {world.DayCount:00}   {minutes / 60:00}:{minutes % 60:00}   ·   " +
                    $"{DisplayName(world.Weather)}   ·   {world.OutsideTemperature:0}°C   ·   " +
                    (terrain.HasValue ? DisplayName(terrain.Value) : "Unknown terrain");
            }
        }

        private void ApplyWindow(SceneryWindow window, TerrainType? terrain, WeatherType weather, Color tint)
        {
            if (window.Sky != null) window.Sky.color = SkyColor;
            if (window.Shade != null) window.Shade.color = tint;
            if (window.Sun != null) window.Sun.SetActive(Daylight > 0.5f);
            if (window.Moon != null) window.Moon.SetActive(Daylight <= 0.5f);
            bool matched = false;
            if (window.Terrains != null)
                foreach (var view in window.Terrains)
                {
                    bool active = terrain.HasValue && view.Terrain == terrain.Value;
                    if (view.Root != null) { view.Root.SetActive(active); matched |= active; }
                }
            if (window.Unknown != null) window.Unknown.SetActive(!matched);
            if (window.Weathers != null)
                foreach (var view in window.Weathers)
                    if (view.Root != null) view.Root.SetActive(view.Weather == weather);
        }

        /// <summary>Living on-train characters fill bunks in stable ID order; the rest stay empty.</summary>
        private void RefreshBunks()
        {
            if (_bunks == null || GameManager.Instance == null) return;
            var aboard = new List<CharacterState>();
            foreach (var character in GameManager.Instance.State.Characters.Alive())
                if (character.IsOnTrain) aboard.Add(character);
            aboard.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            if (_occupants.Length != _bunks.Length) _occupants = new string[_bunks.Length];
            for (int i = 0; i < _bunks.Length; i++)
            {
                var occupant = i < aboard.Count ? aboard[i] : null;
                _occupants[i] = occupant?.Id;
                if (_bunks[i].Sleeper != null) _bunks[i].Sleeper.SetActive(occupant != null);
                if (_bunks[i].NameLabel != null) _bunks[i].NameLabel.text = occupant != null ? occupant.DisplayName : "Empty bunk";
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

        private void ClickHotspot(HotspotView hotspot)
        {
            if (!CanUseCarriageHotspots()) return;
            int current = IndexOf(CurrentCarriageId);
            if (current >= 0 && IsLocked(_carriages[current]))
            {
                Report("Frozen shut. The reverse locomotive has not been unlocked.");
                return;
            }
            Emit(hotspot.Id, hotspot.Id == GaugeHotspot ? GaugeReading() : hotspot.Message);
        }

        // Reads shared state only; fuel use and repairs belong to Train/T8.
        private static string GaugeReading()
        {
            var state = GameManager.Instance.State;
            return $"Boiler fuel {state.Train.Fuel:0}   ·   Fuel in stores {state.Resources.Fuel:0}   ·   " +
                $"Hull {state.Train.Durability:0}   ·   {DisplayName(state.Train.Motion)}";
        }

        private void ClickBunk(int index)
        {
            if (!CanUseCarriageHotspots()) return;
            RefreshBunks();
            string occupantId = index < _occupants.Length ? _occupants[index] : null;
            var occupant = GameManager.Instance.State.Characters.Get(occupantId);
            if (occupant == null) Emit(EmptyBunk, "An empty bunk. Room for one more survivor.");
            else Emit(BunkPrefix + occupant.Id, $"{occupant.DisplayName} ({DisplayName(occupant.Profession)})   ·   " +
                $"Health {occupant.Health:0}   ·   Warmth {occupant.BodyTemperature:0}");
        }

        private bool CanUseCarriageHotspots() => CanInteract() && (_storageRoom == null || !_storageRoom.activeSelf);

        private void SetStorageOpen(bool open)
        {
            if (_storageRoom != null) _storageRoom.SetActive(open);
            if (_curtainButton != null) _curtainButton.interactable = !open;
            if (_bedButton != null) _bedButton.interactable = !open;
            if (_storageButton != null) _storageButton.interactable = !open;
            if (_previousButton != null) _previousButton.interactable = !open;
            if (_nextButton != null) _nextButton.interactable = !open;
            if (_carriages != null)
                foreach (var carriage in _carriages)
                    if (carriage.StripButton != null) carriage.StripButton.interactable = !open;
        }

        private void Emit(string id, string message)
        {
            Report(message);
            HotspotClicked?.Invoke(id);
        }

        private static void Focus(UnityEngine.UI.Button button)
        {
            if (button != null && UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(button.gameObject);
        }

        private void Report(string message)
        {
            if (_feedback != null) _feedback.text = message;
            Debug.Log("[Interior] " + message, this);
        }
    }
}

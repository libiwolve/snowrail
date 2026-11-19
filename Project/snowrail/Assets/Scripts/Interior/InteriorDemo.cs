using System;
using Snowrail.Core;
using TMPro;
using UnityEngine;

namespace Snowrail.Interior
{
    /// <summary>Isolated T3 test scene only. Remove this when integrating with T1/T6/T7.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class InteriorDemo : MonoBehaviour, IMapSystem
    {
        [SerializeField] private InteriorSystem _interior;
        [SerializeField] private GameObject _mainMap;
        [SerializeField] private UnityEngine.UI.Button _enterButton;
        [SerializeField] private UnityEngine.UI.Image _mapSky;
        [SerializeField] private UnityEngine.UI.Image _mapShade;
        [SerializeField] private TMP_Text _mapWorldLabel;
        [SerializeField] private TMP_Text _mapTerrainLabel;
        [SerializeField] private InteriorSystem.TerrainView[] _mapScenery;
        [SerializeField] private string _carriageId = "passenger-01";
        [SerializeField] private TerrainType[] _route = { TerrainType.Snowfield, TerrainType.Mountain, TerrainType.Forest };
        [SerializeField] private float _noonHour = 12f;
        [SerializeField] private float _midnightHour = 0f;
        [SerializeField] private GameObject _worldControls;
        [Tooltip("Adds two on-train NPCs when no character system has populated the roster.")]
        [SerializeField] private bool _seedCrew = true;

        public string SystemName => "InteriorDemoMap";

        private void OnEnable()
        {
            if (_interior != null) _interior.SceneSwitchRequested += RequestScene;
            GameEvents.SceneChanged += OnSceneChanged;
            GameEvents.WorldChanged += OnWorldChanged;
            GameEvents.TimeAdvanced += OnTimeAdvanced;
        }

        private void Start()
        {
            if (Services.Map == null) GameManager.Instance.RegisterSystem(this);
            if (_seedCrew && GameManager.Instance.State.Characters.Count == 0) SeedCrew();
            if (GameManager.Instance.State.CurrentScene == GameSceneId.Boot)
                GameManager.Instance.SetScene(GameSceneId.MainMap);
            Refresh();
        }

        private void OnDisable()
        {
            if (_interior != null) _interior.SceneSwitchRequested -= RequestScene;
            GameEvents.SceneChanged -= OnSceneChanged;
            GameEvents.WorldChanged -= OnWorldChanged;
            GameEvents.TimeAdvanced -= OnTimeAdvanced;
            if (GameManager.Instance != null) GameManager.Instance.UnregisterSystem(this);
            if (ReferenceEquals(Services.Map, this)) Services.Unregister<IMapSystem>();
        }

        public void OnRegister(GameManager manager) => Services.Register<IMapSystem>(this);
        public void OnSceneChanged(GameSceneId from, GameSceneId to) => Refresh();
        private void OnWorldChanged(WorldState _) => Refresh();
        private void OnTimeAdvanced(int day, float hour) => Refresh();
        private void RequestScene(GameSceneId target) => GameManager.Instance.SetScene(target);
        public void Enter() => Services.Interior?.EnterCarriage(_carriageId);

        // These explicit demo controls mutate the real shared state, then publish its change.
        public void SetNoon() => SetHour(_noonHour);
        public void SetMidnight() => SetHour(_midnightHour);
        public void ToggleWorldControls()
        {
            if (_worldControls != null) _worldControls.SetActive(!_worldControls.activeSelf);
        }
        private void SetHour(float hour)
        {
            var world = GameManager.Instance.State.World;
            world.TotalMinutes = (world.DayCount - 1) * 1440 + Mathf.RoundToInt(Mathf.Repeat(hour, 24f) * 60f);
            GameEvents.RaiseWorldChanged(world);
        }

        public void NextWeather()
        {
            var world = GameManager.Instance.State.World;
            world.Weather = (WeatherType)(((int)world.Weather + 1) % Enum.GetValues(typeof(WeatherType)).Length);
            GameEvents.RaiseWorldChanged(world);
        }

        public void ToggleReverseLocomotive()
        {
            var state = GameManager.Instance.State;
            state.Train.ReverseLocomotiveUnlocked = !state.Train.ReverseLocomotiveUnlocked;
            // No train-state event exists yet; WorldChanged makes the cutaway re-read it.
            GameEvents.RaiseWorldChanged(state.World);
        }

        // Names follow the earlier prototype's NPC list. Character creation will replace this.
        private static void SeedCrew()
        {
            var roster = GameManager.Instance.State.Characters;
            roster.Add(new CharacterState("npc-qiang", "Qiang the Stoker", Profession.Mechanic,
                80f, 70f, 70f, 36f, 4f, 50f, true, 4));
            roster.Add(new CharacterState("npc-veteran", "The Veteran", Profession.Guard,
                65f, 55f, 60f, 35f, 6f, 40f, true, 6));
        }

        public void NextTerrain()
        {
            if (_route == null || _route.Length == 0) return;
            var world = GameManager.Instance.State.World;
            world.CurrentHex = new HexCoord((world.CurrentHex.Q + 1) % _route.Length, 0);
            GameEvents.RaiseWorldChanged(world);
            GameEvents.RaiseTrainEnteredHex(world.CurrentHex);
        }

        private void Refresh()
        {
            if (GameManager.Instance == null) return;
            var state = GameManager.Instance.State;
            bool entering = _mainMap != null && !_mainMap.activeSelf && state.CurrentScene == GameSceneId.MainMap;
            if (_mainMap != null) _mainMap.SetActive(state.CurrentScene == GameSceneId.MainMap);
            if (entering && _enterButton != null && UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(_enterButton.gameObject);
            var world = state.World;
            if (_mapSky != null && _interior != null) _mapSky.color = _interior.SkyColor;
            if (_mapShade != null && _interior != null) _mapShade.color = _interior.NightTint;
            var terrain = Services.Map?.GetTerrain(world.CurrentHex);
            if (_mapTerrainLabel != null) _mapTerrainLabel.text = "CURRENT HEX " + world.CurrentHex + " / " + terrain;
            if (_mapScenery != null)
                foreach (var view in _mapScenery)
                    if (view.Root != null) view.Root.SetActive(view.Terrain == terrain);
            if (_mapWorldLabel != null)
            {
                int minutes = Mathf.FloorToInt(world.HourOfDay * 60f) % 1440;
                _mapWorldLabel.text = $"Day {world.DayCount:00}   {minutes / 60:00}:{minutes % 60:00}   ·   " +
                    $"{InteriorSystem.DisplayName(world.Weather)}   ·   {world.OutsideTemperature:0}°C";
            }
        }

        // A three-stop fixture, registered only if the actual map system is absent.
        public TerrainType GetTerrain(HexCoord hex) => _route != null && _route.Length > 0
            ? _route[((hex.Q % _route.Length) + _route.Length) % _route.Length] : TerrainType.Snowfield;
        public RegionType GetRegion(HexCoord hex) => RegionType.Wilderness;
        public bool IsExplored(HexCoord hex) => true;
        public void RevealAround(HexCoord center, int radius) { }
        public bool TryGetWorldPosition(HexCoord hex, out float x, out float y, out float z)
        { x = hex.Q; y = 0; z = hex.R; return true; }

        // This interior-only fixture has no generated map resource layer.
        public int GetResources(HexCoord hex) => 0;
        public string[] ResourceIds => Array.Empty<string>();
        public int ResourceIndexOf(string resourceId) => -1;
        public bool HasResource(HexCoord hex, string resourceId) => false;
        public int GetResourceAmount(HexCoord hex, string resourceId) => 0;
    }
}

// =============================================================================
//  Interior3DSystem.cs — Walk-through 3D carriages; implements IInteriorSystem
//  Owner: Interior3D.
//
//  The carriages sit end to end along Z with no roofs; the camera follows the
//  player from above at 55° (art bible main-scene angle). Walking between
//  carriages is just walking — no menus.
//
//  Contract (same as the 2D cutaway, so other systems don't care which is used):
//    EnterCarriage(id)  — places the player in that carriage.
//    LeaveCarriage()    — asks the scene flow to return to the main map.
//    HotspotClicked(id) — raised when the player uses an Interactable3D.
//  Hotspot IDs: firebox, gauge, coal, curtain, bed, storage, stove,
//  bunk:<characterId> / bunk_empty, reverse_controls. "exit" leaves the train.
//
//  Built by Tools/Snowrail → Build 3D Interior (Interior3DBuilder).
// =============================================================================
using System;
using System.Collections.Generic;
using Snowrail.Core;
using TMPro;
using UnityEngine;

namespace Snowrail.Interior3D
{
    public sealed class Interior3DSystem : MonoBehaviour, IInteriorSystem
    {
        [Serializable]
        public struct Carriage
        {
            public string Id;
            public string Title;
            public Transform Spawn;
            [Tooltip("World Z range this carriage covers; the player's Z decides the current carriage.")]
            public float ZMin, ZMax;
            [Tooltip("Blocks the door into this carriage while it is locked.")]
            public GameObject LockedDoor;
            public bool RequiresReverseLocomotive;
        }

        public const string ExitHotspot = "exit";
        public const string GaugeHotspot = "gauge";
        public const string BunkPrefix = "bunk:";
        public const string EmptyBunk = "bunk_empty";

        [SerializeField] private PlayerWalker _player;
        [SerializeField] private Camera _camera;
        [SerializeField] private Vector3 _cameraOffset = new Vector3(0f, 9f, -6.3f);
        [SerializeField] private string _defaultCarriageId = "passenger-01";
        [SerializeField] private Carriage[] _carriages = Array.Empty<Carriage>();

        [Header("NPCs")]
        [SerializeField, Tooltip("Where on-train characters stand, filled in roster order.")]
        private Transform[] _bunkSlots = Array.Empty<Transform>();
        [SerializeField] private Material _npcMaterial;

        [Header("UI")]
        [SerializeField] private TMP_Text _locationLabel;
        [SerializeField] private TMP_Text _promptLabel;
        [SerializeField] private TMP_Text _messageLabel;
        [SerializeField] private float _messageSeconds = 5f;

        public event Action<string> HotspotClicked;

        public string SystemName => "Interior3D";
        public string CurrentCarriageId { get; private set; }

        private readonly List<GameObject> _npcs = new List<GameObject>();
        private float _messageHideAt;

        // ------------------------------------------------------------ lifecycle

        private void Start()
        {
            var manager = GameManager.Instance;
            if (manager != null)
            {
                manager.RegisterSystem(this);
                // Opening this scene directly (or arriving by scene load) means we are inside.
                if (manager.State.CurrentScene != GameSceneId.InteriorCutaway) manager.SetScene(GameSceneId.InteriorCutaway);
            }
            SpawnNpcs();
            EnterCarriage(_defaultCarriageId);
        }

        private void OnDisable()
        {
            if (GameManager.Instance != null) GameManager.Instance.UnregisterSystem(this);
            if (ReferenceEquals(Services.Interior, this)) Services.Unregister<IInteriorSystem>();
        }

        public void OnRegister(GameManager manager) => Services.Register<IInteriorSystem>(this);
        public void OnSceneChanged(GameSceneId from, GameSceneId to) { }

        private void LateUpdate()
        {
            if (_player == null) return;
            if (_camera != null) _camera.transform.position = _player.transform.position + _cameraOffset;

            int index = IndexAtZ(_player.transform.position.z);
            if (index >= 0 && _carriages[index].Id != CurrentCarriageId) SetCurrent(index);

            foreach (var carriage in _carriages)
                if (carriage.LockedDoor != null && carriage.LockedDoor.activeSelf != IsLocked(carriage))
                    carriage.LockedDoor.SetActive(IsLocked(carriage));

            var target = _player.Current;
            if (_promptLabel != null)
                _promptLabel.text = target == null ? "" : $"<b>E</b>  {target.Verb}  ·  {target.Label}";
            if (_messageLabel != null && _messageLabel.text.Length > 0 && Time.time >= _messageHideAt)
                _messageLabel.text = "";
        }

        // -------------------------------------------------------- IInteriorSystem

        public void EnterCarriage(string carriageId)
        {
            int index = IndexOf(carriageId);
            if (index < 0) { Report("Unknown carriage: " + carriageId); return; }
            if (IsLocked(_carriages[index])) { Report(_carriages[index].Title + ". The door is frozen shut."); return; }

            var spawn = _carriages[index].Spawn;
            if (_player != null && spawn != null) _player.Warp(spawn.position, spawn.rotation);
            SetCurrent(index);
        }

        public void LeaveCarriage()
        {
            var manager = GameManager.Instance;
            if (manager == null) return;
            if (Services.UI != null) Services.UI.RequestSceneSwitch(GameSceneId.MainMap);
            else Report("Leaving needs Services.UI (scene flow) to load the map.");
        }

        // ---------------------------------------------------------- interaction

        /// <summary>Use an interactable: show its text and raise HotspotClicked. Called by PlayerWalker on E.</summary>
        public void Interact(Interactable3D target)
        {
            if (target == null) return;
            if (target.RequiresReverseLocomotive && !ReverseUnlocked())
            {
                Report(target.Label + " is frozen solid.");
                return;
            }
            if (target.HotspotId == ExitHotspot)
            {
                LeaveCarriage();
                return;
            }
            if (target.Toggles != null) target.Toggles.SetActive(!target.Toggles.activeSelf);

            Report(MessageFor(target));
            HotspotClicked?.Invoke(target.HotspotId);
        }

        private string MessageFor(Interactable3D target)
        {
            var state = GameManager.Instance != null ? GameManager.Instance.State : null;
            if (state == null) return target.Message;

            if (target.HotspotId == GaugeHotspot)
                return $"Boiler fuel {state.Train.Fuel:0}  ·  Fuel in stores {state.Resources.Fuel:0}  ·  " +
                       $"Hull {state.Train.Durability:0}  ·  {state.Train.Motion}";

            if (target.HotspotId.StartsWith(BunkPrefix))
            {
                var who = state.Characters.Get(target.HotspotId.Substring(BunkPrefix.Length));
                if (who != null)
                    return $"{who.DisplayName}: \"{Greeting(who.Id)}\"  ·  {who.Profession}  ·  " +
                           $"Health {who.Health:0}  ·  Warmth {who.BodyTemperature:0}";
            }
            return target.Message;
        }

        // shortcut: placeholder small talk until a dialogue system exists.
        private static readonly string[] Greetings =
        {
            "Cold one tonight.", "Keep the stove going, would you?", "Any word from the front car?", "I can't sleep with that wind."
        };

        private static string Greeting(string id) => Greetings[Mathf.Abs(id.GetHashCode()) % Greetings.Length];

        // ----------------------------------------------------------------- NPCs

        // On-train living characters stand at the bunk slots; empty slots become "bunk_empty".
        private void SpawnNpcs()
        {
            foreach (var npc in _npcs) if (npc != null) Destroy(npc);
            _npcs.Clear();

            var crew = new List<CharacterState>();
            if (GameManager.Instance != null)
                foreach (var c in GameManager.Instance.State.Characters.Alive())
                    if (c.IsOnTrain) crew.Add(c);
            crew.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));

            for (int i = 0; i < _bunkSlots.Length; i++)
            {
                if (_bunkSlots[i] == null) continue;
                var who = i < crew.Count ? crew[i] : null;
                GameObject go;
                if (who != null)
                {
                    go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    go.name = "NPC_" + who.Id;
                    go.transform.localScale = new Vector3(0.7f, 0.85f, 0.7f);
                    if (_npcMaterial != null) go.GetComponent<MeshRenderer>().sharedMaterial = _npcMaterial;
                }
                else go = new GameObject("EmptyBunk");

                go.transform.SetParent(_bunkSlots[i], false);
                go.transform.localPosition = who != null ? Vector3.up * 0.85f : Vector3.zero;

                var item = go.AddComponent<Interactable3D>();
                item.HotspotId = who != null ? BunkPrefix + who.Id : EmptyBunk;
                item.Label = who != null ? who.DisplayName : "Empty bunk";
                item.Verb = who != null ? "Talk" : "Inspect";
                item.Message = "An empty bunk. Room for one more survivor.";
                item.Radius = 1.4f;
                _npcs.Add(go);
            }
        }

        // -------------------------------------------------------------- helpers

        private void SetCurrent(int index)
        {
            CurrentCarriageId = _carriages[index].Id;
            if (_locationLabel != null) _locationLabel.text = _carriages[index].Title;
        }

        private void Report(string message)
        {
            Debug.Log("[Interior3D] " + message);
            if (_messageLabel == null) return;
            _messageLabel.text = message;
            _messageHideAt = Time.time + _messageSeconds;
        }

        private int IndexOf(string id)
        {
            for (int i = 0; i < _carriages.Length; i++) if (_carriages[i].Id == id) return i;
            return -1;
        }

        private int IndexAtZ(float z)
        {
            for (int i = 0; i < _carriages.Length; i++)
                if (z >= _carriages[i].ZMin && z <= _carriages[i].ZMax) return i;
            return -1;
        }

        private static bool ReverseUnlocked() =>
            GameManager.Instance != null && GameManager.Instance.State.Train.ReverseLocomotiveUnlocked;

        private static bool IsLocked(Carriage carriage) => carriage.RequiresReverseLocomotive && !ReverseUnlocked();
    }
}

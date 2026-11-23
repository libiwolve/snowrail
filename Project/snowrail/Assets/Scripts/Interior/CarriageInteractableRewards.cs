// =============================================================================
//  CarriageInteractableRewards.cs — Turns hotspot clicks into hand cards
//  Owner: Interior (a consumer of IInteriorSystem.HotspotClicked).
//
//  Put one in the scene next to InteriorSystem and list the CarriageInteractable
//  assets it should honour. Clicking a matching hotspot adds that asset's
//  Rewards to Services.Hand. Hotspots with no matching asset are ignored.
// =============================================================================
using System.Collections.Generic;
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Interior
{
    // Runs after InteriorSystem.Start, which is where it registers with Services.
    [DefaultExecutionOrder(100)]
    public sealed class CarriageInteractableRewards : MonoBehaviour
    {
        [SerializeField] private CarriageInteractable[] _interactables;

        // shortcut: cooldowns use real time and reset on scene load; move to GameState once the game clock drives cooking.
        private readonly Dictionary<string, float> _readyAt = new Dictionary<string, float>();
        private IInteriorSystem _interior;
        private bool _started;

        private void Start()
        {
            _started = true;
            Subscribe();
        }

        private void OnEnable()
        {
            if (_started) Subscribe();
        }

        private void OnDisable()
        {
            if (_interior != null) _interior.HotspotClicked -= OnHotspotClicked;
            _interior = null;
        }

        private void Subscribe()
        {
            _interior = Services.Interior;
            if (_interior == null)
            {
                Debug.LogWarning("[Interior] No IInteriorSystem registered; carriage interactables will not give cards.");
                return;
            }
            _interior.HotspotClicked += OnHotspotClicked;
        }

        private void OnHotspotClicked(string hotspotId)
        {
            var interactable = Find(hotspotId);
            if (interactable == null) return;

            if (_readyAt.TryGetValue(hotspotId, out float readyAt) && Time.time < readyAt)
            {
                Debug.Log($"[Interior] {hotspotId} not ready for another {readyAt - Time.time:0}s.");
                return;
            }

            // Retired: main's event system owns card rewards (EventSystem.GrantCards), and IHandCardSystem.Add is gone.
            // This old prototype no longer gives cards; it only stays so the two prototype scenes keep their script.
            Debug.Log($"[Interior] {hotspotId} clicked; carriage rewards are retired, cards come from the event system.");
            _readyAt[hotspotId] = Time.time + interactable.CooldownSeconds;
        }

        private CarriageInteractable Find(string hotspotId)
        {
            if (_interactables == null) return null;
            foreach (var interactable in _interactables)
                if (interactable != null && interactable.HotspotId == hotspotId) return interactable;
            return null;
        }
    }
}

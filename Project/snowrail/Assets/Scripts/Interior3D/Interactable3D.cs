// =============================================================================
//  Interactable3D.cs — Something in a 3D carriage the player can walk up to and use
//  Owner: Interior3D.
//
//  When the player is within Radius, a prompt shows ("E  Cook · Stove").
//  Pressing E makes Interior3DSystem show Message and raise
//  IInteriorSystem.HotspotClicked(HotspotId) — the same IDs the 2D cutaway uses,
//  so consumers such as CarriageInteractableRewards work unchanged.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Interior3D
{
    public class Interactable3D : MonoBehaviour
    {
        /// <summary>Every enabled interactable, so the player can find the nearest without scene searches.</summary>
        public static readonly List<Interactable3D> All = new List<Interactable3D>();

        [Tooltip("Hotspot ID raised through HotspotClicked, e.g. stove / firebox / bunk:<characterId>. \"exit\" leaves the train.")]
        public string HotspotId;

        [Tooltip("Name shown on the prompt, e.g. Stove.")]
        public string Label;

        [Tooltip("Verb shown on the prompt, e.g. Cook / Talk / Inspect.")]
        public string Verb = "Inspect";

        [TextArea(1, 3)]
        [Tooltip("Shown when used. NPCs and the gauge build their text at runtime instead.")]
        public string Message;

        [Tooltip("Optional object switched on/off on each use (e.g. a curtain).")]
        public GameObject Toggles;

        [Tooltip("Locked until GameState.Train.ReverseLocomotiveUnlocked is true.")]
        public bool RequiresReverseLocomotive;

        [Tooltip("How close the player must be, in metres.")]
        public float Radius = 1.8f;

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);
    }
}

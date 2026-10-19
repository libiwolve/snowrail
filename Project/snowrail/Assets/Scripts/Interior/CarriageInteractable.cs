// =============================================================================
//  CarriageInteractable.cs — What a carriage hotspot gives the player (designer data)
//  Owner: Interior.
//
//  One asset per interactable, matched to a hotspot by ID (e.g. "stove", "firebox").
//  CarriageInteractableRewards listens for clicks and hands out the cards below.
//
//  Usage: Project → right-click → Create → Snowrail → Carriage Interactable.
//         Store the resulting .asset in Assets/Data/Interactables/.
// =============================================================================
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Interior
{
    [CreateAssetMenu(fileName = "Interactable_", menuName = "Snowrail/Carriage Interactable", order = 1)]
    public class CarriageInteractable : ScriptableObject
    {
        [Tooltip("Hotspot ID emitted by InteriorSystem.HotspotClicked, e.g. stove / firebox / coal.")]
        public string HotspotId;

        [Tooltip("Cards added to the hand on each use. Repeat an entry to give several copies.")]
        public CardData[] Rewards;

        [Tooltip("Seconds before it can be used again. 0 = no limit.")]
        public float CooldownSeconds = 30f;
    }
}

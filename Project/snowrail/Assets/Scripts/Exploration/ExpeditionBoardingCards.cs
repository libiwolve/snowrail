using System.Linq;
using Snowrail.Core;
using Snowrail.Events;
using Snowrail.UI;
using UnityEngine;

namespace Snowrail.Exploration
{
    // Scene adapter: the event owns the choice; exploration owns whether boarding is legal.
    [DisallowMultipleComponent]
    public sealed class ExpeditionBoardingCards : MonoBehaviour
    {
        ExplorationSystem exploration;
        EventSystem events;
        string pendingEvent, boardingOffer;
        ExpeditionAreaProfile Profile => ExpeditionContextSlot.ActiveProfile;
        string BoardingNode => GetComponent<ExplorationGraph>()?.BoardingNodeId;

        void Update()
        {
            if (!exploration) exploration = GetComponent<ExplorationSystem>();
            if (!events)
            {
                events = EventSystem.Instance;
                if (events) events.ChainFinished += Finished;
            }
            if (!exploration || !events || !Profile || !exploration.IsExploring) return;
            if (!exploration.BoardingLocationReady)
            {
                pendingEvent = null;
                if (!string.IsNullOrEmpty(boardingOffer)) events.Abandon(boardingOffer);
                boardingOffer = null;
                return;
            }
            if (!string.IsNullOrEmpty(pendingEvent))
            {
                // ChainFinished runs inside Confirm; close on the next frame, after UI refresh.
                var table = FindObjectOfType<EventTableView>();
                if (table && table.ShownInstanceId == pendingEvent)
                    table.GetComponentInParent<EventTableWindowView>()?.Close();
                if (!exploration.CanBoardNow || Services.Director == null || Services.Director.IsTransitioning) return;
                pendingEvent = null;
                ClearOffer();
                GetComponent<ExpeditionStationEntry>().Board();
                return;
            }
            if (!exploration.CanBoardNow || string.IsNullOrEmpty(Profile.boardingStoryId)) return;
            // An existing station investigation already includes its boarding action.
            if (events.ActiveEvents.Any(e => e.Status != EventStatus.Resolved && Matches(e.SourceNodeId))) return;
            boardingOffer = events.Publish(Profile.boardingStoryId, "boarding/" + BoardingNode, 0);
        }

        bool Matches(string source) => Profile && (source == BoardingNode ||
            (!string.IsNullOrEmpty(source) && source.EndsWith("/" + BoardingNode, System.StringComparison.Ordinal)));

        void Finished(string instance)
        {
            if (!exploration || !exploration.BoardingLocationReady || !Profile) return;
            var snapshot = events.ActiveEvents.FirstOrDefault(e => e.InstanceId == instance);
            if (snapshot == null || !Matches(snapshot.SourceNodeId)) return;
            var last = events.GetView(instance)?.History.LastOrDefault();
            if (last == null || !last.Placements.Any(p => p.CardDataId == Profile.boardingActionCardId)) return;
            // Abandon also sends ChainFinished: only a successfully taken terminal exit counts.
            if (string.IsNullOrEmpty(last.TakenExitLabel)) return;
            pendingEvent = instance;
        }

        void OnDestroy()
        {
            if (events) events.ChainFinished -= Finished;
            ClearOffer();
        }

        void ClearOffer()
        {
            if (events && !string.IsNullOrEmpty(boardingOffer)) events.Abandon(boardingOffer);
            boardingOffer = null;
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using Snowrail.Core;
using Snowrail.Events;
using Snowrail.UI;
using UnityEngine;

namespace Snowrail.Exploration
{
    // Map adapter: actual rewards per event instance, presented at ChainFinished.
    // Events remains the only owner of choices, granting and settlement.
    [DisallowMultipleComponent]
    public sealed class ExpeditionRewardFeedback : MonoBehaviour
    {
        sealed class Receipt
        {
            public string instance, location;
            public readonly HashSet<CardInstance> candidates = new HashSet<CardInstance>();
            public readonly HashSet<CardInstance> acquired = new HashSet<CardInstance>();
            public readonly List<CardData> cards = new List<CardData>();
            public List<EventChainCardPose> history;
        }
        ExplorationSystem exploration;
        RewardSummaryStyle style;
        Snowrail.Events.EventSystem events;
        readonly Dictionary<string,Receipt> receipts = new Dictionary<string,Receipt>();
        readonly HashSet<string> finished = new HashSet<string>();
        readonly Queue<Receipt> pending = new Queue<Receipt>();
        RewardReceiptView view;
        EventChainFinishView chain;
        bool timeHeld;
        public int PresentedCount { get; private set; }
        public bool IsPresenting => view || chain || pending.Count>0;

        public void Bind(ExplorationSystem system,RewardSummaryStyle config)
        { exploration=system;style=config; }

        void Update()
        {
            if(!exploration || !style)return;
            if(!exploration.IsExploring){Clear();return;}
            if(!events)
            {
                events=Snowrail.Events.EventSystem.Instance;
                if(events){events.Changed+=Observe;events.ChainFinished+=Finished;Observe();}
            }
            if(!view && !chain && pending.Count>0)Present(pending.Dequeue());
        }

        static bool Matches(string source,string node) => source==node ||
            (source!=null && source.EndsWith("/"+node,System.StringComparison.Ordinal));

        Receipt GetReceipt(IEventSnapshot snapshot)
        {
            if(snapshot==null || finished.Contains(snapshot.InstanceId))return null;
            // A transport choice has no investigation rewards or receipt to confirm.
            if(snapshot.SourceNodeId != null && snapshot.SourceNodeId.StartsWith("boarding/",System.StringComparison.Ordinal))return null;
            if(receipts.TryGetValue(snapshot.InstanceId,out var existing))return existing;
            var profile=ExpeditionContextSlot.Station?.Profile;
            if(!profile)return null;
            var place=profile.nodes.FirstOrDefault(n=>Matches(snapshot.SourceNodeId,n.id));
            if(place==null)return null;
            var result=new Receipt{instance=snapshot.InstanceId,location=place.label};
            // Copy the title; never cache the mutable event snapshot.
            receipts.Add(result.instance,result);return result;
        }

        static void Collect(Receipt receipt)
        {
            foreach(var card in receipt.candidates)
            {
                if(receipt.acquired.Contains(card) || card.Zone!=CardZone.Hand || !card.Data || Services.Hand==null)continue;
                var hand=Services.Hand.GetHandList(card.OwnerCharacterId);
                if(hand!=null && hand.Contains(card)){receipt.acquired.Add(card);receipt.cards.Add(card.Data);}
            }
        }

        void Observe()
        {
            if(!isActiveAndEnabled || !exploration || !exploration.IsExploring)return;
            foreach(var receipt in receipts.Values)Collect(receipt);
            var focus=events.Focused;
            var current=GetReceipt(focus);
            if(current==null)return;
            var graph=events.GetView(focus.InstanceId);
            var table=events.GetTableCards(focus.InstanceId);
            if(graph==null || graph.Kind!=ModuleKind.Settlement || table==null)return;
            for(int i=0;i<table.Offers.Count && i<table.OfferSources.Count;i++)
            {
                int source=table.OfferSources[i];var card=table.Offers[i];
                if(source>=0 && source<graph.Offers.Count && graph.Offers[source].Kind==SettlementKind.Reward &&
                    card!=null && card.Zone==CardZone.Pickable)current.candidates.Add(card);
            }
        }

        void Finished(string instance)
        {
            if(!isActiveAndEnabled || !exploration || !exploration.IsExploring || finished.Contains(instance))return;
            if(!receipts.TryGetValue(instance,out var receipt))
                receipt=GetReceipt(events.ActiveEvents.FirstOrDefault(s=>s.InstanceId==instance));
            if(receipt==null)return;
            var table=FindObjectOfType<EventTableView>();
            if(table && table.ShownInstanceId!=instance)table=null;
            if(events.SkipsRewardSummary(instance))
            {
                finished.Add(instance); receipts.Remove(instance);
                if(table) table.GetComponentInParent<EventTableWindowView>()?.Close();
                return;
            }
            receipt.history=EventChainFinishView.Capture(events.GetView(instance),events.LookupCard,table);
            // Final ChainFinished can precede Changed: read the moved card instances now.
            Collect(receipt);finished.Add(instance);receipts.Remove(instance);
            var boardingCard=ExpeditionContextSlot.Station?.Profile.boardingActionCardId;
            var last=events.GetView(instance)?.History.LastOrDefault();
            if(receipt.cards.Count==0 && !string.IsNullOrEmpty(boardingCard) && last!=null &&
                !string.IsNullOrEmpty(last.TakenExitLabel) && last.Placements.Any(p=>p.CardDataId==boardingCard))return;
            pending.Enqueue(receipt);
            HoldTime(true);
        }

        void Present(Receipt receipt)
        {
            var table=FindObjectOfType<EventTableView>();
            if(table && table.ShownInstanceId==receipt.instance)
                table.GetComponentInParent<EventTableWindowView>()?.Close();
            var finish=new GameObject("事件经历收拢",typeof(RectTransform));finish.transform.SetParent(transform,false);
            chain=finish.AddComponent<EventChainFinishView>();
            chain.Play(receipt.history,style,()=>{chain=null;PresentRewards(receipt);});
        }

        void PresentRewards(Receipt receipt)
        {
            var go=new GameObject("本次调查收获",typeof(RectTransform));go.transform.SetParent(transform,false);
            view=go.AddComponent<RewardReceiptView>();PresentedCount+=receipt.cards.Count;
            view.Show(receipt.location,receipt.cards.ToArray(),style,()=>{
                var table=FindObjectOfType<EventTableView>();
                if(table && table.ShownInstanceId==receipt.instance && !events.InChain)
                    table.GetComponentInParent<EventTableWindowView>()?.Close();
                view=null;
                if(pending.Count==0)HoldTime(false);
            });
        }

        void HoldTime(bool held)
        {
            if(timeHeld==held)return;
            timeHeld=held;GameManager.Instance?.SetTimePause(held,"expedition-receipt");
        }
        void Clear()
        {
            receipts.Clear();pending.Clear();finished.Clear();
            if(chain)Destroy(chain.gameObject);chain=null;
            if(view)Destroy(view.gameObject);view=null;HoldTime(false);
        }
        void OnDisable()
        {
            if(events){events.Changed-=Observe;events.ChainFinished-=Finished;}events=null;Clear();
        }
        void OnDestroy()=>Clear();
    }
}

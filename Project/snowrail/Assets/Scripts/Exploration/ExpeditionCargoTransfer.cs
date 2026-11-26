using System.Collections.Generic;
using System.Linq;
using Snowrail.Core;
namespace Snowrail.Exploration
{
    public static class ExpeditionCargoTransfer
    {
        public static bool TryUnload(out string reason)
        {
            reason=null;
            var state=GameManager.Instance?.State; var hand=Services.Hand;
            if(state==null || hand==null){reason="物品尚未准备好。";return false;}
            string owner=state.ControlledCharacterId;
            var held=hand.GetHandList(owner);var equipped=hand.GetBackpackList(owner);
            var cargo=state.Facilities.Warehouse;
            var transfers=new List<KeyValuePair<CardInstance,List<CardInstance>>>();
            foreach(var bag in held.Where(c=>c?.Contents!=null))
                foreach(var item in bag.Contents.Cards)transfers.Add(new KeyValuePair<CardInstance,List<CardInstance>>(item,bag.Contents.Cards));
            foreach(var list in new[]{held,equipped})if(list!=null)
                foreach(var item in list)if(item?.Data && item.Data.ExcludeFromPortableContainers)
                    transfers.Add(new KeyValuePair<CardInstance,List<CardInstance>>(item,list));
            if(cargo.Capacity>0 && cargo.Cards.Count+transfers.Count>cargo.Capacity)
            {reason="列车仓库放不下这批行李，请先整理仓库；物品仍留在原处。";return false;}
            if(transfers.Any(t=>t.Key==null || cargo.Cards.Contains(t.Key) || !cargo.AllowedKinds.Contains(t.Key.Kind)))
            {reason="有物品无法入库，暂未移动行李。";return false;}
            foreach(var pair in transfers)
                if(!hand.Move(pair.Key,pair.Value,cargo.Cards,CardZone.Storage))throw new System.InvalidOperationException(hand.LastFailure);
            Snowrail.Facilities.FacilitySystem.Instance?.NotifyChanged(cargo);
            return true;
        }
    }
}

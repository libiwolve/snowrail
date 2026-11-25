using System.Linq;
using Snowrail.Core;
namespace Snowrail.Cards
{
    public static class CardContainerTransfer
    {
        public static string Store(WarehouseState storage, CardInstance bag, string owner, CardInstance card)
        {
            var hand = Services.Hand;
            if(storage == null || hand == null || card?.Data == null) return "物品或容器尚未准备好。";
            if(card.Data.Container) return "包不能放进另一个容器。";
            if(card.Kind != CardKind.Item && card.Kind != CardKind.Equipment) return "只能存放物品和装备。";
            if(bag != null)
            {
                if(!hand.GetHandList(owner).Contains(bag)) return "值勤包已经不在手里。";
                if(card.Data.ExcludeFromPortableContainers) return card.DisplayName + "太长，装不进包里。";
                if(!bag.Data.Container.AllowedKinds.Contains(card.Kind)) return "包不接受这种物品。";
            }
            if(storage.Capacity > 0 && storage.Cards.Count >= storage.Capacity) return "容器已满。";
            var source = hand.GetHandList(owner);
            if(source == null || !source.Contains(card) || card.Zone != CardZone.Hand) return "请使用当前手中的物品。";
            return hand.Move(card,source,storage.Cards,CardZone.Storage) ? null : hand.LastFailure;
        }
        public static string Take(WarehouseState storage, CardInstance bag, string owner, CardInstance card)
        {
            var hand=Services.Hand;
            if(storage == null || hand == null || !storage.Cards.Contains(card)) return "物品已不在容器中。";
            if(bag != null && !hand.GetHandList(owner).Contains(bag)) return "值勤包已经不在手里。";
            return hand.Move(card,storage.Cards,hand.GetHandList(owner),CardZone.Hand) ? null : hand.LastFailure;
        }
    }
}

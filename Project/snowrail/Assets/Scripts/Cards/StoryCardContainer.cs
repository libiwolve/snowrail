using System.Linq;
using Snowrail.Core;

namespace Snowrail.Cards
{
    // Fixed story containers use the same inventory and transfer rules as a bag.
    public static class StoryCardContainer
    {
        public static WarehouseState Get(FacilityStateSet facilities, CardContainerProfile profile)
        {
            if (facilities == null || !profile || !profile.IsStationary) return null;
            var found = facilities.StoryContainers.FirstOrDefault(s => s.FacilityId == profile.EventTableKey);
            if (found != null) return found;
            var storage = new WarehouseState { FacilityId = profile.EventTableKey,
                Capacity = profile.Capacity, AllowedKinds = profile.AllowedKinds };
            foreach (var data in profile.InitialItems)
                if (data && !data.Container) storage.Cards.Add(CardInstance.From(data, CardZone.Storage, null));
            facilities.StoryContainers.Add(storage);
            return storage;
        }

        public static string Return(WarehouseState storage, CardContainerProfile profile,
            string owner, CardInstance card)
        {
            if (!profile || card?.Data == null || !profile.InitialItems.Contains(card.Data))
                return "这里只放这座架子上的刊物。";
            if (storage == null || storage.Cards.Any(c => c.Data == card.Data)) return "这个位置已有一份刊物。";
            return CardContainerTransfer.Store(storage, null, owner, card);
        }
    }
}

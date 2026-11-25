using UnityEngine;
namespace Snowrail.Core
{
    [CreateAssetMenu(fileName="CardContainer",menuName="Snowrail/卡牌容器配置")]
    public sealed class CardContainerProfile : ScriptableObject
    {
        [Min(1)] public int Capacity = 10;
        public CardKind[] AllowedKinds = { CardKind.Item, CardKind.Equipment };
        public CardData[] InitialItems = System.Array.Empty<CardData>();
        void OnValidate()
        {
            if (InitialItems.Length > Capacity) Debug.LogError("容器初始物品超过容量。", this);
            foreach(var item in InitialItems) if(!item || item.Container) Debug.LogError("初始物品不能为空或另一个容器。",this);
        }
    }
}

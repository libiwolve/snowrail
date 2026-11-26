using UnityEngine;
namespace Snowrail.Core
{
    [CreateAssetMenu(fileName="CardContainer",menuName="Snowrail/卡牌容器配置")]
    public sealed class CardContainerProfile : ScriptableObject
    {
        [Min(1)] public int Capacity = 10;
        public CardKind[] AllowedKinds = { CardKind.Item, CardKind.Equipment };
        public CardData[] InitialItems = System.Array.Empty<CardData>();
        [Header("固定地点容器（留空仍为随身包）")]
        [Tooltip("本局共享的地点标识。事件牌使用此配置时在事件链展开内容，重开不会补货。")]
        public string EventTableKey;
        [Range(1, 6)] public int TableColumns = 3;
        public bool IsStationary => !string.IsNullOrWhiteSpace(EventTableKey);
        void OnValidate()
        {
            if (InitialItems.Length > Capacity) Debug.LogError("容器初始物品超过容量。", this);
            foreach(var item in InitialItems) if(!item || item.Container) Debug.LogError("初始物品不能为空或另一个容器。",this);
        }
    }
}

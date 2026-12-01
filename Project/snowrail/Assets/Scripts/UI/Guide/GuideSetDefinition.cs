using System;
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.UI
{
    public enum GuidePresentation
    {
        Highlight,
        Drag,
        MapMarker,
        Text,
        Click,
        WorldMarker,
    }

    public enum GuideDragEnd
    {
        EventSlot,
        HandCard,
        DropZone,
        StoveSlot,
        HandArea,
    }

    public enum GuideMapTarget
    {
        AdjacentRight,
        Node,
    }

    public enum GuideClickTarget
    {
        HandPanel,
        TaskPanel,
        EventCard,
        HandCard,
        SettlementCard,
        CabinButton,
        Throttle,
        TrainSwitchKnob,
        WarehouseCard,
        HandArea,
    }

    public enum GuideWorldTarget
    {
        None,
        Warehouse,
        Stove,
        SandboxTable,
        SandboxDoor,
    }

    [Serializable]
    public sealed class GuideEntry
    {
        public string id;
        public int priority;
        public GuidePresentation presentation;

        [TextArea(2, 5)] public string body;
        public CardData card;
        public GuideDragEnd endKind;
        public CardData endCard;
        public string endCardId;
        public string endResultCardId;
        public HandCardDropAction dropAction;
        public GuideMapTarget mapTarget;
        public string nodeId;
        public GuideClickTarget clickTarget;
        [Tooltip("点击提示放在目标上方，避免遮住手牌画面。")]
        public bool bubbleAboveTarget;
        public GuideWorldTarget worldTarget;
        public string targetKey;
        public int slotIndex = -1;
    }

    [CreateAssetMenu(menuName = "Snowrail/游戏指引/Guide Set", fileName = "GuideSet")]
    public sealed class GuideSetDefinition : ScriptableObject
    {
        public GuideEntry[] guides = Array.Empty<GuideEntry>();
    }
}

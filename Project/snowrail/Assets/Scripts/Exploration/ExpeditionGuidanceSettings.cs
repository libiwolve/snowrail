using System;
using UnityEngine;

namespace Snowrail.Exploration
{
    [CreateAssetMenu(menuName="Snowrail/探险/开局引导与念白")]
    public sealed class ExpeditionGuidanceSettings : ScriptableObject
    {
        [Serializable] public sealed class Place
        {
            public string nodeId;
            [Tooltip("可选调查不会成为下一个必去地点；不影响实际登车条件。")]
            public bool optional;
            public string objective;
            [Tooltip("本地点故事结束后的地图方向；留空按未完成地点继续引导。只影响文字，不设置完成条件。")]
            public string completionObjective;
            [TextArea] public string arrival;
            public AudioClip arrivalVoice;
            [TextArea] public string departure;
            public AudioClip departureVoice;
        }
        [Serializable] public sealed class ActionHint
        {
            public string moduleId;
            [TextArea] public string text;
        }
        [Min(3)] public float subtitleSeconds=7;
        [Range(0,1)] public float voiceVolume=.8f;
        [Header("登车条件不足时的念白")]
        public AudioClip boardingBlockedVoice;
        [TextArea] public string boardingBlockedCaption;
        public bool showRewardFeedback=true;
        [Min(1)] public float rewardHoldSeconds=2.2f;
        public string initialObjective;
        [Tooltip("当前已可登车时临时显示的方向；离开站台恢复调查方向。留空保持调查引导，不改变登车条件。")]
        public string boardingObjective;
        public string allCompleteObjective="准备好后，回修车棚点击右下角列车图标登车";
        public string openEventHint="点击场景上的事件卡，查看眼前的线索";
        public string continueHint="读完后点击牌桌右下角「继续」";
        public string openHandHint="点击左下角卡组，展开行动牌";
        public string settledHandHint="调查已结算。点击左下角卡组，可以查看手牌与刚拿到的物品";
        [Tooltip("动作槽已有牌且牌桌允许确认时显示；取回牌后恢复选牌提示。")]
        public string confirmActionHint="行动牌已放好。点击牌桌右下角「确认出牌」；想换一个行动，可以点槽位里的牌取回。";
        public string settlementHint="选择要带走的物品，再确认领取";
        public string closeTableHint="本次调查结束。关闭牌桌，继续探索";
        [Tooltip("逐格行走首次看见地点时的轻提示。{0}为实际已发现地点名；留空关闭。不生成事件或奖励。")]
        public string discoveryHint="看见了{0}。先停下来，看看接下来往哪走。";
        [Tooltip("本次探险中已结束调查的路线标记，不表示收集完所有物品。留空保留原地点意图。")]
        public string completedVisitHint="本次调查已结束";
        [Header("手牌操作提示")]
        public bool showHandLearning;
        public string craftingHint="在手牌里，把「{0}」拖到「{1}」上，试试合成。";
        public string containerHint="点击手牌里的「{0}」打开背包，可以取出或放入物品。";
        public string walkHint="点击亮灯旁的地点前往；到达后点击事件牌调查。";
        public Place[] places=Array.Empty<Place>();
        public ActionHint[] actions=Array.Empty<ActionHint>();
    }
}

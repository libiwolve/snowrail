using UnityEngine;

namespace Snowrail.Exploration
{
    [CreateAssetMenu(menuName = "Snowrail/探险/路边小演出")]
    public sealed class ExpeditionWaysideSettings : ScriptableObject
    {
        public GameObject winterBrush;
        [Range(0, 24)] public int brushCount = 12;
        [Min(.1f)] public float touchRadius = 1.15f;
        [Range(0, 45)] public float bendDegrees = 24;
        [Header("一次纸板熊演出（每次进入地区重新布置）")]
        [Tooltip("留空关闭。预制体根为脚底固定支座，Hinge子物体绕X轴翻起。仅表现，没有战斗/奖励。")]
        public GameObject bearStandee;
        [Tooltip("优先放置的非故事格；若被同源场景占用则选最近的可达空格。")]
        public Vector2Int preferredBearCell = new Vector2Int(0, -3);
        public float bearYaw = -12;
        [Min(.1f)] public float bearScale = .85f;
        [Min(.1f)] public float unfoldSeconds = .65f;
        [Min(.1f), Tooltip("离开遭遇格或完成对应事件后，纸板收起的时长。")]
        public float foldSeconds = .55f;
        [Header("遭遇短念白（空白关闭，每次探险各一次）")]
        [TextArea] public string bearWarning;
        public AudioClip warningVoice;
        [TextArea] public string bearReveal;
        public AudioClip revealVoice;
        [TextArea] public string bearLeave;
        public AudioClip leaveVoice;
        [TextArea] public string bearBypass;
        public AudioClip bypassVoice;
    }
}

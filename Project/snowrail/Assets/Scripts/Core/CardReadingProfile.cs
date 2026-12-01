using UnityEngine;

namespace Snowrail.Core
{
    [CreateAssetMenu(fileName = "CardReading", menuName = "Snowrail/卡牌阅读内容")]
    public sealed class CardReadingProfile : ScriptableObject
    {
        public string Title;
        [TextArea(1, 3)] public string Caption;
        [Tooltip("完整阅读页，不是手牌缩略图；保留清晰文字。")]
        public Texture2D Page;
        [Tooltip("长报纸打开时按宽度放大，从页首开始阅读；地图默认显示全页。")]
        public bool FitWidthOnOpen;
        [Range(1, 5)] public float MaximumZoom = 3;
        void OnValidate()
        {
            if (!Page) Debug.LogWarning("阅读内容缺少完整页面：" + name, this);
        }
    }
}

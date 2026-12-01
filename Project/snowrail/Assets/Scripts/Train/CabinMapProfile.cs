using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Train
{
    [CreateAssetMenu(menuName = "Snowrail/列车/桌面线路图")]
    public sealed class CabinMapProfile : ScriptableObject
    {
        public CardReadingProfile startingMap, regionalMap;
        public Material paperMaterial;
        public Vector2 paperFootprint = new Vector2(1.1f, .5f);
        public string rewardClaimId = "act2_b4_regional_map";
        public string noticeMilestone = "cabin.regional-map-shown";
        public string noticeText = "已展开新的线路图";
        public string readingHint = "点击地图 · 放大阅读";
        [Min(.5f)] public float noticeSeconds = 3;
        [Min(0)] public float fadeSeconds = .5f;
        [Min(1)] public float viewingDistance = 3;
        public Vector3 noticeWorldOffset = new Vector3(0, .18f, 0);
        public Vector2 noticeSize = new Vector2(350, 84);
        public Color noticeBackground = new Color(.10f, .14f, .14f, .94f);
        public Color noticeColor = new Color(.96f, .90f, .73f);
        public AudioClip unfoldSound;
        [Range(0, 1)] public float volume = .35f;

        public bool HasRegionalMap(ProgressState progress) =>
            progress?.ClaimedEventRewards?.Contains(rewardClaimId) == true;
        public bool NeedsNotice(ProgressState progress) => HasRegionalMap(progress) &&
            progress.StoryMilestones?.Contains(noticeMilestone) != true;
    }
}

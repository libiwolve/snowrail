using UnityEngine;

namespace Snowrail.Core
{
    [CreateAssetMenu(menuName = "Snowrail/表现/上下车转场")]
    public sealed class TrainTravelTransitionSettings : ScriptableObject
    {
        public const string ResourcePath = "TrainTravelTransition";
        public bool boardingDoors = true;
        public bool disembarkSnow = true;
        [Min(.1f)] public float doorCloseSeconds = .85f;
        [Min(.1f)] public float doorOpenSeconds = 1.1f;
        [Min(.1f)] public float snowCoverSeconds = 1.4f;
        [Min(.1f)] public float snowClearSeconds = 1.2f;
        public Color doorColor = new Color(.13f, .18f, .21f);
        public Color trimColor = new Color(.38f, .43f, .43f);
        public Color snowColor = new Color(.8f, .86f, .9f);
        [Tooltip("复用 Intro 的 Snow_Splat 雪片，不额外复制贴图。")]
        public Texture2D snowTexture;
        [Range(8, 96)] public int snowFlakes = 48;
    }
}

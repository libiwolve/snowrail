using UnityEngine;

namespace Snowrail.ArtTools
{
    [CreateAssetMenu(menuName="Snowrail/美术参考/山群控制面",fileName="MountainArtGuide")]
    public sealed class MountainArtGuide : ScriptableObject
    {
        [TextArea] public string scope="独立山群美术参考；不作为正式地图高度来源。";
        [Min(2)] public int samples=361;
        [Min(.01f)] public float spacing=1;
        [Min(.01f)] public float peakHeight=28.7f;
        [Min(0)] public float smoothingSigma=1.25f;
        [Range(0,16)] public int smoothingRadius=4;
        [Tooltip("局部米制坐标，Y为高度。包含山脊、谷肩、谷底及山脚。")]
        public Vector3[] points;
        [Tooltip("每三个索引组成一个控制面；XZ平面须为正向，不可翻折。")]
        public int[] triangles;
    }
}

using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>按群落的“主景模型”（hy3d 生成）：每张图只摆几件，用来破程序化的均匀感。</summary>
    [CreateAssetMenu(fileName = "BiomeHeroes", menuName = "Snowrail/探险/群落主景")]
    public sealed class ExpeditionBiomeHeroArt : ScriptableObject
    {
        public GameObject[] glacier = new GameObject[0];
        public GameObject[] tundra = new GameObject[0];
        public GameObject[] geothermal = new GameObject[0];
        public GameObject[] deadLarch = new GameObject[0];
        public GameObject[] peatBog = new GameObject[0];
        [Tooltip("每张图每个群落最多摆几件")]
        public int maxPerBiome = 3;
    }
}

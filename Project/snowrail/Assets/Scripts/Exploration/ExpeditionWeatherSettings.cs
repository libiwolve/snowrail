using Snowrail.Map.Regions;
using UnityEngine;

namespace Snowrail.Exploration
{
    [CreateAssetMenu(menuName = "Snowrail/探险/棋盘降雪")]
    public sealed class ExpeditionWeatherSettings : ScriptableObject
    {
        [Tooltip("复用沙盘的雪片、天气强度与Intro同源染色；不修改这个共享配置。")]
        public SandboxAtmosphereProfile source;
        [Range(128, 2400)] public int particleBudget = 1100;
        [Range(.05f, 1)] public float density = .55f;
        [Range(.2f, 2)] public float flakeScale = .85f;
        [Range(.2f, 2)] public float speed = .9f;
        [Min(1)] public float height = 5;
        [Min(.5f)] public float edgePadding = 2;
        [Tooltip("白天雪片底色；与棋盘昼夜光照同步过渡到 nightSnowTint。")]
        public Color boardSnowTint = new Color(.88f, .92f, .94f, 1);
        public Color nightSnowTint = new Color(.30f, .38f, .50f, 1);
        [Range(0, 1)] public float sourceTintStrength = .18f;
    }
}

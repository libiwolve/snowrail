using UnityEngine;

namespace Snowrail.Train
{
    /// <summary>用窗外同一份环境光驱动窗边柔光，雪地反光随天气与入夜变暗。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Light))]
    public sealed class CoachWindowFill : MonoBehaviour
    {
        [Min(0f), SerializeField] private float intensityAtWhite = .85f;
        private Light windowLight;
        private Color previousSky;

        private void OnEnable()
        {
            windowLight = GetComponent<Light>();
            previousSky = Color.clear;
            ApplySky();
        }

        private void LateUpdate() => ApplySky();

        private void ApplySky()
        {
            Color sky = RenderSettings.ambientLight;
            if (sky == previousSky) return;
            previousSky = sky;
            float value = sky.maxColorComponent;
            windowLight.intensity = intensityAtWhite * Mathf.GammaToLinearSpace(value);
            windowLight.color = value > .001f ? Color.Lerp(Color.white, sky / value, .65f) : Color.white;
        }
    }
}

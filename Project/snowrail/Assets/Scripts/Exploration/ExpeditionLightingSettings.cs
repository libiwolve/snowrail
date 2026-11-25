using UnityEngine;

namespace Snowrail.Exploration
{
    [CreateAssetMenu(menuName="Snowrail/探险/昼夜光照")]
    public sealed class ExpeditionLightingSettings : ScriptableObject
    {
        [Range(0,1439)] public int sunriseStart=360, sunriseEnd=450, sunsetStart=1020, sunsetEnd=1110;
        public Color nightAmbient=new Color(.055f,.085f,.15f);
        public Color dayAmbient=new Color(.48f,.55f,.62f);
        public Color nightLight=new Color(.38f,.52f,.85f);
        public Color dayLight=new Color(.9f,.94f,1);
        [Range(0,2)] public float nightIntensity=.18f, dayIntensity=.85f;
        public Color nightBackground=new Color(.025f,.04f,.08f);
        [Tooltip("白天地图外围底板与相机背景色；夜间使用 nightBackground。")]
        public Color dayBackground=new Color(.13f,.17f,.20f);
        public Color lampColor=new Color(1,.67f,.34f);
        [Min(0)] public float lampIntensity=2.2f;
        [Min(.1f)] public float lampRange=5;
        [Min(.01f)] public float bulbRadius=.085f;
    }
}

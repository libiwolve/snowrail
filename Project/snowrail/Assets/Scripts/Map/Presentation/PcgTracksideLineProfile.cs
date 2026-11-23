using UnityEngine;
namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/铁路旁旧电线")]
    public sealed class PcgTracksideLineProfile : ScriptableObject
    {
        [Min(12)]public float spacing=42;
        [Min(3)]public float lateralOffset=4.6f;
        public bool leftSide=true;
        [Min(2)]public float height=5.5f;
        [Min(.1f)]public float sag=.65f;
        public Vector2 fallenArcRange=new Vector2(2350,2400);
        public Color wood=new Color(.29f,.24f,.19f);
        public Color metal=new Color(.19f,.24f,.26f);
        public Color snow=new Color(.84f,.89f,.9f);
    }
}

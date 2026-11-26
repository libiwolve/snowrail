using System;
using UnityEngine;
namespace Snowrail.Exploration
{
    [CreateAssetMenu(menuName="Snowrail/探险/地点路灯引导")]
    public sealed class StreetLampGuideSettings : ScriptableObject
    {
        public Color WarmColor=new Color(1,.7f,.35f);
        public Color OptionalColor=new Color(.6f,.75f,1);
        [Min(0)] public float Intensity=.7f;
        [Min(1)] public float Range=7;
        [Min(0)] public float NextDelay=.6f;
        [Min(0)] public float RevealSeconds = 3;
        [Min(1)] public float RevealBoost = 2;
        [Min(.02f)] public float BulbRadius = .16f;
        [Min(.1f)] public float HaloRadius = .65f;
        public AudioClip SwitchSound;
        public Entry[] Lamps=Array.Empty<Entry>();
        [Serializable] public sealed class Entry
        {
            public string LocationId, Next;
            public bool Optional;
        }
    }
}

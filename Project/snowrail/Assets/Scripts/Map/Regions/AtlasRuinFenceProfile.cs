using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/军事遗址破网外观")]
    public sealed class AtlasRuinFenceProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        [Range(.5f,2)] public float postHeight=1.5f;
        [Range(.05f,.5f)] public float wireSag=.24f;
        [Range(.015f,.05f)] public float wireWidth=.025f;
        [Tooltip("每隔几段保留一片破损菱形网；其余为残留铁丝。")]
        [Range(2,6)] public int meshEvery=3;
        public void Validate(){if(postHeight<.5f||postHeight>2||wireSag<.05f||wireSag>.5f||wireWidth<.015f||wireWidth>.05f||meshEvery<2||meshEvery>6)
            throw new InvalidOperationException("军事破网外观参数越界。");}
    }
}

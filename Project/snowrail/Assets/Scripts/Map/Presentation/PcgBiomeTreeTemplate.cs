using System;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/群落树木模板")]
    public sealed class PcgBiomeTreeTemplate : ScriptableObject
    {
        public PcgBiomeSettings source;
        public int biome;
        [Tooltip("主要树、伴生或挂雪树、枯树。可共享其他群落的Prefab。")]
        public GameObject[] prefabs=new GameObject[3];
        public Vector3 weights=new Vector3(.48f,.38f,.14f);
        [Min(.1f)] public float referenceHeight=4;
        public void Validate(){
            if(!source||source.RuleOf(biome)==null||prefabs==null||prefabs.Length!=3||referenceHeight<=0||
                weights.x<0||weights.y<0||weights.z<0||weights.x+weights.y+weights.z<=0)
                throw new InvalidOperationException("群落树模板配置不完整："+name);
            foreach(var prefab in prefabs)if(!prefab)throw new InvalidOperationException("群落树模板缺少Prefab："+name);
        }
    }
}

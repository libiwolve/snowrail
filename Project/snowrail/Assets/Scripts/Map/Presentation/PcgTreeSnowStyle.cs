using UnityEngine;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/树模板积雪造型")]
    public sealed class PcgTreeSnowStyle : ScriptableObject
    {
        [Tooltip("首次生成程序树模板时，普通树叶簇上表面的积雪范围。修改后需生成新模板库；手工Prefab不会被自动覆盖。")]
        [Range(0,1)] public float ordinaryCap = .28f;
        [Tooltip("挂雪变体叶簇上表面的积雪范围，0为无雪，1为整个上表面。")]
        [Range(0,1)] public float snowyCap = .82f;
        public Color snow = new Color(.80f,.85f,.86f);
        [Range(0,.2f)] public float capVariation = .10f;
        [Min(0)] public float branchSnowWidth = .045f;
        public float Cap(int variant,int seed)
        {
            if(variant==2)return 0;
            float baseCap=variant==1?snowyCap:ordinaryCap;
            return Mathf.Clamp01(baseCap+Mathf.Sin(seed*1.713f)*capVariation);
        }
        public void Validate()
        {
            if(ordinaryCap<0||ordinaryCap>1||snowyCap<ordinaryCap||snowyCap>1||capVariation<0||capVariation>.2f||branchSnowWidth<0)
                throw new System.InvalidOperationException("树模板积雪参数不完整："+name);
        }
    }
}

using System;
using UnityEngine;
namespace Snowrail.Map.Presentation {
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/泉眼矿华阶沿")]
    public sealed class PcgSpringShelfProfile:ScriptableObject {
        [Tooltip("只在已有泉眼的沉积范围内选择；首先使用步道对应的泉眼。")]
        [Range(1,8)] public int maximumSites=3;
        [Range(.2f,1f)] public float radiusFraction=.94f;
        [Range(.06f,.65f)] public float crestHeight=.34f;
        public Color damp=new Color(.24f,.27f,.25f),lamina=new Color(.51f,.45f,.34f),rim=new Color(.74f,.71f,.59f);
        public void Validate(){
            if(maximumSites<1||maximumSites>8||!(radiusFraction>=.2f&&radiusFraction<=1)||!(crestHeight>=.06f&&crestHeight<=.65f))
                throw new InvalidOperationException("泉眼阶沿的点数、占地比例或高度超出范围。");
        }
    }
}

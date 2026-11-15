using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/矿场运煤支线")]
    public sealed class AtlasMineSidingProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        [Tooltip("煤仓外装车线的尽头（相对矿场中心）；高度为轨面。")] public Vector3 loadingEnd=new Vector3(.6f,.26f,-10);
        [Tooltip("列车向挡车器驶入时的水平朝向。")] public Vector2 arrivalHeading=Vector2.left;
        [Min(1)] public float maxCut=7,maxFill=8,maxLength=145;
        [Range(.01f,.18f)] public float maxGrade=.10f;
        [Tooltip("候选线可向两侧绕开的宽度。")] public float[] bows={8,16,24,32,40};
        public void Validate(){
            if(enabledLayer&&(bows==null||bows.Length==0||Array.Exists(bows,x=>x<=0)||arrivalHeading.sqrMagnitude<.5f||
                maxCut<=0||maxFill<=0||maxLength<=0||maxGrade<=0))throw new InvalidOperationException("运煤支线缺少装车方向、坡度或绕行配置。");
        }
    }
}

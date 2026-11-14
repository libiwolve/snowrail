using System;
using UnityEngine;
using Snowrail.Train;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/实车旅程配置")]
    public sealed class PcgTrainJourneyProfile : ScriptableObject
    {
        public TrainCarSet cars;
        public Material placeholderMaterial;
        [Tooltip("只缩放沙盘方块车身：X 宽、Y 高、Z 长。轨距、车间距、底板高度和正式车模不受影响。")]
        public Vector3 placeholderScale=Vector3.one;

        public void FitPlaceholder(Transform body,float railTopOffset)
        {
            var size=Vector3.Scale(new Vector3(cars.width,cars.height,cars.length),placeholderScale);
            if(!(size.x>0 && size.y>0 && size.z>0) || float.IsInfinity(size.sqrMagnitude))
                throw new InvalidOperationException("占位车身尺寸必须是有限正数。");
            body.localScale=size;
            var pos=body.localPosition;
            pos.y=railTopOffset+cars.floorClearance+size.y*.5f;
            body.localPosition=pos;
        }
        public string departureStationId="p1-west-0", arrivalStationId="p1-east-0";
        [Header("聚落样段（成对指定时使用已拟合的轨旁停靠点）")]
        public PcgSettlementRailStop departureStop,arrivalStop;
        [Min(.01f)] public float speed=8, acceleration=.6f, deceleration=1.2f, stopSnap=.08f;
        [Header("课堂演示（不改变地图或全局时间）")]
        [Tooltip("关闭时使用正常车速。开启后按这一段实际线路长度推算演示车速；不包含加载时间和停站讲解。")]
        public bool useDemoTiming;
        [Min(30),Tooltip("目标站间行驶秒数，例如60、90、120；实际帧率与停车积分可能带来小幅偏差。")]
        public float targetJourneySeconds=90;
        [Header("沙盘相机")]
        public Vector3 viewDirection=new Vector3(0,1.3f,-1);
        [Min(1)] public float nearSize=24, farSize=220;

        public void ResolveMotion(float distance,out float cruise,out float accel,out float decel)
        {
            if(float.IsNaN(distance)||float.IsInfinity(distance)||distance<=0)throw new InvalidOperationException("站间距离无效。");
            cruise=speed;accel=acceleration;decel=deceleration;
            if(!useDemoTiming)return;
            // TrainConvoy starts at cruise. Its final stop preserves the original
            // stopping distance when both accelerations scale by rate squared.
            float stopping=speed*speed/(2*deceleration);
            float normalSeconds=distance>=stopping?distance/speed+speed/(2*deceleration):Mathf.Sqrt(2*distance/deceleration);
            float rate=normalSeconds/targetJourneySeconds;
            cruise*=rate;accel*=rate*rate;decel*=rate*rate;
        }

        public void Validate()
        {
            if((bool)departureStop!=(bool)arrivalStop || (departureStop &&
                (departureStop==arrivalStop||departureStop.pathId!=arrivalStop.pathId||departureStop.stopArc>=arrivalStop.stopArc)))
                throw new InvalidOperationException("聚落样段需指定同线路、按前进顺序排列的两个不同停靠点。");
            if((useDemoTiming&&(float.IsNaN(targetJourneySeconds)||float.IsInfinity(targetJourneySeconds)||targetJourneySeconds<30)) || !cars || (!cars.carPrefab && !placeholderMaterial) || cars.carCount<1 || cars.carCount>32 ||
                cars.length<=0 || cars.width<=0 || cars.height<=0 || cars.carSpacing<=0 || cars.bogieHalf<=0 ||
                speed<=0 || acceleration<=0 || deceleration<=0 || stopSnap<=0 ||
                string.IsNullOrWhiteSpace(departureStationId) || departureStationId==arrivalStationId ||
                string.IsNullOrWhiteSpace(arrivalStationId) || nearSize<1 || farSize<nearSize || viewDirection.sqrMagnitude<.01f)
                throw new InvalidOperationException("实车旅程配置缺失或无效。");
        }
    }
}


using System;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Train;

namespace Snowrail.Map.Presentation
{
    [Serializable] public sealed class PcgBranchDocument
    {
        public string schemaVersion,pathId,direction,allowedEntry;
        public float[] rootOffset;
        public float railTopOffsetM,step,lengthM;
        public int samples;
        public RailCurve curve;
        public PcgBranchTerrain terrain;
        public PcgBranchJunction junction;
        public PcgBranchCrossing[] waterCrossings;
    }
    [Serializable] public sealed class PcgBranchTerrain { public string revision,deltaSha256; }
    [Serializable] public sealed class PcgBranchJunction { public string trunkPathId;public float sArc;public float[] world; }
    [Serializable] public sealed class PcgBranchCrossing { public float fromArcM,toArcM; }

    [CreateAssetMenu(menuName="Snowrail/沙盘表现/独立支线外观")]
    public sealed class PcgBranchPresentation : ScriptableObject
    {
        public PcgWorldPresentation world;
        public TextAsset curveDocument;
        public TextAsset sourceDelta;
        [Tooltip("正式源生成使用的完整施工地表；不能与 sourceDelta 再次相加。")]
        public TextAsset finalDelta;
        public string expectedFinalDeltaSha256;
        public PcgSiteAppearance railClearance;
        [Tooltip("按完整桥面足印确定的实际跨度，与路基/桥模型共同使用。")]
        public Vector2[] bridgeSpans = new Vector2[0];
        public PcgSiteAppearance destination;
        public bool addFurniture;
        public PcgBranchFurnitureProfile furniture;
        public string expectedCurveSha256,expectedTrunkPointHash;
        [Min(.1f)] public float forestClearanceHalfWidth=1.2f;
        [Min(.1f)] public float gradingHalfWidth=2;
        [Min(.1f)] public float gradingShoulder=3;
        [Min(0)] public float excavationMargin=.14f;
        [Min(0)] public float bridgeDeckDepth=.08f;
        [Min(0)] public float bridgeWaterOpening=.12f;
        [Tooltip("独立外观候选，不会将支线伪装成已发布的正式可行车路网。")]
        public bool proposed=true;

        public PcgBranchDocument Read(RailCurveSource trunk)
        {
            if(!world||!curveDocument||!sourceDelta||!destination||!world.railSurface||!world.railEngineering)
                throw new InvalidOperationException("支线缺少世界/曲线/地表/终点/轨道工程资产。");
            if(Hash(curveDocument.bytes)!=expectedCurveSha256||trunk.File.pHash!=expectedTrunkPointHash)
                throw new InvalidOperationException("支线或干线指纹发生变化，停止接线。");
            var doc=JsonUtility.FromJson<PcgBranchDocument>(curveDocument.text);
            if(doc==null||(doc.schemaVersion!="grain-branch-v4"&&doc.schemaVersion!="grain-branch-v5")||doc.direction!="basin-to-trunk"||doc.allowedEntry!="trunk-decreasing"||
                doc.terrain==null||doc.terrain.deltaSha256!=Hash(sourceDelta.bytes)||doc.terrain.revision!=world.world.mapSource.Revision||
                doc.curve?.p==null||doc.curve.p.Length<6||doc.curve.p.Length%3!=0||doc.samples!=doc.curve.p.Length/3||doc.curve.p.Any(v=>!Finite(v)))
                throw new InvalidOperationException("支线schema/地表版本/方向或点数组无效。");
            if(doc.rootOffset==null||doc.rootOffset.Length!=3||Vector3.Distance(new Vector3(doc.rootOffset[0],doc.rootOffset[1],doc.rootOffset[2]),trunk.RootOffset)>.0001f||
                !Finite(doc.railTopOffsetM)||Mathf.Abs(doc.railTopOffsetM-trunk.RailTopOffset)>.0001f||doc.junction==null||!Finite(doc.junction.sArc)||doc.step<=0)
                throw new InvalidOperationException("支线坐标或统一轨顶口径不符。");
            var main=trunk.Curves.Single(c=>c.pathId==doc.junction.trunkPathId);
            var spline=new TrainRailSpline(Points(main),main.step,1,0,0,0);
            if(doc.junction.sArc<0||doc.junction.sArc>spline.Length)throw new InvalidOperationException("岔位超出干线。");
            var end=Points(doc.curve).Last();
            if(Vector3.Distance(end,spline.PositionAt(doc.junction.sArc))>.02f)throw new InvalidOperationException("支线端点与真实干线存在断口。");
            foreach(float value in new[]{forestClearanceHalfWidth,gradingHalfWidth,gradingShoulder,excavationMargin,bridgeDeckDepth,bridgeWaterOpening})
                if(!Finite(value)||value<=0)throw new InvalidOperationException("支线净空或工程参数无效。");
            if(forestClearanceHalfWidth<world.railSurface.HalfWidth||gradingHalfWidth<world.railEngineering.roadbedFootHalfWidth)
                throw new InvalidOperationException("支线净空/路基不覆盖实际轨道。");
            doc.curve.pathId=doc.pathId;doc.curve.group="branches";doc.curve.step=doc.step;
            doc.curve.length=new TrainRailSpline(Points(doc.curve),doc.step,1,0,0,0).Length;
            if(doc.waterCrossings==null||doc.waterCrossings.Any(c=>c==null||!Finite(c.fromArcM)||!Finite(c.toArcM)||c.fromArcM<0||c.toArcM<=c.fromArcM||c.toArcM>doc.curve.length))
                throw new InvalidOperationException("支线跨水区间无效。");
            return doc;
        }
        public static Vector3[] Points(RailCurve curve)=>Enumerable.Range(0,curve.p.Length/3).Select(i=>new Vector3(curve.p[3*i],curve.p[3*i+1],curve.p[3*i+2])).ToArray();
        public static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");}
        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
    }
}

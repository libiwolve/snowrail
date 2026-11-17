using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Snowrail.Train;

namespace Snowrail.Map.PCG
{
    /// <summary>Exact polyline segments clipped to published bridge arcs; never interpolates another railway.</summary>
    internal sealed class PcgLocationBridges
    {
        [Serializable] sealed class Document { public Publication publish; public Crossing[] crossings; }
        [Serializable] sealed class Publication { public string pHash,mapRevision,curveFile; public int crossings; }
        [Serializable] sealed class Crossing { public string kind; public float sStart,sEnd,deckHalfWidth; }
        struct Segment { public Vector2 a,b; public float radius; }
        readonly List<Segment> segments = new List<Segment>();

        public PcgLocationBridges(PcgExplorationRules rules,PcgWorldRecipe world,RailCurveSource rail,MapData map)
        {
            rules.Validate();
            if(!(world.settings.layoutSource is PcgJsonLayoutSource layout))throw new InvalidDataException("下车查询需要明确的权威布局发布文件。");
            string root=Path.GetFullPath(Application.streamingAssetsPath)+Path.DirectorySeparatorChar;
            string source=Path.GetFullPath(Path.Combine(root,layout.railwayFile));
            if(!source.StartsWith(root,StringComparison.OrdinalIgnoreCase) ||
                PcgPlaceSource.Hash(File.ReadAllBytes(source))!=rules.crossingsSha256)
                throw new InvalidDataException("下车桥梁副本与世界实际加载的铁路声明不同。");
            var doc=JsonUtility.FromJson<Document>(rules.crossings.text);
            if(doc?.publish==null || doc.crossings==null || rail.Curves.Length!=1 ||
                doc.publish.pHash!=rail.File.pHash || doc.publish.mapRevision!=world.mapSource.Revision ||
                doc.publish.curveFile!=Path.GetFileName(world.curveFile) || doc.publish.crossings!=doc.crossings.Length)
                throw new InvalidDataException("下车桥梁声明与当前世界线路不同源。");
            var curve=rail.Curves[0];var points=new List<Vector3>();
            for(int i=0;i<curve.p.Length;i+=3)points.Add(new Vector3(curve.p[i],curve.p[i+1],curve.p[i+2])-rail.RootOffset);
            var spline=new TrainRailSpline(points,curve.step,1,0,0,0);
            foreach(var crossing in doc.crossings)
            {
                if(crossing==null || !Finite(crossing.sStart)||!Finite(crossing.sEnd)||!Finite(crossing.deckHalfWidth)||
                    crossing.sStart<0 || crossing.sEnd<=crossing.sStart || crossing.sEnd>spline.Length+.01f || crossing.deckHalfWidth<=0 ||
                    (crossing.kind!="bridge" && crossing.kind!="culvert"))throw new InvalidDataException("桥梁声明含无效弧长、宽度或类型。");
                if(crossing.kind!="bridge")continue;
                Add(spline,crossing.sStart,crossing.sEnd,crossing.deckHalfWidth);
            }
            foreach(var branch in map.Branches)
            {
                var branchSpline=new TrainRailSpline(new List<Vector3>(branch.LocalPoints),branch.Document.step,1,0,0,0);
                foreach(var span in branch.BridgeSpans)Add(branchSpline,span.x,span.y,branch.Configuration.world.railEngineering.deckHalfWidth);
            }
        }
        void Add(TrainRailSpline spline,float from,float to,float halfWidth)
        {
                float arc=0;
                for(int i=1;i<spline.Points.Length;i++)
                {
                    var a=spline.Points[i-1];var b=spline.Points[i];float length=Vector3.Distance(a,b),end=arc+length;
                    if(length>0 && end>=from && arc<=to)
                    {
                        var lo=Vector3.Lerp(a,b,Mathf.Clamp01((from-arc)/length));
                        var hi=Vector3.Lerp(a,b,Mathf.Clamp01((to-arc)/length));
                        segments.Add(new Segment{a=new Vector2(lo.x,lo.z),b=new Vector2(hi.x,hi.z),radius=halfWidth});
                    }
                    arc=end;
                }
        }
        public bool Contains(Vector2 p,float padding)
        {
            foreach(var s in segments)if(DistanceSquared(p,s.a,s.b)<=Mathf.Pow(s.radius+padding,2))return true;
            return false;
        }
        internal static float DistanceSquared(Vector2 p,Vector2 a,Vector2 b)
        {var d=b-a;float t=d.sqrMagnitude<1e-10f?0:Mathf.Clamp01(Vector2.Dot(p-a,d)/d.sqrMagnitude);return (p-a-t*d).sqrMagnitude;}
        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Train;

namespace Snowrail.ArtTools
{
    /// <summary>Shared construction boundaries: preserve every frozen spline knot and explicit module seam.</summary>
    internal static class PcgRailGeometryCuts
    {
        public const int Version=2;
        public static float[] Along(TrainRailSpline spline,float begin,float end,float step,IEnumerable<float> seams=null)
        {
            if(spline==null || !Finite(begin)||!Finite(end)||!Finite(step)||begin<0||end>spline.Length+.001f||end<=begin||step<=0)
                throw new ArgumentException("Invalid rail construction interval.");
            var cuts=new SortedSet<float>{begin,end};int count=Mathf.CeilToInt((end-begin)/step);
            for(int i=1;i<count;i++)cuts.Add(Mathf.Lerp(begin,end,i/(float)count));
            float arc=0;
            for(int i=1;i<spline.Points.Length;i++)
            {
                arc+=Vector3.Distance(spline.Points[i-1],spline.Points[i]);
                if(arc>begin&&arc<end)cuts.Add(arc);
            }
            if(seams!=null)foreach(float seam in seams)
            {
                if(!Finite(seam))throw new ArgumentException("Non-finite module seam.");
                if(seam>begin&&seam<end)cuts.Add(seam);
            }
            return cuts.ToArray();
        }
        static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
    }
}

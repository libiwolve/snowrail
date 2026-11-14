using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    internal static class PcgEngineeringValidation
    {
        public static void Inputs(MapData map,TrainRailSpline spline,float topOffset,Vector3 rootOffset,PcgRailEngineeringProfile profile,PcgBridgeInput.Entry[] spans)
        {
            if(spans==null)throw new ArgumentException("Missing engineering spans.");
            float previousEnd=-1;
            foreach(var span in spans)
            {
                if(span==null||!Finite(span.sStart)||!Finite(span.sEnd)||span.sStart<profile.pierDepth*.5f||span.sEnd>spline.Length-profile.pierDepth*.5f||span.sEnd<=span.sStart||span.sStart<=previousEnd)
                    throw new InvalidOperationException("铁路工程区间无效、未排序或相互重叠。");
                if(span.kind!="bridge"&&span.kind!="culvert")throw new InvalidOperationException("铁路工程类型未支持："+span.kind);
                if(span.kind=="culvert"&&span.sEnd-span.sStart>profile.culvertMaximumSpan)throw new InvalidOperationException("板涵声明超出配置跨度，应改用桥梁。");
                if(!Finite(span.railTopStart)||!Finite(span.railTopEnd)||Mathf.Abs(spline.PositionAt(span.sStart).y+rootOffset.y+topOffset-span.railTopStart)>.02f||Mathf.Abs(spline.PositionAt(span.sEnd).y+rootOffset.y+topOffset-span.railTopEnd)>.02f)
                    throw new InvalidOperationException("工程声明轨顶与冻结曲线不符。");
                foreach(float s in new[]{span.sStart,span.sEnd})
                    if(PcgRailFootprint.Cells(map,spline.PositionAt(s),PcgBridgeGeometry.Side(spline,s),profile.deckHalfWidth,profile.pierDepth*.5f).Any(id=>map.Cells[id].HasWater||map.Layout.IsSettlementCell(id)))
                        throw new InvalidOperationException("桥台完整占地碰水或侵入聚落：s="+s);
                previousEnd=span.sEnd;
            }
            for(int i=0;i<=Mathf.CeilToInt(spline.Length/.125f);i++)
            {
                float s=Mathf.Min(spline.Length,i*.125f);var center=spline.PositionAt(s);var side=PcgBridgeGeometry.Side(spline,s);
                bool covered=spans.Any(e=>s>=e.sStart&&s<=e.sEnd);
                for(int j=-4;j<=4;j++)
                {
                    var p=center+side*(profile.deckHalfWidth*j/4f);var cell=PcgWorldTerrainGeometry.SampleCell(map,p.x,p.z);
                    if(cell.HasWater&&!covered)throw new InvalidOperationException("跨水声明未覆盖完整轨面宽度：s="+s+", cell="+cell.Index);
                    if(covered&&PcgWorldTerrainGeometry.Surface(cell)>center.y+topOffset-profile.railSurface.railHeight-profile.railSurface.sleeperHeight+.01f)
                        throw new InvalidOperationException("桥面被地形穿过：s="+s);
                }
            }
        }
        public static int Meshes(IEnumerable<Mesh> meshes,TrainRailSpline spline,float topOffset,PcgRailEngineeringProfile profile,PcgBridgeInput.Entry[] spans)
        {
            var root=new GameObject("Temporary engineering support verification");var colliders=new List<MeshCollider>();int count=0;
            try
            {
                foreach(var mesh in meshes){var go=new GameObject(mesh.name);go.transform.SetParent(root.transform,false);var collider=go.AddComponent<MeshCollider>();collider.sharedMesh=mesh;colliders.Add(collider);}
                var samples=Enumerable.Range(0,Mathf.CeilToInt(spline.Length/.125f)+1).Select(i=>Mathf.Min(spline.Length,i*.125f))
                    .Concat(spans.SelectMany(e=>new[]{e.sStart-.002f,e.sStart,e.sStart+.002f,e.sEnd-.002f,e.sEnd,e.sEnd+.002f}));
                foreach(float s in samples)
                {
                    var center=spline.PositionAt(s)+Vector3.up*(topOffset-profile.railSurface.railHeight-profile.railSurface.sleeperHeight);
                    foreach(float lateral in new[]{-profile.railSurface.HalfWidth,0,profile.railSurface.HalfWidth})
                    {
                        var point=center+PcgBridgeGeometry.Side(spline,s)*lateral;bool found=false;float highest=float.NegativeInfinity;
                        foreach(var collider in colliders)
                        {
                            var bounds=collider.sharedMesh.bounds;
                            if(point.x<bounds.min.x-.001f||point.x>bounds.max.x+.001f||point.z<bounds.min.z-.001f||point.z>bounds.max.z+.001f)continue;
                            if(collider.Raycast(new Ray(point+Vector3.up*.2f,Vector3.down),out var hit,.4f)){found=true;highest=Mathf.Max(highest,hit.point.y);}
                        }
                        if(!found||highest<point.y-.005f||highest>=point.y+profile.railSurface.sleeperHeight)
                            throw new InvalidOperationException($"铁路工程承托缺失或掩埋枕木：s={s}, lateral={lateral}");
                        count++;
                    }
                }
                return count;
            }
            finally{Object.DestroyImmediate(root);}
        }
        static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    public static class AtlasFrozenCascade
    {
        public readonly struct Edge
        {
            public readonly Vector3 a,b,outward;
            public readonly float bottom;
            public float Drop=>a.y-bottom;
            public Vector3 Center=>(a+b)*.5f-Vector3.up*(Drop*.5f);
            public Edge(Vector3 a,Vector3 b,Vector3 outward,float bottom){this.a=a;this.b=b;this.outward=outward;this.bottom=bottom;}
        }
        // Only the higher frozen river owns a shared edge. Lakes and warm springs are excluded.
        public static IEnumerable<Edge> Edges(RegionAtlasPlan plan,AtlasSceneryProfile settings,AtlasRegionData data,RegionAtlasField field)
        {
            if(!settings.frozenCascades)yield break;
            foreach(var cell in data.cells){
                if(!AtlasRiverFrost.Applies(cell))continue;
                var center=plan.CellPosition(data.index,cell.column,cell.row,cell.height);
                for(int k=0;k<6;k++){
                    Vector3 Corner(int n){float angle=(30+n*60)*Mathf.Deg2Rad;return center+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*plan.hexRadius;}
                    var a=Corner(k);var b=Corner(k+1);var outward=((a+b)*.5f-center).normalized;
                    var probe=center+outward*(Mathf.Sqrt(3)*plan.hexRadius);
                    if(!plan.Coordinates(probe,out int region,out int col,out int row))continue;
                    var neighbor=region==data.index?data.cells[row*plan.cellColumns+col]:field.Sample(region,col,row);
                    if(!AtlasRiverFrost.Applies(neighbor)||cell.height-neighbor.height<settings.cascadeMinimumDrop)continue;
                    yield return new Edge(a,b,outward,neighbor.height);
                }
            }
        }
        public static void Build(RegionAtlasPlan plan,AtlasSceneryProfile settings,AtlasRegionData data,RegionAtlasField field,Transform parent)
        {
            var ice=new AtlasMesh();var frost=new AtlasMesh();
            foreach(var edge in Edges(plan,settings,data,field)){
                // Three uneven vertical ice ribs sit outside the existing rock face.
                // The unfrozen-water simulation and the exported river bed remain untouched.
                for(int i=0;i<3;i++){
                    float t=(i+.5f)/3;
                    var top=Vector3.Lerp(edge.a,edge.b,t)+edge.outward*.025f;
                    float length=edge.Drop*(i==1?.96f:.76f);
                    var bottom=top-Vector3.up*length;
                    var side=(edge.b-edge.a).normalized*(plan.hexRadius*.11f);
                    var bulge=edge.outward*settings.cascadeProjection;
                    var left=top-side;var right=top+side;
                    var lowerLeft=bottom-side*.55f;var lowerRight=bottom+side*.55f;
                    var ridgeTop=top+bulge;var ridgeBottom=bottom+bulge*.55f;
                    ice.Quad(left,ridgeTop,ridgeBottom,lowerLeft);
                    frost.Quad(ridgeTop,right,lowerRight,ridgeBottom);
                    frost.Triangle(left,right,ridgeTop);
                    ice.Triangle(lowerLeft,ridgeBottom,lowerRight);
                }
            }
            ice.Build("冻河跌水冰挂",parent,settings.riverIceFace);
            frost.Build("冰挂霜脊",parent,settings.riverIceLip);
        }
    }
}

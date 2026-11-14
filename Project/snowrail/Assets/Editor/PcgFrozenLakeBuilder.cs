using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class PcgFrozenLakeBuilder
    {
        public const string RootName="六边冰湖开水口";
        [Serializable] public struct Edge {public int frozenCell,waterCell;public Vector3 a,b;}
        [Serializable] sealed class Receipt {public string source="Existing IsLake/Ice and shared protected surface; visual rim only.";public Edge[] edges;}

        public static Edge[] Plan(MapProtectedSurface surface,PcgFrozenLakeProfile style)
        {
            style.Validate();var map=surface.Map;var edges=new List<Edge>();
            if(style.lipWidth>=map.CellW*.5f)throw new InvalidOperationException("冰缘宽度超过本地图半格。");
            foreach(var cell in map.Cells){
                if(!cell.IsLake||cell.Ice==0)continue;
                for(int k=0;k<6;k++){
                    int next=surface.NeighbourAcross(cell.Index,k);
                    if(next<0||!map.Cells[next].IsLake||map.Cells[next].Ice!=0)continue;
                    var a=surface.Corner(cell.Index,k);var b=surface.Corner(cell.Index,(k+1)%6);var mid=(a+b)*.5f;
                    if(map.Placement.Blocks(mid.x,mid.z,false,style.lipWidth))continue;
                    if(Mathf.Abs(surface.Centre(next).y-a.y)>.02f)throw new InvalidOperationException("相邻湖格水位不一致，未添加悬空冰缘。");
                    edges.Add(new Edge{frozenCell=cell.Index,waterCell=next,a=a,b=b});
                }
            }
            return edges.ToArray();
        }
        public static GameObject BuildInto(Transform parent,PcgFrozenLakeProfile style,MapProtectedSurface surface,string folder)
        {
            if(!style||!style.enabled)return null;
            var edges=Plan(surface,style);if(edges.Length==0)return null;
            if(Directory.Exists(folder))throw new IOException("保留已有冰缘产物，请使用新的生成目录："+folder);
            Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            var builder=new JourneyArtGeometry.Builder();
            foreach(var edge in edges){
                var center=surface.Centre(edge.frozenCell);
                var a=edge.a+Vector3.up*style.surfaceLift;var b=edge.b+Vector3.up*style.surfaceLift;
                float ratio=style.lipWidth/(surface.Map.CellW/Mathf.Sqrt(3));
                var ia=Vector3.Lerp(a,center+Vector3.up*style.surfaceLift,ratio);
                var ib=Vector3.Lerp(b,center+Vector3.up*style.surfaceLift,ratio);
                var ta=a+Vector3.up*style.lipHeight;var tb=b+Vector3.up*style.lipHeight;
                builder.Triangle(ia,ib,tb,style.topColor);builder.Triangle(ia,tb,ta,style.topColor);
                builder.Triangle(ta,tb,b,style.edgeColor);builder.Triangle(ta,b,a,style.edgeColor);
            }
            var mesh=builder.Mesh("HexLakeIceRims");AssetDatabase.CreateAsset(mesh,folder+"/IceRims.asset");
            var root=new GameObject(RootName);root.transform.SetParent(parent,false);
            root.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=root.AddComponent<MeshRenderer>();renderer.sharedMaterial=style.material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=true;
            File.WriteAllText(folder+"/ice-boundaries.json",JsonUtility.ToJson(new Receipt{edges=edges},true));
            return root;
        }
    }
}

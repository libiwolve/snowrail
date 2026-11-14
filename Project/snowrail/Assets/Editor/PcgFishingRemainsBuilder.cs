using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    internal static class PcgFishingRemainsBuilder
    {
        internal static Bounds Bounds(PcgFishingRemainsProfile p)
        {
            var source=PcgLandmarkPlacement.PrefabBounds(p.prefab);var rotation=Quaternion.Euler(p.rotation);
            var b=new Bounds(p.position+rotation*source.center,Vector3.zero);
            for(int i=0;i<8;i++)b.Encapsulate(p.position+rotation*(source.center+new Vector3((i&1)==0?-source.extents.x:source.extents.x,(i&2)==0?-source.extents.y:source.extents.y,(i&4)==0?-source.extents.z:source.extents.z)));
            b.Expand(new Vector3(p.waterMargin*2,0,p.waterMargin*2));return b;
        }
        internal static void Validate(PcgWorldPresentation world,MapData map)
        {
            var p=world.fishingRemains;if(!p||!p.enabled)return;p.Validate();
            if(p.terrainRevision!=world.world.mapSource.Revision||p.waterCell>=map.Cells.Length||!map.Layout.Appearances.Contains(p.fishingSettlement))
                throw new InvalidOperationException("废船水面或所属渔村不属于当前沙盘来源。");
            if(!Fits(p,map))throw new InvalidOperationException("废船范围不再是同高敞水湖面，或距岸/渔村过远、缺少现有鱼资源。请重新选址，未修改水域。");
        }
        internal static bool Fits(PcgFishingRemainsProfile p,MapData map)
        {
            var c=map.Cells[p.waterCell];var b=Bounds(p);
            if(!c.IsLake||c.Ice!=0||Mathf.Abs(p.position.y-c.LakeSurface-p.waterlineOffset)>.002f||
                Vector2.Distance(new Vector2(c.X,c.Z),new Vector2(p.position.x,p.position.z))>.01f||
                FlatDistance(p.position,p.fishingSettlement.position)>p.maximumSettlementDistance)return false;
            var ids=PcgFootprintCells.Cover(map,new[]{b},Array.Empty<int>());
            if(ids.Length==0||ids.Any(id=>!map.Cells[id].IsLake||map.Cells[id].Ice!=0||Mathf.Abs(map.Cells[id].LakeSurface-c.LakeSurface)>.01f||map.Placement.Blocks(map.Cells[id].X,map.Cells[id].Z,false)))return false;
            bool shore=false,fish=false;int fishIndex=map.ResourceIndexOf("fish");
            int radius=Mathf.CeilToInt(Mathf.Max(p.maximumShoreDistance,p.fishEvidenceRadius)/1.5f)+2;
            int row=c.Index/map.Cols,col=c.Index%map.Cols;
            for(int r=Mathf.Max(0,row-radius);r<=Mathf.Min(map.Rows-1,row+radius);r++)for(int k=Mathf.Max(0,col-radius);k<=Mathf.Min(map.Cols-1,col+radius);k++)
            {
                var next=map.Cells[r*map.Cols+k];float d=Vector2.Distance(new Vector2(next.X,next.Z),new Vector2(c.X,c.Z));
                if(d<=p.maximumShoreDistance&&!next.HasWater&&!next.IsLake)shore=true;
                if(d<=p.fishEvidenceRadius&&fishIndex>=0&&(next.Resources&(1<<fishIndex))!=0)fish=true;
                if(shore&&fish)return true;
            }
            return false;
        }
        static float FlatDistance(Vector3 a,Vector3 b)=>Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z));
        internal static void Install(Transform parent,PcgWorldPresentation world)
        {
            foreach(var old in parent.GetComponentsInChildren<PcgFishingRemainsLayer>(true))UnityEngine.Object.DestroyImmediate(old.gameObject);
            var p=world.fishingRemains;if(!p||!p.enabled)return;
            var host=new GameObject("水岸遗留 · 废弃捕捞船");host.transform.SetParent(parent,false);
            var layer=host.AddComponent<PcgFishingRemainsLayer>();layer.profile=p;layer.terrainRevision=p.terrainRevision;
            var boat=(GameObject)PrefabUtility.InstantiatePrefab(p.prefab,host.transform);
            boat.transform.SetLocalPositionAndRotation(p.position,Quaternion.Euler(p.rotation));
            PrefabUtility.RecordPrefabInstancePropertyModifications(boat.transform);
        }
    }
}

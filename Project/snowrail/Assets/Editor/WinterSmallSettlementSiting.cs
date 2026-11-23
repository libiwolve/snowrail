using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Editor-only exterior proposals from saved ecology and terrain. Does not publish population data.</summary>
    public static class WinterSmallSettlementSiting
    {
        public static WinterSmallSettlementIntegration.Site[] Propose(MapData map,IMapSurface surface,bool city=false)
        {
            var treeBins=new Dictionary<Vector2Int,int>();
            foreach(var chunk in Object.FindObjectsOfType<MapStreamChunk>().Where(c=>c.forestInstances))
            {
                var data=MapForestFile.Read(Application.streamingAssetsPath+"/WildernessChunks/"+chunk.relativeFile,48L<<20,chunk.forestInstances.revision);
                foreach(var t in data.trees)
                {
                    var key=new Vector2Int(Mathf.FloorToInt(t.position.x/40),Mathf.FloorToInt(t.position.z/40));
                    treeBins.TryGetValue(key,out int count);treeBins[key]=count+1;
                }
            }
            var avoid=map.Layout.Settlements.centers.Select(c=>map.Cells[c.i]).Select(c=>new Vector2(c.X,c.Z)).ToList();
            var mine=Object.FindObjectOfType<PcgMineEntranceLayer>();
            if(mine&&mine.appearance)avoid.Add(new Vector2(mine.appearance.position.x,mine.appearance.position.z));
            avoid.AddRange(Object.FindObjectsOfType<PcgSettlementExteriorLayer>().SelectMany(l=>l.appearances).Select(a=>new Vector2(a.position.x,a.position.z)));
            var result=new List<WinterSmallSettlementIntegration.Site>();
            foreach(string key in city?new[]{"City"}:new[]{"Village","Dwelling"})
            {
                bool village=key=="Village";float radius=city?48:village?19:8;float maxRelief=city?2.5f:1.05f;
                var template=AssetDatabase.LoadAssetAtPath<SettlementGenerationRequest>((city?WinterCityAssets.Folder:WinterSmallSettlementAssets.Folder)+"/"+key+"Request.asset");
                var footprint=city?Footprint(template):new Bounds(Vector3.zero,new Vector3(radius*2,1,radius*2));
                var candidates=new List<(MapCell cell,float score,int trees,float relief,float rail)>();
                for(int row=48;row<map.Rows-48;row+=12)for(int col=48;col<map.Cols-48;col+=12)
                {
                    var c=map.Cells[row*map.Cols+col];var at=new Vector2(c.X,c.Z);
                    if(c.HasWater||c.IsLake||c.WaterDist<8||avoid.Any(v=>Vector2.Distance(v,at)<350))continue;
                    var bin=new Vector2Int(Mathf.FloorToInt(c.X/40),Mathf.FloorToInt(c.Z/40));int trees=0;
                    for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)if(treeBins.TryGetValue(bin+new Vector2Int(x,z),out int n))trees+=n;
                    if(trees<35)continue;
                    var ids=PcgFootprintCells.Cover(map,new[]{new Bounds(new Vector3(c.X,0,c.Z)+footprint.center,footprint.size)},new int[0]);
                    if(ids.Length==0||ids.Any(id=>map.Cells[id].HasWater||map.Cells[id].IsLake||map.Layout.IsSettlementCell(id)))continue;
                    float low=ids.Min(id=>map.Cells[id].Height),high=ids.Max(id=>map.Cells[id].Height);
                    if(high-low>maxRelief)continue;
                    float rail=map.Placement.RailDistance(c.X,c.Z,city?400:130);
                    // A city proposal does not have to sit beside an existing line. Its actual footprint still checks every protected cell.
                    if(city?rail<30:(rail<radius+25||rail>130||map.Placement.Blocks(c.X,c.Z,false,radius)))continue;
                    if(ids.Any(id=>map.Placement.Blocks(map.Cells[id].X,map.Cells[id].Z,false)))continue;
                    float actualLow=float.PositiveInfinity,actualHigh=float.NegativeInfinity;
                    foreach(int id in ids)
                    {
                        var sample=map.Cells[id];if(!surface.TrySample(sample.X,sample.Z,out float y))throw new Exception("提案地表采样失败。");
                        actualLow=Mathf.Min(actualLow,y);actualHigh=Mathf.Max(actualHigh,y);
                    }
                    float relief=actualHigh-actualLow;if(relief>maxRelief)continue;
                    candidates.Add((c,relief*30+(city?0:Mathf.Abs(rail-65)*.15f)-Mathf.Min(trees,250)*.025f,trees,relief,rail));
                }
                WinterSmallSettlementIntegration.Site chosen=null;
                foreach(var candidate in candidates.OrderBy(c=>c.score).ThenBy(c=>c.cell.Index).Take(30))
                {
                    var request=Object.Instantiate(template);request.siteId=candidate.cell.Index;SettlementComposition composition=null;SettlementCompositionBaker.Result fitted=null;
                    try
                    {
                        composition=SettlementRecipeGenerator.Generate(request);fitted=SettlementCompositionBaker.Build(composition,map,surface);
                        chosen=new WinterSmallSettlementIntegration.Site{key=key,cell=candidate.cell.Index,yaw=0,
                            basis=FormattableString.Invariant($"Codex exterior proposal, not DS-approved or authoritative population. {(city?"Industrial shelter appearance; workshop livelihood and imports remain proposed":"Forestry/snowmelt household setting")}: {candidate.trees} saved trees in nearby 120m bins; footprint relief {candidate.relief:F3}m; rail distance {(float.IsPositiveInfinity(candidate.rail)?">400":candidate.rail.ToString("F1",System.Globalization.CultureInfo.InvariantCulture))}m. Existing populated centers/mine and other proposals at least 350m away. No new stop or route.")};
                        break;
                    }
                    catch(InvalidOperationException e){Debug.Log("小聚落提案跳过实际坡面不适宜格 "+candidate.cell.Index+": "+e.Message);}
                    finally{if(fitted!=null)Object.DestroyImmediate(fitted.root);if(composition)Object.DestroyImmediate(composition);Object.DestroyImmediate(request);}
                }
                if(chosen==null)throw new InvalidOperationException("没有找到适宜的小聚落外观提案："+key);
                result.Add(chosen);var selected=map.Cells[chosen.cell];avoid.Add(new Vector2(selected.X,selected.Z));
            }
            return result.ToArray();
        }
        static Bounds Footprint(SettlementGenerationRequest request)
        {
            var composition=SettlementRecipeGenerator.Generate(request);var root=new GameObject("Temporary exterior footprint");
            try
            {
                foreach(var p in composition.modules)
                {
                    var obj=Object.Instantiate(p.prefab,root.transform);obj.transform.localPosition=p.offset;obj.transform.localRotation=Quaternion.Euler(0,p.yaw,0);obj.transform.localScale=p.scale;
                }
                var bounds=SettlementCompositionBaker.BoundsOf(root);bounds.Expand(new Vector3(1.5f,0,1.5f));return bounds;
            }
            finally{Object.DestroyImmediate(root);Object.DestroyImmediate(composition);}
        }
    }
}

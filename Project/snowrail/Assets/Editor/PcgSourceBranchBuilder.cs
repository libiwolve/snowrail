using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Builds branch exteriors from prepared world data without opening or copying a local scene.</summary>
    public static class PcgSourceBranchBuilder
    {
        public static GameObject Build(PcgBranchLayout branch,IMapSurface surface,Transform parent,string folder,string relative)
        {
            if(Directory.Exists(folder)||Directory.Exists("Assets/StreamingAssets/WildernessChunks/"+relative))
                throw new IOException("支线输出已经存在，保留本地生成结果。");
            var config=branch.Configuration;var doc=branch.Document;
            var spline=new TrainRailSpline(branch.LocalPoints.ToArray(),doc.step,1,0,0,0);
            var engineering=WinterBranchEngineering.Build(config,spline,surface,doc.railTopOffsetM);
            try
            {
                if(!engineering.spans.Select(s=>new Vector2(s.from,s.to)).SequenceEqual(branch.BridgeSpans))
                    throw new InvalidOperationException("重新生成的桥跨与统一支线源不同。");
                if(engineering.zones.Count!=branch.Clearance.Count||engineering.zones.Where((z,i)=>z.bounds!=branch.Clearance[i].bounds).Any())
                    throw new InvalidOperationException("重新生成的轨道净空与统一支线源不同。");
                var actual=PcgFootprintCells.Cover(surface.Map,engineering.zones.Select(z=>z.bounds),new int[0]);
                if(!actual.OrderBy(i=>i).SequenceEqual(branch.ReservedCells.OrderBy(i=>i)))throw new InvalidOperationException("支线净空格与最终工程不同。");
                if(engineering.physicalFootprints.Any(b=>config.destination.zones.Any(z=>Overlap(b,z.bounds))))
                    throw new InvalidOperationException("支线工程与目的地建筑相撞。");
                Directory.CreateDirectory(folder);AssetDatabase.Refresh();
                var root=new GameObject(doc.pathId);root.transform.SetParent(parent,false);
                var profile=config.world.railSurface;
                var steel=new PcgWhiteWorldStream("支线钢轨与枕木",root.transform,folder+"/Rail",relative+"/Rail",profile.detail,profile.budget,profile.material,profile.material);
                int count=0;foreach(var part in PcgRailSurfaceGeometry.Build(doc.curve,config.world.world.mapSource.RootOffset,doc.railTopOffsetM,profile))
                    using(part)steel.Add(part.near,part.overview,"BranchRail"+(count++).ToString("D3"));
                steel.Complete();
                var supports=new PcgWhiteWorldStream("支线路基与短桥",root.transform,folder+"/Engineering",relative+"/Engineering",profile.detail,profile.budget,profile.material,profile.material);
                foreach(var mesh in engineering.meshes)supports.Add(mesh,mesh,mesh.name);
                supports.Complete();
                var layer=root.AddComponent<PcgBranchExteriorLayer>();layer.configuration=config;layer.generatedDelta=config.finalDelta;
                layer.curveSha256=config.expectedCurveSha256;layer.deltaSha256=config.expectedFinalDeltaSha256;layer.bridgeSpans=branch.BridgeSpans.ToArray();
                WinterBranchFurniture.Build(config,spline,doc.railTopOffsetM,layer.bridgeSpans,root.transform);
                return root;
            }
            finally{foreach(var mesh in engineering.meshes)Object.DestroyImmediate(mesh);}
        }
        static bool Overlap(Bounds a,Bounds b)=>a.min.x<b.max.x&&a.max.x>b.min.x&&a.min.z<b.max.z&&a.max.z>b.min.z;
    }
}

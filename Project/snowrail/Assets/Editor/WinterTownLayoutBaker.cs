using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Shared transaction for local town rearrangements inside the registered site footprint.
    public static class WinterTownLayoutBaker
    {
        public static void Apply(string town,Action<SettlementComposition> configure,string label,string batch)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请在编辑状态修改镇中心。");
            var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            var map=world.world.LoadMapData();var rail=world.world.LoadFinalRail(map);var stations=world.world.LoadStations(map,rail);
            var landscape=world.landscape.Read(map,world.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
            var surface=new MapProtectedSurface(map,world.sharedSurface,landscape.Delta);
            PcgPlacePreparation.Apply(world.places,world.world,map,surface,rail.File.pHash,stations.SourceHash,world.landscape);
            var appearance=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(town+"/Site/Appearance.asset");
            var originals=new[]{AssetDatabase.LoadAssetAtPath<SettlementComposition>(town+"/Composition.asset"),AssetDatabase.LoadAssetAtPath<SettlementComposition>(town+"/Site/Composition.asset")};
            if(!appearance||originals.Any(r=>!r))throw new InvalidOperationException("城镇源配方缺失。");
            var copies=originals.Select(Object.Instantiate).ToArray();SettlementCompositionBaker.Result result=null;
            string[] paths={town+"/Composition.asset",town+"/Site/Composition.asset",town+"/Site/Settlement.prefab"};
            string backup=Path.GetFullPath("../../美术/主项目集成-2026-11-13/"+batch+"/backup/"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(backup);for(int i=0;i<paths.Length;i++)File.Copy(paths[i],backup+"/"+i+"-"+Path.GetFileName(paths[i]));
            try
            {
                foreach(var c in copies)configure(c);
                result=SettlementCompositionBaker.Build(copies[1],map,surface);SettlementGenerationChecks.Geometry(copies[1],result,map);
                var bounds=SettlementCompositionBaker.BoundsOf(result.root);var reserved=appearance.zones[0].bounds;
                foreach(var z in appearance.zones)reserved.Encapsulate(z.bounds);
                if(bounds.min.x<reserved.min.x||bounds.max.x>reserved.max.x||bounds.min.z<reserved.min.z||bounds.max.z>reserved.max.z||bounds.max.y>reserved.max.y+.01f)
                    throw new InvalidOperationException("布局超出已有镇区范围，请局部调整。");
                if(Vector3.Distance(result.root.transform.position,appearance.position)>.002f)throw new InvalidOperationException("镇中心地表原点改变。");
                result.root.transform.position=Vector3.zero;
                if(!PrefabUtility.SaveAsPrefabAsset(result.root,paths[2]))throw new IOException("城镇新布局未保存。");
                for(int i=0;i<copies.Length;i++){copies[i].name=originals[i].name;EditorUtility.CopySerialized(copies[i],originals[i]);EditorUtility.SetDirty(originals[i]);AssetDatabase.SaveAssetIfDirty(originals[i]);}
                File.WriteAllText(backup+"/applied.txt",label+"; root and site recipes and source prefab saved; original appearance occupancy preserved.");
                Debug.Log(label);
            }
            catch{for(int i=0;i<paths.Length;i++){File.Copy(backup+"/"+i+"-"+Path.GetFileName(paths[i]),paths[i],true);AssetDatabase.ImportAsset(paths[i],ImportAssetOptions.ForceUpdate);}throw;}
            finally{if(result?.root)Object.DestroyImmediate(result.root);foreach(var c in copies)Object.DestroyImmediate(c);}
        }
    }
}

using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class SettlementMapIntegrationChecks
    {
        public static void Run()
        {
            // This test registers the new appearance only in the validation project, then restores its settings.
            var settings=AssetDatabase.LoadAssetAtPath<PcgSettings>(TerraceTownReview.SettingsPath);
            var legacy=AssetDatabase.LoadAssetAtPath<PcgSettings>("Assets/Settings/PcgSettings.asset");
            var catalog=settings.settlementCatalog;
            var saved=Object.Instantiate(settings);var savedLegacy=Object.Instantiate(legacy);var savedCatalog=Object.Instantiate(catalog);
            var request=AssetDatabase.LoadAssetAtPath<SettlementGenerationRequest>(SettlementGenerationAssets.Root+"/Validated_18974_Street.asset");
            if(!request)throw new Exception("缺少真实地块通过的候选配置。");
            GameObject root=null;
            try
            {
                Selection.activeObject=request;SettlementMapBaker.BakeSelected();
                var map=SettlementMapBaker.LoadMap(settings);
                if(!map.Settlements.TryGet(18974,out var info)||!info.HasDefinition||info.FacilityCount(SettlementFacility.Housing)!=7)throw new Exception("生成设定未接入读取接口。");
                var appearance=settings.siteAppearances.Single(s=>s.centerCell==18974);
                if(!info.Footprint.SequenceEqual(map.Layout.Footprint(18974).OrderBy(i=>i)))throw new Exception("行政占地来源不一致。");
                foreach(var zone in appearance.zones)if(!map.Placement.Blocks(zone.bounds.center.x,zone.bounds.center.z))throw new Exception("新增外观未接入净空。");
                root=new GameObject("Temporary registered settlement check");
                var mat=AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PCG/Terrain_山.mat");
                new SettlementLayer().Build(new PcgContext(map,settings,root.transform,new[]{mat},null));
                if(root.GetComponentsInChildren<Transform>().Count(t=>t.name.StartsWith("[Town"))!=3)throw new Exception("新旧三个已登记聚落未同时实例化。");
                File.WriteAllText(Path.Combine(SettlementGenerationPreview.Output,"integration-verified.txt"),
                    "PASS: validated 18974 request baked and registered; read-only facts, shared footprint, placement zones and SettlementLayer all consumed it.\n"+
                    "PASS: both existing appearances plus generated appearance instantiated together (3).\n"+
                    "Registration is a test: original settings/catalog restored. Candidate assets retained for review. Main Sandbox not rewritten.\n");
            }
            finally
            {
                if(root){foreach(var f in root.GetComponentsInChildren<MeshFilter>())if(f.sharedMesh&&!AssetDatabase.Contains(f.sharedMesh))Object.DestroyImmediate(f.sharedMesh);Object.DestroyImmediate(root);}
                EditorUtility.CopySerialized(saved,settings);settings.name="PcgSettings";EditorUtility.SetDirty(settings);
                EditorUtility.CopySerialized(savedLegacy,legacy);legacy.name="PcgSettings";EditorUtility.SetDirty(legacy);
                EditorUtility.CopySerialized(savedCatalog,catalog);catalog.name="SettlementCatalog";EditorUtility.SetDirty(catalog);
                Object.DestroyImmediate(saved);Object.DestroyImmediate(savedLegacy);Object.DestroyImmediate(savedCatalog);
                AssetDatabase.SaveAssets();
            }
            foreach(string folder in new[]{SettlementGenerationAssets.Root,SettlementGenerationPreview.Root})
            foreach(string guid in AssetDatabase.FindAssets("t:ScriptableObject",new[]{folder}))
            {
                string path=AssetDatabase.GUIDToAssetPath(guid);var asset=AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
                string expected=Path.GetFileNameWithoutExtension(path);
                if(asset.name!=expected){asset.name=expected;EditorUtility.SetDirty(asset);}
            }
            AssetDatabase.SaveAssets();Debug.Log("SETTLEMENT_MAP_INTEGRATION_VERIFIED");
        }
    }
}

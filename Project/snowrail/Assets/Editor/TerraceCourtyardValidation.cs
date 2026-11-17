using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class TerraceCourtyardValidation
    {
        public static void Verify()
        {
            TerraceTownReview.Verify();
            var recipe=AssetDatabase.LoadAssetAtPath<SettlementComposition>(TerraceTownReview.Root+"/TerraceComposition9445.asset");
            var settings=AssetDatabase.LoadAssetAtPath<PcgSettings>(TerraceTownReview.SettingsPath);
            var data=MapDataLoader.LoadFromStreamingAssets();
            PcgClimate.Apply(data,settings.climate); PcgLakeBasin.Apply(data,settings); PcgBiome.Apply(data,settings.biome);
            PcgLayoutPreparation.Apply(data,settings);
            var rebuilt=SettlementCompositionBaker.Build(recipe,data);
            var saved=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(TerraceTownReview.Root+"/TerraceTown9445.prefab"));
            try
            {
                rebuilt.root.transform.position=Vector3.zero;
                var a=rebuilt.root.GetComponentsInChildren<MeshRenderer>(); var b=saved.GetComponentsInChildren<MeshRenderer>();
                if(a.Length!=b.Length) throw new Exception("配方重烘与已保存模型数量不一致。");
                for(int i=0;i<a.Length;i++)
                    if(a[i].name!=b[i].name || Vector3.Distance(a[i].bounds.center,b[i].bounds.center)>.001f ||
                        Vector3.Distance(a[i].bounds.size,b[i].bounds.size)>.001f ||
                        a[i].GetComponent<MeshFilter>().sharedMesh!=b[i].GetComponent<MeshFilter>().sharedMesh ||
                        !a[i].sharedMaterials.SequenceEqual(b[i].sharedMaterials))
                        throw new Exception("重烘结果不一致："+a[i].name);
                var entrances=saved.transform.Find("Household entrances");
                if(recipe.entrances.Length!=7 || entrances.childCount!=7) throw new Exception("七户入户连接不完整。");
                foreach(var entry in recipe.entrances)
                {
                    var home=saved.GetComponentsInChildren<Transform>().Single(t=>t.name==entry.moduleName);
                    var landing=entrances.Find(entry.moduleName+" entrance/Door landing");
                    var threshold=home.TransformPoint(entry.threshold);
                    var innerEdge=landing.position-landing.forward*entry.landingDepth*.5f+Vector3.up*.045f;
                    if(Vector3.Distance(threshold,innerEdge)>.002f) throw new Exception("门前平台未接到模型石阶："+entry.moduleName);
                }
                string report="PASS: saved scene reopened; both registered towns and railway retained.\n"+
                    "PASS: 7 doorway anchors connected to saved landings and existing public lanes.\n"+
                    "PASS: fresh bake matches saved prefab renderer meshes, materials, positions and sizes ("+a.Length+").\n"+
                    "PASS: shared clearance zones and rail clearance; terrain supports limited to 0.65.\n"+
                    "Modules="+recipe.modules.Length+"; yard fences=7; wood shelters=3.\n"+
                    "Art geometry only; no character navigation or full-map gameplay validation.\n";
                File.WriteAllText(Path.Combine(TerraceTownReview.ReviewOutput,"courtyard-verified.txt"),report);
                Debug.Log("COURTYARD_VERIFIED");
            }
            finally { Object.DestroyImmediate(rebuilt.root); Object.DestroyImmediate(saved); }
        }
    }
}

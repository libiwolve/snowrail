using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    internal static class WinterHabitationInventory
    {
        internal static PcgSiteAppearance[] Sites()
        {
            var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            return world.world.settings.siteAppearances.Concat(world.places.bindings.Where(b=>!b.placeId.Contains("-mine-")).Select(b=>b.appearance)).Distinct().ToArray();
        }
        [MenuItem("Snowrail/聚落/读取现役住宅外观来源")]
        static void Capture()
        {
            string folder=Path.GetFullPath("../../美术/主项目集成-2026-11-14/settlement-habitation");Directory.CreateDirectory(folder);
            using(var writer=new StreamWriter(folder+"/inventory.txt"))foreach(var site in Sites())
            {
                writer.WriteLine("SITE "+site.centerCell+" "+AssetDatabase.GetAssetPath(site.prefab));
                var root=PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(site.prefab));
                try
                {
                    foreach(var t in root.GetComponentsInChildren<Transform>(true).Where(t=>t!=root.transform&&PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)))
                    {
                        var source=PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                        writer.WriteLine("  "+t.name+" => "+AssetDatabase.GetAssetPath(source));
                        writer.WriteLine("    WINDOWS: "+string.Join("; ",t.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.Contains("窗")||r.name.ToLowerInvariant().Contains("window")).Select(r=>r.name+"/"+r.sharedMaterial?.name).Distinct()));
                    }
                }
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            Debug.Log("住宅来源已记录："+folder);
        }
    }
}

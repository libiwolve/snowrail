using System.Reflection;
using System.Linq;
using UnityEditor;
using Snowrail.Map.PCG;
namespace Snowrail.ArtTools
{
    public static class SettlementDraftSetup
    {
        public static void Run()
        {
            var kit=AssetDatabase.LoadAssetAtPath<SettlementArtKit>(SettlementGenerationAssets.Root+"/Town_ArtKit.asset");
            typeof(SettlementGenerationAssets).GetMethod("BuildKit",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{kit});
            EditorUtility.SetDirty(kit);
            var catalog=AssetDatabase.LoadAssetAtPath<SettlementCatalog>(SettlementGenerationAssets.Root+"/SettlementCatalog.asset");
            foreach(var b in catalog.sites)b.displayName=b.siteId==9445 ? "坡台暖院" : "河湾暖站";
            EditorUtility.SetDirty(catalog);
            var river=AssetDatabase.LoadAssetAtPath<SettlementDefinition>(SettlementGenerationAssets.Root+"/Town_RiverSupply.asset");
            if(river.Count(SettlementFacility.Greenhouse)==0)
                river.facilities=river.facilities.Concat(new[]{new SettlementFacilityCount{facility=SettlementFacility.Greenhouse,count=1}}).ToArray();
            EditorUtility.SetDirty(river);
            var terraces=AssetDatabase.LoadAssetAtPath<SettlementLayoutPattern>(SettlementGenerationAssets.Root+"/Layout_Terraces.asset");
            typeof(SettlementGenerationAssets).GetMethod("Terraces",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{terraces});
            EditorUtility.SetDirty(terraces);
            foreach(string shape in new[]{"Court","Terraces","Street"})
            {
                var r=AssetDatabase.LoadAssetAtPath<SettlementGenerationRequest>(SettlementGenerationAssets.Root+"/Generate_Layout_"+shape+".asset");
                r.siteId=18974;EditorUtility.SetDirty(r);
                if(shape!="Terraces")
                {
                    foreach(var row in r.layout.rows)if(row.id=="water")row.start=row.end=new UnityEngine.Vector2(-1.2f,-.8f);
                    foreach(var row in r.layout.rows)if(row.id=="platform")row.start=row.end=new UnityEngine.Vector2(-3,3.2f);
                }
                EditorUtility.SetDirty(r.layout);
            }
            AssetDatabase.SaveAssets();SettlementGenerationPreview.Build();SettlementRealSiteReview.Run();
        }
    }
}

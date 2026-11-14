using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class ThirdTownReview
    {
        public const string Root="Assets/Art/ThirdTown18974";
        public static void Build()
        {
            Directory.CreateDirectory(TerraceTownReview.ReviewOutput);
            var request=ThirdTownAssets.Install();
            request.layout.rows.Single(r=>r.id=="power").start=request.layout.rows.Single(r=>r.id=="power").end=new Vector2(6.2f,-9);
            EditorUtility.SetDirty(request.layout);AssetDatabase.SaveAssets();
            Selection.activeObject=request;SettlementMapBaker.BakeSelected();
            EditorSceneManager.OpenScene(TerraceTownReview.ScenePath);
            var root=Object.FindObjectsOfType<Transform>().Single(t=>t.name=="[PCG]");
            var settings=AssetDatabase.LoadAssetAtPath<PcgSettings>(TerraceTownReview.SettingsPath);
            var map=SettlementMapBaker.LoadMap(settings);
            var staging=new GameObject("Third town staging");staging.transform.SetParent(root,false);
            var terrain=Enumerable.Range(0,6).Select(i=>AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PCG/Terrain_"+MapData.TerrainName(i)+".mat")).ToArray();
            var context=new PcgContext(map,settings,staging.transform,terrain,null);
            foreach(var layer in new IPcgLayer[]{new SettlementLayer(),new TreeLayer(),new BushLayer(),new SoilLayer()})layer.Build(context);
            foreach(var child in staging.transform.Cast<Transform>().ToArray())
            {var old=root.Find(child.name);if(old)Object.DestroyImmediate(old.gameObject);child.SetParent(root,false);}
            Object.DestroyImmediate(staging);
            var site=settings.siteAppearances.Single(a=>a.centerCell==18974);
            TerraceTownReview.Capture(root,site.position+new Vector3(8,1,-4),18,"03-redesign.png",20);
            TerraceTownReview.Capture(root,site.position+new Vector3(4,1,-2),12,"04-station.png",-45);
            Debug.Log("THIRD_TOWN_BUILD_DONE");
        }
        public static void Survey()
        {
            Directory.CreateDirectory(TerraceTownReview.ReviewOutput);
            EditorSceneManager.OpenScene(TerraceTownReview.ScenePath);
            var root=Object.FindObjectsOfType<Transform>().Single(t=>t.name=="[PCG]");
            var settings=AssetDatabase.LoadAssetAtPath<PcgSettings>(TerraceTownReview.SettingsPath);
            var map=SettlementMapBaker.LoadMap(settings);
            var request=AssetDatabase.LoadAssetAtPath<SettlementGenerationRequest>(SettlementGenerationAssets.Root+"/Validated_18974_Street.asset");
            var recipe=SettlementRecipeGenerator.Generate(request);
            var result=SettlementMapBaker.Prepare(request,recipe,map);
            var origin=result.root.transform.position;
            result.root.transform.SetParent(root,false);result.root.transform.localPosition=origin;
            var report=root.Cast<Transform>().Select(t=>t.name+" children="+t.childCount).ToList();
            foreach(var m in recipe.modules)
            {var p=origin+m.offset;report.Add(m.name+" map="+p+" rail="+map.Placement.RailDistance(p.x,p.z,20));}
            var cell=map.Layout.Cells[18974];report.Add("Site center="+new Vector3(cell.X,cell.Height,cell.Z));
            report.Add("Bounds="+SettlementCompositionBaker.BoundsOf(result.root));
            File.WriteAllLines(Path.Combine(TerraceTownReview.ReviewOutput,"survey.txt"),report);
            TerraceTownReview.Capture(root,origin+new Vector3(14,1,0),26,"01-before-context.png",20);
            TerraceTownReview.Capture(root,origin+new Vector3(19,1,-1),15,"02-candidate.png",20);
            Debug.Log("THIRD_TOWN_SURVEY_DONE");
        }
    }
}

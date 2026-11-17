using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class ThirdTownValidation
    {
        public static void Run()
        {
            var settings=AssetDatabase.LoadAssetAtPath<PcgSettings>(TerraceTownReview.SettingsPath);
            var map=SettlementMapBaker.LoadMap(settings);
            var request=AssetDatabase.LoadAssetAtPath<SettlementGenerationRequest>(SettlementGenerationAssets.Root+"/Generate_RailSupply18974.asset");
            var recipe=SettlementRecipeGenerator.Generate(request);var copy=SettlementRecipeGenerator.Generate(request);
            var report=new List<string>();
            try
            {
                if(JsonUtility.ToJson(recipe)!=JsonUtility.ToJson(copy))throw new Exception("作业区生成不确定。");
                var baked=SettlementMapBaker.Prepare(request,recipe,map);
                try
                {
                    report.AddRange(baked.notes.Where(n=>n.StartsWith("ENTRY")));
                    if(recipe.entrances.Length!=7)throw new Exception("入口数量错误。");
                    var platform=recipe.modules.Single(m=>m.name=="platform/0");
                    var p=baked.root.transform.position+platform.offset;
                    float best=float.PositiveInfinity;Vector2 tangent=Vector2.zero;
                    foreach(var path in map.Layout.Paths)for(int i=1;i<path.p.Length;i++)
                    {
                        var a=map.Layout.Cells[path.p[i-1]];var b=map.Layout.Cells[path.p[i]];
                        var start=new Vector2(a.X,a.Z);var d=new Vector2(b.X-a.X,b.Z-a.Z);var q=new Vector2(p.x,p.z);
                        float distance=Vector2.Distance(q,start+d*Mathf.Clamp01(Vector2.Dot(q-start,d)/d.sqrMagnitude));
                        if(distance<best){best=distance;tangent=d.normalized;}
                    }
                    var direction=Quaternion.Euler(0,platform.yaw,0)*Vector3.right;
                    float alignment=Mathf.Abs(Vector2.Dot(tangent,new Vector2(direction.x,direction.z)));
                    if(best>1.8f || alignment<.98f || request.offset.magnitude>8)throw new Exception("站区偏移或方向不合理。");
                    report.Add("PASS platform center to main-line segment="+best.ToString("F3")+", tangent alignment="+alignment.ToString("F4")+", site offset="+request.offset);
                    report.Add("PASS required facilities="+request.definition.facilities.Sum(f=>f.count)+", dressed modules="+recipe.modules.Length+"; paths/rail/water/terrain checks passed.");
                }
                finally{Object.DestroyImmediate(baked.root);}
                if(!map.Settlements.TryGet(18974,out var info) || info.Livelihood!=SettlementLivelihood.Transport || info.FacilityCount(SettlementFacility.Warehouse)!=2 || !info.Footprint.SequenceEqual(map.Layout.Footprint(18974).OrderBy(i=>i)))throw new Exception("补给镇设定或占地不一致。");
                var site=settings.siteAppearances.Single(a=>a.centerCell==18974);
                var points=new List<Vector2>();var blocked=new List<bool>();
                for(float x=site.position.x-15;x<site.position.x+30;x+=.4f)for(float z=site.position.z-25;z<site.position.z+20;z+=.4f)
                {points.Add(new Vector2(x,z));blocked.Add(map.Placement.Blocks(x,z,true));}
                float width=site.treeTransitionWidth;int thinned=0;
                try
                {
                    site.treeTransitionWidth=0;
                    for(int i=0;i<points.Count;i++)
                    {
                        bool original=map.Placement.Blocks(points[i].x,points[i].y,true);
                        if(original && !blocked[i])throw new Exception("林缘配置意外增加了树木。");
                        if(!original && blocked[i])thinned++;
                    }
                }
                finally{site.treeTransitionWidth=width;}
                if(thinned<30 || map.Placement.TreeDensity(0,0)!=1)throw new Exception("林缘过渡未生效或影响远处森林。");
                for(int i=0;i<points.Count;i++)if(blocked[i]!=map.Placement.Blocks(points[i].x,points[i].y,true))throw new Exception("林缘过渡不确定。");
                report.Add("PASS forest transition deterministically thins "+thinned+" of "+points.Count+" sampled positions; no added trees; distant forest unchanged.");
            }
            finally{Object.DestroyImmediate(recipe);Object.DestroyImmediate(copy);}
            EditorSceneManager.OpenScene(TerraceTownReview.ScenePath);
            var root=Object.FindObjectsOfType<Transform>().Single(t=>t.name=="[PCG]");
            foreach(int id in new[]{9445,12941,18974})
                if(root.Find("[PCG聚落]").Cast<Transform>().Count(t=>t.name.StartsWith("[Town"+id+"]"))!=1)throw new Exception("城镇保存后重复或缺失："+id);
            foreach(var f in root.GetComponentsInChildren<MeshFilter>(true))
                if(!f.sharedMesh || f.GetComponent<Renderer>().sharedMaterials.Any(m=>!m))throw new Exception("保存后模型或材质缺失。");
            report.Add("PASS saved Sandbox reopened: three unique towns, meshes/materials resolved.");
            File.WriteAllLines(Path.Combine(ThirdTownSceneIntegration.Output,"third-town-verified.txt"),report);
            var requests=new[]{"Court","Terraces","Street"}.Select(n=>AssetDatabase.LoadAssetAtPath<SettlementGenerationRequest>(SettlementGenerationAssets.Root+"/Generate_Layout_"+n+".asset")).ToArray();
            SettlementGenerationChecks.Run(requests);
            Debug.Log("THIRD_TOWN_VERIFIED");
        }
    }
}

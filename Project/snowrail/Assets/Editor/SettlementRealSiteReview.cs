using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class SettlementRealSiteReview
    {
        public static void Run()
        {
            var settings=AssetDatabase.LoadAssetAtPath<PcgSettings>(TerraceTownReview.SettingsPath);
            var map=SettlementMapBaker.LoadMap(settings);var report=new List<string>();
            foreach(var pair in new[]{(9445,"Terraces"),(18974,"Street"),(28039,"Court")})
            {
                var source=AssetDatabase.LoadAssetAtPath<SettlementGenerationRequest>(SettlementGenerationAssets.Root+"/Generate_Layout_"+pair.Item2+".asset");
                var request=Object.Instantiate(source);request.siteId=pair.Item1;
                if(pair.Item1==9445)request.art=AssetDatabase.LoadAssetAtPath<SettlementArtKit>(SettlementGenerationAssets.Root+"/Town_StructuresOnly.asset");
                bool found=false;var errors=new Dictionary<string,int>();
                try
                {
                    foreach(float yaw in pair.Item1==9445 ? new[]{0f} : pair.Item1==18974 ? new[]{0f} : new[]{180f,90f})
                    {
                        if(found)break;
                        foreach(float x in pair.Item1==9445 ? new[]{0f} : pair.Item1==18974 ? new[]{18f,17f,19f,16f,20f,15f} : new[]{-4f,0f,4f})
                        {
                            if(found)break;
                            foreach(float z in pair.Item1==9445 ? new[]{0f} : pair.Item1==18974 ? new[]{6f,5f,7f,8f,9f,4f} : new[]{12f,14f})
                            {
                                request.orientation=yaw;request.offset=new Vector2(x,z);
                                var recipe=SettlementRecipeGenerator.Generate(request);SettlementCompositionBaker.Result baked=null;
                                try
                                {
                                    baked=SettlementMapBaker.Prepare(request,recipe,map);
                                    string key="Validated_"+pair.Item1+"_"+pair.Item2;
                                    request.name=key;
                                    var existing=AssetDatabase.LoadAssetAtPath<SettlementGenerationRequest>(SettlementGenerationAssets.Root+"/"+key+".asset");
                                    if(existing)EditorUtility.CopySerialized(request,existing);
                                    else {existing=Object.Instantiate(request);AssetDatabase.CreateAsset(existing,SettlementGenerationAssets.Root+"/"+key+".asset");}
                                    EditorUtility.SetDirty(existing);baked.root.transform.position=Vector3.zero;
                                    PrefabUtility.SaveAsPrefabAsset(baked.root,SettlementGenerationPreview.Root+"/"+key+".prefab");
                                    report.Add("PASS site="+pair.Item1+" layout="+pair.Item2+" yaw="+yaw+" offset="+request.offset+" modules="+recipe.modules.Length);
                                    report.AddRange(baked.notes.Where(n=>n.StartsWith("ENTRY")));
                                    found=true;break;
                                }
                                catch(InvalidOperationException e){if(!errors.ContainsKey(e.Message))errors[e.Message]=0;errors[e.Message]++;}
                                finally{if(baked!=null)Object.DestroyImmediate(baked.root);Object.DestroyImmediate(recipe);}
                            }
                        }
                    }
                    if(!found)report.Add("NO FIT site="+pair.Item1+" "+string.Join(" | ",errors.Select(p=>p.Key+":"+p.Value)));
                }
                finally{Object.DestroyImmediate(request);}
            }
            AssetDatabase.SaveAssets();File.WriteAllLines(Path.Combine(SettlementGenerationPreview.Output,"real-sites.txt"),report);
            if(report.Count(r=>r.StartsWith("PASS site="))<1)throw new Exception("真实地块未找到可用布局；见 real-sites.txt。");
            Debug.Log("REAL_SETTLEMENT_SITES_VERIFIED");
        }
    }
}

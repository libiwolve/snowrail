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
    public static class WinterSettlementSilhouettes
    {
        const string Folder="Assets/Art/WinterSettlementSilhouetteBindings";
        [MenuItem("Snowrail/聚落/接入市镇工业轮廓")]
        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请在编辑状态接入聚落外观。");
            var city=WinterCitySilhouetteModels.Ensure();var town=WinterTownSilhouetteModels.Ensure();
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            Bind("Transport","Assets/Art/WinterRegionalCities/Transport","City",null,"freightDepot",city[0]);
            Bind("Mining","Assets/Art/WinterRegionalCities/Mining","City",null,"oreLoader",city[1]);
            Bind("Timber","Assets/Art/WinterAdditionalTowns/Timber","Settlement","timberStore/0",null,town[0]);
            Bind("Supply","Assets/Art/WinterAdditionalTowns/Supply","Settlement","workshop/0",null,town[1]);
            Debug.Log("四类市镇工业轮廓已写回实际源prefab、根模板、地点配方与城市ArtKit；既有占地和住区保持。");
        }

        static void Bind(string key,string root,string prefabName,string moduleName,string kitId,GameObject model)
        {
            var recipes=new[]{Need<SettlementComposition>(root+"/Composition.asset"),Need<SettlementComposition>(root+"/Site/Composition.asset")};
            var kit=kitId==null?null:Need<SettlementArtKit>(root+"/ArtKit.asset");
            var old=kit?kit.modules.Single(m=>m.id==kitId).prefab:recipes[1].modules.Single(m=>m.name==moduleName).prefab;
            string wrapperPath=Folder+"/"+key+".prefab";
            if(AssetDatabase.GetAssetPath(old)==wrapperPath)return;
            var names=recipes[1].modules.Where(m=>moduleName==null?m.prefab==old:m.name==moduleName).Select(m=>m.name).ToArray();
            if(names.Length==0||recipes.Any(r=>names.Any(n=>r.modules.Count(m=>m.name==n)!=1)))throw new InvalidOperationException("聚落工业模块不一致："+key);
            var oldMeasure=Object.Instantiate(old);var holder=new GameObject(key);
            GameObject wrapper;
            try
            {
                oldMeasure.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);oldMeasure.transform.localScale=Vector3.one;
                var before=SettlementCompositionBaker.BoundsOf(oldMeasure);
                var child=(GameObject)PrefabUtility.InstantiatePrefab(model,holder.transform);
                var bounds=SettlementCompositionBaker.BoundsOf(child);
                float scale=Mathf.Min(before.size.x/bounds.size.x,before.size.z/bounds.size.z)*.99f;
                child.transform.localScale=Vector3.one*scale;bounds=SettlementCompositionBaker.BoundsOf(child);
                child.transform.localPosition+=new Vector3(before.center.x-bounds.center.x,before.min.y-bounds.min.y,before.center.z-bounds.center.z);
                PrefabUtility.RecordPrefabInstancePropertyModifications(child.transform);
                wrapper=PrefabUtility.SaveAsPrefabAsset(holder,wrapperPath);
                if(!wrapper)throw new IOException("工业轮廓适配未保存："+key);
            }
            finally{Object.DestroyImmediate(oldMeasure);Object.DestroyImmediate(holder);}
            string sitePath=root+"/Site/"+prefabName+".prefab";
            var paths=new List<string>{sitePath,root+"/Composition.asset",root+"/Site/Composition.asset"};
            if(kit)paths.Add(root+"/ArtKit.asset");
            string backup=Path.GetFullPath("../../美术/主项目集成-2026-11-13/settlement-silhouettes/backup/"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+key);
            Directory.CreateDirectory(backup);
            for(int i=0;i<paths.Count;i++)File.Copy(paths[i],backup+"/"+i+"-"+Path.GetFileName(paths[i]));
            var site=PrefabUtility.LoadPrefabContents(sitePath);
            try
            {
                foreach(string name in names)
                {
                    var host=site.GetComponentsInChildren<Transform>().Single(t=>t.name==name);
                    var before=SettlementCompositionBaker.BoundsOf(host.gameObject);
                    var next=(GameObject)PrefabUtility.InstantiatePrefab(wrapper,host.parent);next.name=name;
                    next.transform.localPosition=host.localPosition;next.transform.localRotation=host.localRotation;next.transform.localScale=host.localScale;
                    var after=SettlementCompositionBaker.BoundsOf(next);
                    if(after.min.x<before.min.x-.003f||after.max.x>before.max.x+.003f||after.min.z<before.min.z-.003f||after.max.z>before.max.z+.003f||Mathf.Abs(after.min.y-before.min.y)>.003f)
                        throw new InvalidOperationException("轮廓超出现有作业位置："+name);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(next.transform);Object.DestroyImmediate(host.gameObject);
                    foreach(var recipe in recipes)recipe.modules.Single(m=>m.name==name).prefab=wrapper;
                }
                var appearance=Need<PcgSiteAppearance>(root+"/Site/Appearance.asset");
                var extent=SettlementCompositionBaker.BoundsOf(site);extent.center+=appearance.position;
                // The unchanged broad settlement footprint already contains the city's taller homes.
                if(extent.max.y>appearance.zones.Max(z=>z.bounds.max.y)+.05f)
                    throw new InvalidOperationException("工业轮廓超过已有聚落高度范围："+key);
                if(!PrefabUtility.SaveAsPrefabAsset(site,sitePath))throw new IOException("工业轮廓源保存失败："+key);
                foreach(var recipe in recipes){EditorUtility.SetDirty(recipe);AssetDatabase.SaveAssetIfDirty(recipe);}
                if(kit){kit.modules.Single(m=>m.id==kitId).prefab=wrapper;EditorUtility.SetDirty(kit);AssetDatabase.SaveAssetIfDirty(kit);}
                File.WriteAllText(backup+"/applied.txt",key+"; replaced="+string.Join(",",names)+"; source="+wrapperPath+"; existing module pivots, scales, XZ occupancy and ground levels retained.");
            }
            catch
            {
                for(int i=0;i<paths.Count;i++){File.Copy(backup+"/"+i+"-"+Path.GetFileName(paths[i]),paths[i],true);AssetDatabase.ImportAsset(paths[i],ImportAssetOptions.ForceUpdate);}
                throw;
            }
            finally{PrefabUtility.UnloadPrefabContents(site);}
        }
        static T Need<T>(string path)where T:Object
        {var asset=AssetDatabase.LoadAssetAtPath<T>(path);if(!asset)throw new FileNotFoundException("缺少聚落源："+path);return asset;}
    }
}

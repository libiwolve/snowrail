using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    internal static class WinterSettlementHabitation
    {
        const string Folder="Assets/Art/WinterSettlementHabitation";
        static string Output=>Path.GetFullPath("../../美术/主项目集成-2026-11-14/settlement-habitation");
        static PcgWorldPresentation World=>Need<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
        static void RequireScene()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||EditorSceneManager.sceneCount!=1||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在单个已保存主沙盘中制作居住痕迹。");
        }
        static Material Material(string name,Color color)
        {
            string path=Folder+"/"+name+".mat";var saved=AssetDatabase.LoadAssetAtPath<Material>(path);if(saved)return saved;
            saved=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};saved.SetColor("_BaseColor",color);saved.SetFloat("_Smoothness",.05f);
            AssetDatabase.CreateAsset(saved,path);return saved;
        }
        static bool House(Transform t,Transform root)
        {
            if(t==root||!PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject))return false;
            string source=AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject));
            if(source.Contains("层寒地住宅.prefab")||source.EndsWith("/林屋.prefab")||source.EndsWith("/保温矮屋.prefab"))return true;
            return source.Contains("/LocalP1World/Towns/")&&Regex.IsMatch(t.name,"^(west|east|south|streetWest|streetEast)/[0-9]+$")&&
                !t.GetComponentsInChildren<Transform>().Any(c=>c.name.Contains("街角补给铺"));
        }
        static Material LegacyMaterial()
        {
            string materialPath=Folder+"/旧站空屋.mat";
            var saved=AssetDatabase.LoadAssetAtPath<Material>(materialPath);if(saved)return saved;
            string texturePath=Folder+"/LegacyColdPalette.png";
            var image=new Texture2D(2,2,TextureFormat.RGBA32,false);
            try
            {
                image.LoadImage(File.ReadAllBytes("Assets/Art/RiverbendTown/Materials/AlbedoPalette.png"));
                var pixels=image.GetPixels32();int count=0;
                for(int i=0;i<pixels.Length;i++)if(pixels[i].r==248&&pixels[i].g==188&&pixels[i].b==111)
                {pixels[i]=new Color32(58,72,76,pixels[i].a);count++;}
                if(count==0)throw new InvalidDataException("旧站调色板未找到已确认的暖窗色，保留原图。");
                image.SetPixels32(pixels);image.Apply();File.WriteAllBytes(texturePath,image.EncodeToPNG());
            }
            finally{Object.DestroyImmediate(image);}
            AssetDatabase.ImportAsset(texturePath,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(texturePath);importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
            var texture=Need<Texture2D>(texturePath);
            saved=new Material(Need<Material>("Assets/Art/RiverbendTown/Materials/RiverbendPalette.mat")){name="旧站空屋"};
            saved.SetTexture("_BaseMap",texture);saved.SetTexture("_MainTex",texture);
            if(saved.GetTexture("_EmissionMap"))saved.SetTexture("_EmissionMap",texture);
            AssetDatabase.CreateAsset(saved,materialPath);return saved;
        }

        [MenuItem("Snowrail/聚落/建立二十处聚落的居住痕迹配置")]
        static void Create()
        {
            RequireScene();Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var cold=Material("空屋冷窗",new Color(.22f,.28f,.30f));
            var wood=Material("风化封窗板",new Color(.32f,.32f,.28f));
            var roof=Material("裸露旧屋面",new Color(.30f,.34f,.34f));
            var legacy=LegacyMaterial();
            var profiles=new List<PcgSettlementHabitationProfile>();
            foreach(var site in WinterHabitationInventory.Sites())
            {
                string dir=Folder+"/"+site.centerCell,path=dir+"/Profile.asset";
                var existing=AssetDatabase.LoadAssetAtPath<PcgSettlementHabitationProfile>(path);
                if(existing){if(!existing.legacyHouseMaterial){existing.legacyHouseMaterial=legacy;EditorUtility.SetDirty(existing);}profiles.Add(existing);continue;}
                Directory.CreateDirectory(dir);AssetDatabase.Refresh();
                var root=PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(site.prefab));
                try
                {
                    var houses=root.GetComponentsInChildren<Transform>(true).Where(t=>House(t,root.transform)).ToArray();
                    if(houses.Length==0)throw new InvalidOperationException("地点未识别到住宅，请明确配置："+site.centerCell);
                    if(houses.Select(t=>t.name).Distinct().Count()!=houses.Length)throw new InvalidOperationException("住宅名称重复："+site.centerCell);
                    var anchor=root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="heat/0")??houses[0];
                    var ordered=houses.OrderBy(t=>(t.position-anchor.position).sqrMagnitude).ThenBy(t=>t.name,StringComparer.Ordinal).ToArray();
                    bool city=houses.Length>20;
                    int maintained=site.centerCell==433343?houses.Length:houses.Length<=3?1:city?3:Mathf.Min(4,Mathf.Max(2,houses.Length/3));
                    var profile=ScriptableObject.CreateInstance<PcgSettlementHabitationProfile>();profile.name="居住痕迹 "+site.centerCell;
                    profile.site=site;profile.coldGlass=cold;profile.shutterWood=wood;profile.exposedRoof=roof;profile.legacyHouseMaterial=legacy;
                    var records=new List<SettlementHouseAppearance>();
                    for(int i=0;i<ordered.Length;i++)
                    {
                        var host=ordered[i];var clone=Object.Instantiate(host.gameObject);
                        try
                        {
                            if(PrefabUtility.IsPartOfPrefabInstance(clone))PrefabUtility.UnpackPrefabInstance(clone,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
                            clone.name=host.name;clone.transform.SetParent(null);clone.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);clone.transform.localScale=Vector3.one;
                            string originalPath=dir+"/House"+i.ToString("D3")+"Original.prefab";
                            var original=PrefabUtility.SaveAsPrefabAsset(clone,originalPath);
                            if(!original)throw new IOException("住宅原貌保存失败："+host.name);
                            records.Add(new SettlementHouseAppearance{moduleName=host.name,original=original,
                                condition=i<maintained?SettlementHouseCondition.Maintained:(i%3==0?SettlementHouseCondition.Weathered:SettlementHouseCondition.Shuttered)});
                        }
                        finally{Object.DestroyImmediate(clone);}
                    }
                    profile.houses=records.ToArray();AssetDatabase.CreateAsset(profile,path);profiles.Add(profile);
                }
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            var world=World;world.habitation=profiles.ToArray();EditorUtility.SetDirty(world);AssetDatabase.SaveAssets();
            Directory.CreateDirectory(Output);File.WriteAllText(Output+"/configured.txt",profiles.Count+" sites configured; original house snapshots retained. Apply required before generation.");
            Debug.Log("聚落居住痕迹配置已建立："+profiles.Count);
        }

        [MenuItem("Snowrail/聚落/将居住痕迹接入聚落源外观")]
        static void Apply()=>ApplyProfiles(World.habitation);
        internal static void ApplyProfiles(PcgSettlementHabitationProfile[] profiles)
        {
            RequireScene();var world=World;
            if(profiles==null||profiles.Length==0)throw new InvalidOperationException("先建立居住痕迹配置。");
            var recipes=AssetDatabase.FindAssets("t:SettlementComposition",new[]{"Assets/Art"}).Select(AssetDatabase.GUIDToAssetPath).Select(Need<SettlementComposition>).ToArray();
            string backup=Output+"/apply-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");Directory.CreateDirectory(backup);
            var files=profiles.SelectMany(p=>new[]{AssetDatabase.GetAssetPath(p.site.prefab),AssetDatabase.GetAssetPath(p)})
                .Concat(profiles.SelectMany(p=>p.houses).Where(h=>h.generated).Select(h=>AssetDatabase.GetAssetPath(h.generated)))
                .Concat(recipes.Select(AssetDatabase.GetAssetPath)).Concat(world.settlementEdges.Select(AssetDatabase.GetAssetPath)).Distinct().ToArray();
            foreach(string file in files){string copy=Path.Combine(backup,file);Directory.CreateDirectory(Path.GetDirectoryName(copy));File.Copy(file,copy);}
            var notes=new List<string>();
            try
            {
                foreach(var profile in profiles)
                {
                    string dir=Path.GetDirectoryName(AssetDatabase.GetAssetPath(profile)).Replace('\\','/');
                    string prefabPath=AssetDatabase.GetAssetPath(profile.site.prefab);var root=PrefabUtility.LoadPrefabContents(prefabPath);
                    try
                    {
                        for(int i=0;i<profile.houses.Length;i++)
                        {
                            var house=profile.houses[i];
                            var host=root.GetComponentsInChildren<Transform>(true).Single(t=>t!=root.transform&&t.name==house.moduleName);
                            var before=SettlementCompositionBaker.BoundsOf(host.gameObject);
                            var model=(GameObject)PrefabUtility.InstantiatePrefab(house.original);
                            try
                            {
                                PrefabUtility.UnpackPrefabInstance(model,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
                                PcgSettlementHabitationArt.Dress(model,profile.enabled?house.condition:SettlementHouseCondition.Maintained,profile,dir);
                                house.generated=PrefabUtility.SaveAsPrefabAsset(model,dir+"/House"+i.ToString("D3")+".prefab");
                                if(!house.generated)throw new IOException("住宅状态保存失败。");
                            }
                            finally{Object.DestroyImmediate(model);}
                            var next=(GameObject)PrefabUtility.InstantiatePrefab(house.generated,host.parent);
                            next.name=host.name;next.transform.SetLocalPositionAndRotation(host.localPosition,host.localRotation);next.transform.localScale=host.localScale;next.transform.SetSiblingIndex(host.GetSiblingIndex());
                            var after=SettlementCompositionBaker.BoundsOf(next);
                            if(after.min.x<before.min.x-.02f||after.min.z<before.min.z-.02f||after.max.x>before.max.x+.02f||after.max.z>before.max.z+.02f||after.min.y<before.min.y-.02f||after.max.y>before.max.y+.02f)
                                throw new InvalidOperationException("居住外观超出原建筑包络："+house.moduleName);
                            PrefabUtility.RecordPrefabInstancePropertyModifications(next.transform);
                            foreach(var recipe in recipes.Where(r=>r.centerCell==profile.site.centerCell))
                                foreach(var module in recipe.modules.Where(m=>m.name==house.moduleName))
                                {module.prefab=house.generated;EditorUtility.SetDirty(recipe);}
                            Object.DestroyImmediate(host.gameObject);
                        }
                        if(!PrefabUtility.SaveAsPrefabAsset(root,prefabPath))throw new IOException("聚落外观保存失败。");
                        profile.appliedSignature=Signature(profile);EditorUtility.SetDirty(profile);profile.Validate();
                        notes.Add(profile.site.centerCell+": maintained="+profile.houses.Count(h=>h.condition==SettlementHouseCondition.Maintained)+"; shuttered="+profile.houses.Count(h=>h.condition==SettlementHouseCondition.Shuttered)+"; weathered="+profile.houses.Count(h=>h.condition==SettlementHouseCondition.Weathered));
                    }
                    finally{PrefabUtility.UnloadPrefabContents(root);}
                    foreach(var edge in world.settlementEdges.Where(e=>e.appearance==profile.site))
                    {edge.sourceGeometryHash=AssetDatabase.GetAssetDependencyHash(prefabPath).ToString();EditorUtility.SetDirty(edge);}
                }
                AssetDatabase.SaveAssets();ValidateSources(world);File.WriteAllLines(backup+"/applied.txt",notes);
            }
            catch
            {
                foreach(string file in files){File.Copy(Path.Combine(backup,file),file,true);AssetDatabase.ImportAsset(file,ImportAssetOptions.ForceUpdate);}
                throw;
            }
            Debug.Log("聚落居住痕迹已写入现役源外观："+backup);
        }
        internal static string Signature(PcgSettlementHabitationProfile profile)
        {
            var text=new StringBuilder(profile.enabled.ToString()).Append(':').Append(profile.maintainedWindowLimit);
            foreach(var material in new[]{profile.coldGlass,profile.shutterWood,profile.exposedRoof,profile.legacyHouseMaterial})
                text.Append('|').Append(AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(material)));
            foreach(var house in profile.houses)text.Append('|').Append(house.moduleName).Append(':').Append((int)house.condition).Append(':').Append(AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(house.original)));
            return PcgPlaceSource.Hash(Encoding.UTF8.GetBytes(text.ToString()));
        }
        internal static void ValidateSources(PcgWorldPresentation world)
        {
            foreach(var profile in world.habitation??Array.Empty<PcgSettlementHabitationProfile>())
            {
                if(!profile)throw new InvalidDataException("聚落居住痕迹配置缺失。");profile.Validate();
                if(profile.appliedSignature!=Signature(profile))throw new InvalidDataException("居住外观配置已修改，请先接入源外观："+profile.name);
                var root=PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(profile.site.prefab));
                try{foreach(var house in profile.houses)
                {
                    var host=root.GetComponentsInChildren<Transform>(true).Single(t=>t!=root.transform&&t.name==house.moduleName);
                    if(PrefabUtility.GetCorrespondingObjectFromSource(host.gameObject)!=house.generated)throw new InvalidDataException("住宅源未接线："+house.moduleName);
                }}
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
        }
        [MenuItem("Snowrail/聚落/查看二十处聚落的居住痕迹")]
        static void Capture()
        {
            RequireScene();var world=World;ValidateSources(world);
            WinterRegionalCityViews.CaptureSites(world.habitation.Where(p=>p.site.centerCell!=433343).Select(p=>(p.site.centerCell.ToString(),AssetDatabase.GetAssetPath(p.site))).ToArray(),"settlement-habitation");
            CaptureFarmHomes();
        }
        [MenuItem("Snowrail/聚落/查看桃花源保留住屋")]
        static void CaptureFarmHomes()
        {
            RequireScene();var profile=World.habitation.Single(p=>p.site.centerCell==433343);
            WinterRegionalCityViews.CaptureSites(new[]{("433343",AssetDatabase.GetAssetPath(profile.site))},"settlement-habitation",profile.houses.Select(h=>h.moduleName).ToArray());
        }
        static T Need<T>(string path)where T:Object
        {var value=AssetDatabase.LoadAssetAtPath<T>(path);if(!value)throw new FileNotFoundException(path);return value;}
    }
}

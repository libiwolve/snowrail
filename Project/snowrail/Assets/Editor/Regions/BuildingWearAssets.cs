using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
namespace Snowrail.ArtTools.Regions
{
    public static class BuildingWearAssets
    {
        public const string Folder=RegionAtlasScene.Art+"/BuildingWear";
        public static void Install(RegionAtlasProfile profile)
        {
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var recipe=AssetDatabase.LoadAssetAtPath<AtlasBuildingWearProfile>(Folder+"/Settings.asset");
            if(!recipe){
                recipe=ScriptableObject.CreateInstance<AtlasBuildingWearProfile>();
                var dark=new Material(Shader.Find("Universal Render Pipeline/Lit"));dark.name="ColdDarkWindows";dark.SetColor("_BaseColor",new Color(.12f,.17f,.18f));
                AssetDatabase.CreateAsset(dark,Folder+"/ColdDarkWindows.mat");recipe.darkGlass=dark;recipe.boards=profile.landscape.timber;
                recipe.warmGlass=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/WinterCityVariedV03/Modules/保温窗暖色.mat");
                recipe.entries=new[]{"3层寒地住宅","4层寒地住宅","8层寒地住宅"}.Select(name=>new AtlasBuildingWearEntry{
                    source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/WinterCityVariedV03/Modules/"+name+".prefab"),variants=new GameObject[2]}).ToArray();
                AssetDatabase.CreateAsset(recipe,Folder+"/Settings.asset");
            }
            foreach(var entry in recipe.entries)for(int variant=0;variant<2;variant++){
                var root=UnityEngine.Object.Instantiate(entry.source);root.name=entry.source.name+"-旧损"+variant;
                try{
                    var windows=root.GetComponentsInChildren<MeshRenderer>().Where(r=>recipe.windowNames.Contains(r.name)).ToArray();
                    if(windows.Length==0)throw new InvalidDataException("原模型没有配方指定的独立窗户："+entry.source.name);
                    var ordered=windows.OrderBy(r=>RegionExpeditionGenerator.Random01(recipe.seed,r.transform.GetSiblingIndex(),variant,41)).ToArray();
                    int warm=Mathf.Max(1,Mathf.RoundToInt(windows.Length*recipe.warmFraction));
                    int boards=Mathf.RoundToInt(windows.Length*recipe.boardedFraction);
                    for(int i=0;i<ordered.Length;i++){
                        var window=ordered[i];if(i<warm){window.sharedMaterial=recipe.warmGlass;continue;}window.sharedMaterial=recipe.darkGlass;
                        if(i>=warm+boards)continue;
                        var size=window.transform.localScale;int thin=size.x<size.z?0:2;
                        // Cube windows have their shortest local axis perpendicular to the facade.
                        for(int j=0;j<2;j++){
                            var plank=GameObject.CreatePrimitive(PrimitiveType.Cube);plank.name="旧木板封窗";UnityEngine.Object.DestroyImmediate(plank.GetComponent<Collider>());
                            plank.transform.SetParent(window.transform,false);
                            var scale=Vector3.one;scale[thin]=1+recipe.boardDepth/Mathf.Max(.001f,size[thin]);scale.y=.19f;
                            plank.transform.localScale=scale;plank.transform.localPosition=new Vector3(0,j==0?-.24f:.24f,0);
                            plank.GetComponent<Renderer>().sharedMaterial=recipe.boards;
                        }
                    }
                    entry.variants[variant]=PrefabUtility.SaveAsPrefabAsset(root,Folder+"/"+root.name+".prefab");
                }finally{UnityEngine.Object.DestroyImmediate(root);}
            }
            recipe.Validate();EditorUtility.SetDirty(recipe);
            foreach(var rule in profile.settlementArt.rules)for(int v=0;v<rule.variants.Length;v++){
                var combination=rule.variants[v];bool dirty=false;
                foreach(var module in combination.modules){var entry=recipe.entries.FirstOrDefault(e=>e.source==module.prefab);if(entry==null)continue;
                    module.prefab=entry.variants[v%2];dirty=true;}
                if(dirty)EditorUtility.SetDirty(combination);
            }
            AssetDatabase.SaveAssets();
        }
    }
}

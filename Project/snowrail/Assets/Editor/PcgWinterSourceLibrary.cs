using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgWinterSourceLibrary
    {
        public const string Folder="Assets/Art/WinterJourneySource";
        public const string ProfilePath=Folder+"/Presentation.asset";
        static string Output=>Environment.GetEnvironmentVariable("P1_WINTER_SOURCE");
        public static void Build(){
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(Output)||Directory.Exists(Folder)||
                    !Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("New independent source library required");
                string original=PcgTemplateForestJourney.Folder+"/Presentation.asset";
                var protectedFiles=AssetDatabase.GetDependencies(original,true).Where(File.Exists)
                    .Concat(new[]{PcgTemplateForestJourney.ScenePath,PcgTemplateForestJourney.DemoScene}).Distinct()
                    .ToDictionary(p=>p,PcgGenerationFingerprint.HashFile);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                Directory.CreateDirectory(Folder+"/Trees");AssetDatabase.Refresh();
                var p=Object.Instantiate(AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(original));
                var f=Object.Instantiate(p.vegetation);p.vegetation=f;
                var snow=ScriptableObject.CreateInstance<PcgTreeSnowStyle>();
                AssetDatabase.CreateAsset(snow,Folder+"/TreeSnowStyle.asset");f.templateSnow=snow;
                f.shareTreeModels=true;
                // Optional native bundle catalogues belong to a generated world, not a source recipe.
                f.budget=CopyBudget(f.budget,"ForestBudget");p.terrainBudget=CopyBudget(p.terrainBudget,"TerrainBudget");
                var rail=Object.Instantiate(p.railSurface);rail.budget=CopyBudget(rail.budget,"RailBudget");
                AssetDatabase.CreateAsset(rail,Folder+"/RailProfile.asset");p.railSurface=rail;
                var engineeringSource=AssetDatabase.LoadAssetAtPath<PcgRailEngineeringProfile>(PcgBridgePreview.ProfilePath);
                if(!engineeringSource)throw new InvalidOperationException("缺少已验收的桥梁与路基源配置。");
                var engineering=Object.Instantiate(engineeringSource);engineering.railSurface=rail;
                AssetDatabase.CreateAsset(engineering,Folder+"/RailEngineering.asset");p.railEngineering=engineering;
                AssetDatabase.CreateAsset(f,Folder+"/Forest.asset");AssetDatabase.CreateAsset(p,ProfilePath);
                f.palette=PcgWinterTreeKit.Build(p,Folder+"/Trees");
                var sun=new GameObject("Winter sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.1f;sun.transform.rotation=Quaternion.Euler(35,-35,0);
                RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.65f,.72f,.78f);
                PcgWinterTreeKit.Showcase(p,Output);
                File.WriteAllText(Path.Combine(Output,"progress.txt"),"Baking snow-capped source tree views");
                f.overviewMaterial=PcgForestViewAtlas.Bake(f,Folder+"/Trees");p.groundForestOverviewMaterial=f.overviewMaterial;
                EditorUtility.SetDirty(f);EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
                File.WriteAllLines(Path.Combine(Output,"copied-sources.txt"),PcgPresentationSourceCopy.DetachLocalSources(ProfilePath,Folder+"/Sources"));
                p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(ProfilePath);
                p.sharedSurface.Validate();p.vegetation.templateSnow.Validate();
                if(p.sharedSurface.world!=p.world)throw new Exception("Copied world and surface disagree");
                PcgForestMaterialContract.Validate(p.vegetation,p.groundForestOverviewMaterial,true);
                foreach(var pair in protectedFiles)if(PcgGenerationFingerprint.HashFile(pair.Key)!=pair.Value)throw new Exception("Baseline source changed: "+pair.Key);
                var deps=AssetDatabase.GetDependencies(ProfilePath,true).Where(File.Exists).OrderBy(x=>x).ToArray();
                File.WriteAllLines(Path.Combine(Output,"source-dependencies.txt"),deps);
                File.WriteAllText(Path.Combine(Output,"saved.txt"),
                    "Snow cap settings, nine Prefabs, biome templates, model palette and matching atlas wired in "+ProfilePath+
                    "; "+deps.Length+" dependencies; no Assets/Local dependencies; "+protectedFiles.Count+
                    " baseline source/scene files unchanged. Source preparation only; fresh full world generation and driving still required.");
                EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(Output))File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        static MapStreamingProfile CopyBudget(MapStreamingProfile source,string name){
            var copy=Object.Instantiate(source);copy.nativeMeshes=null;AssetDatabase.CreateAsset(copy,Folder+"/"+name+".asset");return copy;
        }
    }
}

using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    // Creates or upgrades the historical authoring recipe and its dependent assets; no scene generation.
    internal static class RegionAtlasProfileAssets
    {
        const string Art=RegionAtlasScene.Art,ProfilePath=RegionAtlasScene.ProfilePath;
        static CompactSiteModule Module(string path,Vector3 offset,float scale,float yaw=0)
        {var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!prefab)throw new InvalidOperationException("缺少既有美术模型："+path);return new CompactSiteModule{prefab=prefab,offset=offset,scale=scale,yaw=yaw};}
        static CompactSiteProfile Site(string key,string identity,float radius,params CompactSiteModule[] modules)
        {
            var result=ScriptableObject.CreateInstance<CompactSiteProfile>();result.identity=identity;result.radius=radius;result.modules=modules;AssetDatabase.CreateAsset(result,Art+"/"+key+".asset");return result;
        }
        public static RegionAtlasProfile CreateProfile()
        {
            var existing=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(ProfilePath);if(existing){EnsureRouteAssets(existing);return existing;}
            Directory.CreateDirectory(Art);AssetDatabase.Refresh();var p=ScriptableObject.CreateInstance<RegionAtlasProfile>();
            using(var lease=new PcgGenerationAssetLease(p)){
                p.landscape=Object.Instantiate(AssetDatabase.LoadAssetAtPath<RegionExpeditionProfile>(RegionSceneCapture.ProfilePath));p.landscape.name="地区自然环境与时长";
                AssetDatabase.CreateAsset(p.landscape,Art+"/Landscape.asset");
                const string city="Assets/Art/WinterCityVariedV03/Modules/";const string town="Assets/Art/TerraceTown9445/Modules/";
                p.city=Site("City","密集山口旧城",11,
                    Module(city+"8层寒地住宅.prefab",new Vector3(-2.3f,0,1),.55f),Module(city+"4层寒地住宅.prefab",new Vector3(2.2f,0,2.4f),.55f,60),
                    Module(city+"3层寒地住宅.prefab",new Vector3(-2,0,-3.4f),.6f),Module(city+"集中供热厂.prefab",new Vector3(3.7f,0,-2.7f),.38f));
                p.town=Object.Instantiate(p.landscape.timberTown);p.town.name="林业供热镇";AssetDatabase.CreateAsset(p.town,Art+"/Town.asset");
                p.village=Site("Village","煤矿村",8,Module(RegionSceneCapture.Art+"/RoofCluster.prefab",new Vector3(-2,0,0),.75f),
                    Module("Assets/Art/WinterCoalMineExterior/煤矿竖井与提升架.prefab",new Vector3(2.5f,0,-1),.35f),Module("Assets/Art/WinterCoalMineExterior/露天煤棚与矿车.prefab",new Vector3(2,0,3),.4f));
                p.dwelling=Site("Dwelling","林间散居",4,Module(town+"dwelling2.prefab",Vector3.zero,.7f),Module(town+"FirewoodShelter.prefab",new Vector3(2,0,0),.65f));
                var shader=Shader.Find("Universal Render Pipeline/Unlit");if(!shader)throw new InvalidOperationException("缺少迷雾材质着色器。");
                var fog=new Material(shader);fog.SetColor("_BaseColor",new Color(.58f,.66f,.72f));AssetDatabase.CreateAsset(fog,Art+"/Fog.mat");
                EnsureRouteAssets(p);var plan=RegionAtlasPlanner.Build(p);
                p.landscape.normalSpeed=plan.ReferenceTravelDistance/p.typicalStopSeconds;EditorUtility.SetDirty(p.landscape);
                AssetDatabase.CreateAsset(p,ProfilePath);AssetDatabase.SaveAssets();return p;
            }
        }
        static void EnsureRouteAssets(RegionAtlasProfile p)
        {
            if(!p.routeDamage)p.routeDamage=AssetDatabase.LoadAssetAtPath<AtlasRouteDamageProfile>(Art+"/RouteDamage/Settings.asset");
            if(!p.reports)p.reports=AssetDatabase.LoadAssetAtPath<AtlasReportProfile>(Art+"/RouteReports/Settings.asset");
            if(!p.forest)p.forest=AssetDatabase.LoadAssetAtPath<AtlasForestProfile>(Art+"/Forest/Settings.asset");
            if(!p.scenery)p.scenery=AssetDatabase.LoadAssetAtPath<AtlasSceneryProfile>(Art+"/Scenery/Settings.asset");
            if(!p.bridges)p.bridges=AssetDatabase.LoadAssetAtPath<AtlasBridgeProfile>(Art+"/Bridges/Settings.asset");
            if(!p.turnouts)p.turnouts=AssetDatabase.LoadAssetAtPath<AtlasTurnoutProfile>(Art+"/Turnouts/Settings.asset");
            if(!p.railEarthworks)p.railEarthworks=AssetDatabase.LoadAssetAtPath<AtlasRailEarthworkProfile>(Art+"/RailEarthworks.asset");
            if(!p.linePoles)p.linePoles=AssetDatabase.LoadAssetAtPath<AtlasLinePoleProfile>(Art+"/LinePoles.asset");
            if(!p.fallout)p.fallout=AssetDatabase.LoadAssetAtPath<AtlasFalloutProfile>(Art+"/Fallout.asset");
            if(!p.supplyArt)p.supplyArt=AssetDatabase.LoadAssetAtPath<AtlasSupplyArtProfile>(Art+"/SuspendedSupply/Settings.asset");
            if(!p.settlementFringe)p.settlementFringe=AssetDatabase.LoadAssetAtPath<AtlasSettlementFringeProfile>(Art+"/SettlementFringe.asset");
            if(!p.glacier)p.glacier=AssetDatabase.LoadAssetAtPath<AtlasGlacierProfile>(Art+"/Glacier/Settings.asset");
            if(!p.settlementArt)p.settlementArt=AssetDatabase.LoadAssetAtPath<AtlasSettlementArtProfile>(Art+"/SettlementArt/Settings.asset");
            if(!p.settlementEdges)p.settlementEdges=AssetDatabase.LoadAssetAtPath<AtlasSettlementEdgeProfile>(Art+"/SettlementEdges/Settings.asset");
            if(!p.impact)p.impact=AssetDatabase.LoadAssetAtPath<AtlasImpactProfile>(Art+"/Impact/Settings.asset");
            if(!p.sanctuary)p.sanctuary=AssetDatabase.LoadAssetAtPath<AtlasSanctuaryProfile>(Art+"/Sanctuary/Settings.asset");
            if(!p.spring)p.spring=AssetDatabase.LoadAssetAtPath<AtlasSpringProfile>(Art+"/GreatSpring.asset");
            EnsureNatureAssets(p);
            AtlasTraceAssets.Ensure(p);
            if(!p.routeRules){p.routeRules=AssetDatabase.LoadAssetAtPath<RegionRouteRules>(Art+"/RouteRules.asset");
                if(!p.routeRules){p.routeRules=ScriptableObject.CreateInstance<RegionRouteRules>();AssetDatabase.CreateAsset(p.routeRules,Art+"/RouteRules.asset");}}
            if(!p.lakeIce){p.lakeIce=AssetDatabase.LoadAssetAtPath<Material>(Art+"/LakeIce.mat");
                if(!p.lakeIce){p.lakeIce=new Material(Shader.Find("Universal Render Pipeline/Lit"));p.lakeIce.SetColor("_BaseColor",new Color(.67f,.80f,.84f));p.lakeIce.SetFloat("_Smoothness",.48f);AssetDatabase.CreateAsset(p.lakeIce,Art+"/LakeIce.mat");}}
            EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
        }
        static T CopySettings<T>(string source,string name) where T:ScriptableObject
        {string path=Art+"/"+name+".asset";var existing=AssetDatabase.LoadAssetAtPath<T>(path);if(existing)return existing;
            var original=AssetDatabase.LoadAssetAtPath<T>(source);if(!original)throw new InvalidOperationException("找不到既有配置："+source);
            var copy=Object.Instantiate(original);AssetDatabase.CreateAsset(copy,path);return copy;}
        static void EnsureNatureAssets(RegionAtlasProfile p)
        {
            if(!p.nature){p.nature=AssetDatabase.LoadAssetAtPath<AtlasNatureProfile>(Art+"/Nature.asset");if(!p.nature){p.nature=ScriptableObject.CreateInstance<AtlasNatureProfile>();
                p.nature.climate=CopySettings<Snowrail.Map.PCG.PcgClimateSettings>("Assets/Settings/PcgSettings/PcgClimate.asset","Climate");
                p.nature.climate.valleyTemp=-12;p.nature.climate.lakeOpenRings=0;EditorUtility.SetDirty(p.nature.climate);
                p.nature.biome=CopySettings<Snowrail.Map.PCG.PcgBiomeSettings>("Assets/Settings/PcgSettings/PcgBiome.asset","Biomes");
                p.nature.resources=CopySettings<Snowrail.Map.PCG.PcgResourceSettings>("Assets/Settings/PcgSettings/PcgResource.asset","Resources");
                p.nature.settlement=CopySettings<Snowrail.Map.PCG.PcgSettlementSettings>("Assets/Settings/PcgSettings/PcgSettlement.asset","Habitability");
                AssetDatabase.CreateAsset(p.nature,Art+"/Nature.asset");}}
            EditorUtility.SetDirty(p.nature);
            if(!p.miningVillage){p.miningVillage=p.village;
                p.village=AssetDatabase.LoadAssetAtPath<CompactSiteProfile>(Art+"/RuralVillage.asset");
                if(!p.village)p.village=Site("RuralVillage","资源型村庄",8,Module(RegionSceneCapture.Art+"/RoofCluster.prefab",Vector3.zero,.9f),
                    Module("Assets/Art/TerraceTown9445/Modules/FirewoodShelter.prefab",new Vector3(3,0,1),.65f));}
        }
    }
}

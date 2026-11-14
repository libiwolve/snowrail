using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class WinterSmallSettlementIntegration
    {
        const string Source="Assets/LocalWinterMineEntranceK1/MineEntranceOnMap.unity";
        const string Local="Assets/LocalWinterSmallSettlements";
        const string Art="Assets/Art/WinterSmallSettlements/Placed";
        const string Delta="Assets/LocalWinterRangeForestV04bSnow/delta.csv";
        const string DeltaHash="DBB01B9C1EA0D1E2AD84A4253F6F2D84FA14CFF10C1D3784FDDC98FF0E632982";
        public const string ScenePath=Local+"/SmallSettlementsOnMap.unity";
        static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
        [Serializable] public sealed class Site {public string key;public int cell;public float yaw;public string basis;}
        [Serializable] public sealed class Sites {public string revision;public string deltaHash;public Site[] sites;}
        [Serializable] sealed class Result {public string sourceHash;public string scope="Proposed sandbox exteriors, not authoritative population or a new driving publication.";public Site[] sites;public int removedTrees;public string[] fitting;}

        public static void Build()=>Run(false);
        public static void ProposeAndBuild()=>Run(true);
        public static void ProposeCityAndBuild()=>Run(true,true);
        public static void BuildUnified()=>Run(false,false,true);
        static void Run(bool propose,bool city=false,bool unified=false)
        {
            try
            {
                string Source=city?ScenePath:WinterSmallSettlementIntegration.Source;
                string Local=unified?"Assets/LocalWinterSettlementVariedCityV04":city?"Assets/LocalWinterCityExterior":WinterSmallSettlementIntegration.Local;
                string Art=unified?"Assets/Art/WinterSettlementVariedCityV04":city?WinterCityAssets.Folder+"/Placed":WinterSmallSettlementIntegration.Art;
                string target=unified?Local+"/SettlementExteriorsOnMap.unity":city?Local+"/CityExteriorOnMap.unity":ScenePath;
                if(city||unified)WinterCityAssets.Ensure();
                var input=Environment.GetEnvironmentVariable("SNOWRAIL_SMALL_SITES");
                if(!propose&&(string.IsNullOrEmpty(input)||!File.Exists(input)))throw new IOException("缺少村庄/住所选址输入，请指定SNOWRAIL_SMALL_SITES。");
                var sites=propose?null:JsonUtility.FromJson<Sites>(File.ReadAllText(input));
                var required=unified?new[]{"Village","Dwelling","City"}:city?new[]{"City"}:new[]{"Village","Dwelling"};
                if(!propose&&(sites.sites==null||sites.sites.Length!=required.Length||!sites.sites.Select(s=>s.key).OrderBy(s=>s).SequenceEqual(required.OrderBy(s=>s))))throw new Exception("选址需要每种指定规模各一处。");
                if(Directory.Exists(Local)||Directory.Exists(Art))throw new IOException("保留已保存的小聚落场景及配置，请勿覆盖。");
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterMountainSnow/Presentation.asset");
                if((!propose&&(sites.revision!=p.world.mapSource.Revision||sites.deltaHash!=DeltaHash))||PcgGenerationFingerprint.HashFile(Delta)!=DeltaHash)throw new Exception("小聚落选址与当前世界或V04b地表不一致。");
                using(var lease=new PcgGenerationAssetLease(p))
                {
                    string hash=PcgGenerationFingerprint.HashFile(Source);
                    var scene=EditorSceneManager.OpenScene(Source);PcgSavedWorldScene.Verify(scene);
                    var map=p.world.LoadMapData();p.world.LoadFinalRail(map);
                    var delta=File.ReadLines(Delta).Skip(1).Select(l=>l.Split(',')).ToDictionary(x=>int.Parse(x[0]),x=>float.Parse(x[1],System.Globalization.CultureInfo.InvariantCulture));
                    var surface=new MapProtectedSurface(map,p.sharedSurface,delta);
                    if(propose)
                    {
                        sites=new Sites{revision=p.world.mapSource.Revision,deltaHash=DeltaHash,sites=WinterSmallSettlementSiting.Propose(map,surface,city)};
                        input=Path.Combine(Output,"proposed-sites.json");File.WriteAllText(input,JsonUtility.ToJson(sites,true));
                    }
                    if(unified)
                    {
                        foreach(var site in sites.sites)FitNearby(site,map,surface);
                        input=Path.Combine(Output,"fitted-sites.json");File.WriteAllText(input,JsonUtility.ToJson(sites,true));
                    }
                    Directory.CreateDirectory(Art);Directory.CreateDirectory(Local);AssetDatabase.Refresh();
                    File.Copy(input,Art+"/sites.json");
                    var root=new GameObject(unified?"城市村庄住所_自然选址外观提案":city?"工业庇护城_外观提案":"小聚落外观_村庄与独居屋_提案");root.transform.position=p.world.mapSource.RootOffset;
                    var requests=new List<SettlementGenerationRequest>();var appearances=new List<PcgSiteAppearance>();var notes=new List<string>();
                    var mine=Object.FindObjectOfType<PcgMineEntranceLayer>();
                    foreach(var site in sites.sites)
                    {
                        var template=AssetDatabase.LoadAssetAtPath<SettlementGenerationRequest>((site.key=="City"?WinterCityAssets.Folder:WinterSmallSettlementAssets.Folder)+"/"+site.key+"Request.asset");
                        if(!template)throw new Exception("缺少小聚落生成配置："+site.key);
                        var request=Object.Instantiate(template);request.name=site.key+"Request";request.siteId=site.cell;request.orientation=site.yaw;
                        AssetDatabase.CreateAsset(request,Art+"/"+request.name+".asset");requests.Add(request);
                        var composition=SettlementRecipeGenerator.Generate(request);composition.designNotes+=" Proposed site: "+site.basis;
                        AssetDatabase.CreateAsset(composition,Art+"/"+site.key+"Composition.asset");
                        var fitted=SettlementCompositionBaker.Build(composition,map,surface);
                        try
                        {
                            var bounds=SettlementCompositionBaker.BoundsOf(fitted.root);bounds.Expand(new Vector3(1.2f,0,1.2f));
                            var ids=PcgFootprintCells.Cover(map,new[]{bounds},new int[0]);
                            foreach(int id in ids)
                            {
                                var c=map.Cells[id];if(c.HasWater||c.IsLake||map.Layout.IsSettlementCell(id)||map.Placement.Blocks(c.X,c.Z,false))throw new Exception(site.key+"碰到水/站轨/现有聚落保护："+id);
                            }
                            var occupied=appearances.SelectMany(a=>a.zones.Select(z=>z.bounds)).Concat(Object.FindObjectsOfType<PcgSettlementExteriorLayer>().SelectMany(l=>l.appearances).SelectMany(a=>a.zones.Select(z=>z.bounds)));
                            if(mine&&mine.appearance)occupied=occupied.Concat(mine.appearance.zones.Select(z=>z.bounds));
                            if(occupied.Any(b=>Overlap(b,bounds)))throw new Exception("聚落与已有地标外观重叠。");
                            var origin=fitted.root.transform.position;fitted.root.transform.position=Vector3.zero;
                            var prefab=PrefabUtility.SaveAsPrefabAsset(fitted.root,Art+"/"+site.key+".prefab");
                            var appearance=ScriptableObject.CreateInstance<PcgSiteAppearance>();appearance.centerCell=site.cell;appearance.position=origin;appearance.prefab=prefab;appearance.reservedCells=ids;
                            appearance.zones=new[]{new PcgSiteZone{purpose="住所、公共设施和雪径共用净空",bounds=bounds}};
                            AssetDatabase.CreateAsset(appearance,Art+"/"+site.key+"Appearance.asset");appearances.Add(appearance);
                            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,root.transform);instance.transform.localPosition=origin;
                            notes.AddRange(fitted.notes.Select(n=>site.key+" "+n));
                        }
                        finally{Object.DestroyImmediate(fitted.root);}
                    }
                    var binding=root.AddComponent<PcgSettlementExteriorLayer>();binding.revision=sites.revision;binding.requests=requests.ToArray();binding.appearances=appearances.ToArray();
                    int removed=PcgSiteForestExclusion.Apply(binding.appearances,Local+"/Forest",(unified?"WinterSettlementVariedCityV04":city?"WinterCityExterior":"WinterSmallSettlements")+"/Forest");
                    AssetDatabase.SaveAssets();
                    if(!EditorSceneManager.SaveScene(scene,target,true))throw new IOException("聚落场景保存失败。");
                    EditorSceneManager.OpenScene(target);PcgSavedWorldScene.Verify(EditorSceneManager.GetActiveScene());
                    var saved=Object.FindObjectsOfType<PcgSettlementExteriorLayer>().Single(l=>l.appearances.Any(a=>a.centerCell==sites.sites[0].cell));
                    if(!saved||saved.appearances.Length!=sites.sites.Length||saved.appearances.Any(a=>!a||!a.prefab)||saved.requests.Any(r=>!r||r.siteId<0))throw new Exception("聚落配置重开后丢失。");
                    if(hash!=PcgGenerationFingerprint.HashFile(Source))throw new Exception("原矿口地图被修改。");
                    var camera=Camera.main;var chunks=Object.FindObjectsOfType<MapStreamChunk>();
                    for(int i=0;i<saved.appearances.Length;i++)
                    {
                        var site=sites.sites[i];var at=saved.appearances[i].position+p.world.mapSource.RootOffset;var rotation=Quaternion.Euler(0,site.yaw,0);
                        var eye=site.key=="City"?new Vector3(-83,75,-110):site.key=="Village"?new Vector3(-23,19,-30):new Vector3(-9,6,-12);
                        WinterTeamViews.Close(camera,chunks,site.key.ToLowerInvariant(),at+rotation*eye,at+Vector3.up*1.5f,55);
                        WinterTeamViews.Close(camera,chunks,site.key.ToLowerInvariant()+"-landscape",at+rotation*(site.key=="City"?new Vector3(-110,90,-130):new Vector3(-55,32,-60)),at+Vector3.up*2,56);
                    }
                    File.WriteAllText(Path.Combine(Output,"result.json"),JsonUtility.ToJson(new Result{sourceHash=hash,sites=sites.sites,removedTrees=removed,fitting=notes.ToArray()},true));
                    File.WriteAllText(Path.Combine(Output,"saved.txt"),target+" saved/reopened. Exterior proposals, same V04b surface and near/far exclusion; source scene unchanged. No interiors, stations, train logic, logical population publication or cold source-world integration.");
                }
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        static bool Overlap(Bounds a,Bounds b)=>a.min.x<b.max.x&&a.max.x>b.min.x&&a.min.z<b.max.z&&a.max.z>b.min.z;
        static void FitNearby(Site site,MapData map,IMapSurface surface)
        {
            var original=map.Cells[site.cell];int row=site.cell/map.Cols,col=site.cell%map.Cols;
            var candidates=new List<MapCell>{original};
            for(int r=-12;r<=12;r+=2)for(int c=-12;c<=12;c+=2)
                if(row+r>=0&&row+r<map.Rows&&col+c>=0&&col+c<map.Cols)candidates.Add(map.Cells[(row+r)*map.Cols+col+c]);
            var template=AssetDatabase.LoadAssetAtPath<SettlementGenerationRequest>((site.key=="City"?WinterCityAssets.Folder:WinterSmallSettlementAssets.Folder)+"/"+site.key+"Request.asset");
            var mine=Object.FindObjectOfType<PcgMineEntranceLayer>();
            foreach(var cell in candidates.Distinct().OrderBy(c=>(c.X-original.X)*(c.X-original.X)+(c.Z-original.Z)*(c.Z-original.Z)))
            {
                if(cell.HasWater||cell.IsLake)continue;
                var request=Object.Instantiate(template);request.siteId=cell.Index;request.orientation=site.yaw;
                SettlementComposition composition=null;SettlementCompositionBaker.Result fitted=null;
                try
                {
                    composition=SettlementRecipeGenerator.Generate(request);fitted=SettlementCompositionBaker.Build(composition,map,surface);
                    var b=SettlementCompositionBaker.BoundsOf(fitted.root);b.Expand(new Vector3(1.2f,0,1.2f));
                    var ids=PcgFootprintCells.Cover(map,new[]{b},new int[0]);
                    if(ids.Any(id=>map.Cells[id].HasWater||map.Cells[id].IsLake||map.Layout.IsSettlementCell(id)||map.Placement.Blocks(map.Cells[id].X,map.Cells[id].Z,false)))continue;
                    if(mine&&mine.appearance&&mine.appearance.zones.Any(z=>Overlap(z.bounds,b)))continue;
                    if(cell.Index!=site.cell)site.basis+=FormattableString.Invariant($" Unity actual rotated footprint moved exterior from proposed cell {site.cell} to nearby dry cell {cell.Index}, offset ({cell.X-original.X:F2},{cell.Z-original.Z:F2})m. Original coordinates retained in input sites.json.");
                    site.cell=cell.Index;return;
                }
                catch(InvalidOperationException){ }
                finally{if(fitted!=null)Object.DestroyImmediate(fitted.root);if(composition)Object.DestroyImmediate(composition);Object.DestroyImmediate(request);}
            }
            throw new InvalidOperationException(site.key+"自然选址附近没有满足实际外观占地的地面；保留已有地图。");
        }
        [MenuItem("Snowrail/聚落/打开村庄与独居屋地图外观")]
        public static void Open(){if(!Application.isPlaying&&EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(ScenePath);}
        [MenuItem("Snowrail/聚落/打开城市外观地图")]
        public static void OpenCity(){if(!Application.isPlaying&&EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene("Assets/LocalWinterCityExterior/CityExteriorOnMap.unity");}
        [MenuItem("Snowrail/聚落/打开四规模外观整合地图")]
        public static void OpenUnified(){if(!Application.isPlaying&&EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene("Assets/LocalWinterSettlementVariedCityV04/SettlementExteriorsOnMap.unity");}
    }
}

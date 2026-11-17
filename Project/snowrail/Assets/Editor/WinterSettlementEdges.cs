using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class WinterSettlementEdges
    {
        const string Folder="Assets/Art/WinterSettlementEdges";
        const string Main="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity";
        static string Output=>Path.GetFullPath("../../美术/主项目集成-2026-11-13/settlement-edges");
        static readonly string[] Keys={"NorthernCity","Transport","Mining","Timber","Supply"};
        static string Root(string key)=>WinterRuralTemplates.Keys.Contains(key)?WinterRuralTemplates.Folder+"/"+key+"/Site":key=="NorthernCity"?"Assets/Art/WinterSettlementVariedCityV04":
            (key=="Transport"||key=="Mining"?"Assets/Art/WinterRegionalCities/":"Assets/Art/WinterAdditionalTowns/")+key+"/Site";
        static string AppearancePath(string key)=>Root(key)+(key=="NorthernCity"?"/CityAppearance.asset":"/Appearance.asset");
        static string CompositionPath(string key)=>Root(key)+(key=="NorthernCity"?"/CityComposition.asset":"/Composition.asset");
        static PcgWorldPresentation World=>Need<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
        static void RequireScene()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(Application.isPlaying||scene.isDirty||scene.path!=Main||EditorSceneManager.sceneCount!=1)
                throw new InvalidOperationException("请在单个已保存主沙盘编辑状态调整自然林缘。");
        }

        [MenuItem("Snowrail/聚落/恢复市镇矩形留白内的自然林缘")]
        public static void CreateSources()
            =>CreateSourcesFor(Keys);

        [MenuItem("Snowrail/聚落/恢复村庄与散居的自然林缘")]
        public static void CreateRuralSources()
            =>CreateSourcesFor(WinterRuralTemplates.Keys);

        static void CreateSourcesFor(string[] keys)
        {
            RequireScene();var world=World;var map=world.world.LoadMapData();var rail=world.world.LoadFinalRail(map);
            var stations=world.world.LoadStations(map,rail);
            var landscape=world.landscape.Read(map,world.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
            var surface=new MapProtectedSurface(map,world.sharedSurface,landscape.Delta);
            PcgPlacePreparation.Apply(world.places,world.world,map,surface,rail.File.pHash,stations.SourceHash,world.landscape);
            PcgBranchPreparation.Apply(world.branches,world.world,map,rail,world.landscape);
            CreateSourcesPrepared(world,map,surface,landscape,rail,keys);
        }

        internal static void CreateSourcesPrepared(PcgWorldPresentation world,MapData map,MapProtectedSurface surface,
            PcgLandscapeData landscape,RailCurveSource rail,string[] keys=null)
        {
            var profiles=new List<PcgSettlementEdgeProfile>();var notes=new List<string>();
            foreach(var key in keys??Keys)
            {
                string dir=Folder+"/"+key,path=dir+"/Profile.asset";
                var p=AssetDatabase.LoadAssetAtPath<PcgSettlementEdgeProfile>(path);
                if(!p)
                {
                    Directory.CreateDirectory(dir);AssetDatabase.Refresh();
                    p=ScriptableObject.CreateInstance<PcgSettlementEdgeProfile>();p.name=key;
                    p.appearance=Need<PcgSiteAppearance>(AppearancePath(key));p.composition=Need<SettlementComposition>(CompositionPath(key));
                    if(WinterRuralTemplates.Keys.Contains(key))p.restoreMargin=6;
                    p.forest=world.vegetation;AssetDatabase.CreateAsset(p,path);
                }
                if(p.appearance.rotation!=Vector3.zero||p.forest!=world.vegetation||p.composition.centerCell!=p.appearance.centerCell)
                    throw new InvalidDataException("林缘来源坐标不一致："+key);
                var site=PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(p.appearance.prefab));
                try
                {
                    site.transform.position=p.appearance.position;
                    var blockers=site.GetComponentsInChildren<Renderer>(true).Where(r=>r.enabled).Select(r=>
                    {
                        bool road=false;for(var t=r.transform;t&&t!=site.transform;t=t.parent)if(t.name=="Paths and stepped approaches")road=true;
                        var b=r.bounds;b.Expand(new Vector3(2*(road?p.roadGap:p.buildingGap),0,2*(road?p.roadGap:p.buildingGap)));return b;
                    }).ToList();
                    blockers.AddRange(p.composition.openCourts.Select(c=>{c.center+=p.appearance.position;return c;}));
                    blockers.AddRange(map.Layout.Appearances.Where(a=>a!=p.appearance).SelectMany(a=>a.zones.Select(z=>z.bounds)));
                    blockers.AddRange(map.Branches.SelectMany(b=>b.Clearance.Select(z=>z.bounds)));
                    blockers.AddRange((world.abandonedRails??Array.Empty<PcgAbandonedRailProfile>()).Where(b=>b&&b.enabled).SelectMany(b=>b.appearance.zones.Select(z=>z.bounds)));
                    blockers.AddRange((world.settlementStops??Array.Empty<PcgSettlementRailStop>()).Where(s=>s&&s.appearance).SelectMany(s=>s.appearance.zones.Select(z=>z.bounds)));
                    var bounds=p.appearance.zones[0].bounds;foreach(var zone in p.appearance.zones)bounds.Encapsulate(zone.bounds);
                    var search=bounds;search.Expand(new Vector3(p.restoreMargin*2,0,p.restoreMargin*2));
                    var reserved=p.appearance.reservedCells.ToHashSet();
                    int row=Mathf.Max(0,Mathf.FloorToInt(search.min.z/1.5f)-2),col=Mathf.Max(0,Mathf.FloorToInt(search.min.x/map.CellW)-2);
                    int rows=Mathf.Min(map.Rows-row,Mathf.CeilToInt(search.size.z/1.5f)+5),cols=Mathf.Min(map.Cols-col,Mathf.CeilToInt(search.size.x/map.CellW)+5);
                    var closest=rail.Curves.SelectMany(c=>PcgBranchPresentation.Points(c)).Select(v=>v-rail.RootOffset)
                        .OrderBy(v=>(Flat(v)-Flat(p.appearance.position)).sqrMagnitude).First();
                    p.approachDirection=(Flat(closest)-Flat(p.appearance.position)).normalized;
                    var candidates=PcgForestScatter.Candidates(map,world.world.settings.biome,p.forest,col,row,cols,rows,landscape);
                    var trees=new List<PcgForestTree>();
                    foreach(var tree in candidates)
                    {
                        var at=tree.position;var mesh=p.forest.Model(tree);var mb=mesh.bounds;
                        float radius=new Vector2(Mathf.Max(Mathf.Abs(mb.min.x),Mathf.Abs(mb.max.x)),Mathf.Max(Mathf.Abs(mb.min.z),Mathf.Abs(mb.max.z))).magnitude*tree.height/p.forest.referenceHeight;
                        bool inside=reserved.Contains(tree.cellId);
                        if(!inside&&(p.restoreMargin<=0||Distance(bounds,at)>p.restoreMargin||!map.Placement.Blocks(at.x,at.z,true,radius)))continue;
                        float edge=Mathf.Min(at.x-bounds.min.x,bounds.max.x-at.x,at.z-bounds.min.z,bounds.max.z-at.z);
                        if((p.restoreMargin==0&&edge<radius)||blockers.Any(b=>Distance(b,at)<radius))continue;
                        var clearance=world.world.settings.clearance;
                        if(map.Placement.RailDistance(at.x,at.z,12)<clearance.trackHalfWidth+clearance.treeMargin+radius)continue;
                        float edgeFactor=1-Mathf.SmoothStep(0,1,Mathf.Clamp01(edge/p.edgeBand));
                        float patch=Mathf.PerlinNoise((at.x+p.seed*.013f)/p.patchScale,(at.z-p.seed*.009f)/p.patchScale);
                        float density=Mathf.Lerp(p.innerDensity,p.edgeDensity,edgeFactor)*Mathf.Lerp(.18f,1,Mathf.SmoothStep(.25f,.75f,patch));
                        if(Vector2.Angle(Flat(at)-Flat(p.appearance.position),p.approachDirection)<p.approachHalfAngle)density*=.18f;
                        float sample=Hash(at,p.seed);
                        if(sample<density)trees.Add(tree);
                    }
                    trees=PcgForestScatter.Ground(map,trees,p.forest,surface);
                    var local=trees.Select(t=>{t.position-=p.appearance.position;return t;}).ToArray();
                    var holder=new GameObject("聚落自然林缘 · "+key);
                    try
                    {
                        if(local.Length>0)
                        {
                            var mesh=PcgWorldForest.Detail(local,p.forest,key+"EdgeTrees");
                            string meshPath=dir+"/Trees.asset";var saved=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                            if(saved){EditorUtility.CopySerialized(mesh,saved);Object.DestroyImmediate(mesh);mesh=saved;EditorUtility.SetDirty(mesh);}
                            else AssetDatabase.CreateAsset(mesh,meshPath);
                            holder.AddComponent<MeshFilter>().sharedMesh=mesh;
                            holder.AddComponent<MeshRenderer>().sharedMaterial=p.forest.nearMaterial;
                        }
                        p.generatedPrefab=PrefabUtility.SaveAsPrefabAsset(holder,dir+"/Edges.prefab");
                    }
                    finally{Object.DestroyImmediate(holder);}
                    p.trees=local;p.terrainRevision=world.world.mapSource.Revision;p.landscapeFingerprint=world.landscape.ContentFingerprint;
                    p.sourceGeometryHash=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(p.appearance.prefab)).ToString();
                    EditorUtility.SetDirty(p);AssetDatabase.SaveAssetIfDirty(p);profiles.Add(p);
                    notes.Add(key+": restored="+trees.Count+"; original ecological candidates="+candidates.Count+"; actual render bounds/roads/courts protected; source="+path);
                }
                finally{PrefabUtility.UnloadPrefabContents(site);}
            }
            world.settlementEdges=(world.settlementEdges??Array.Empty<PcgSettlementEdgeProfile>()).Where(p=>p&&!profiles.Contains(p)).Concat(profiles).ToArray();
            EditorUtility.SetDirty(world);AssetDatabase.SaveAssets();Directory.CreateDirectory(Output);File.WriteAllLines(Output+"/sources.txt",notes);
            File.WriteAllLines(Output+"/sources-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".txt",notes);
            Debug.Log(string.Join("\n",notes));
        }

        [MenuItem("Snowrail/聚落/接入自然林缘（既有八场景）")]
        public static void ApplyScenes()
        {
            RequireScene();var profilePaths=World.settlementEdges.Select(AssetDatabase.GetAssetPath).ToArray();
            var map=World.world.mapSource.Load();
            var paths=new[]{"Assets/LocalWinterFoodWorldV01","Assets/LocalWinterFoodRebuildV01"}
                .SelectMany(d=>new[]{"G1cSnowJourney","G1cClassroomDemo","G1cExplorationJourney","GrainDelivery"}.Select(n=>d+"/"+n+".unity")).ToArray();
            string backup=Output+"/scene-backups/"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");Directory.CreateDirectory(backup);
            string Name(string path)=>Path.GetFileName(Path.GetDirectoryName(path))+"_"+Path.GetFileName(path);
            foreach(var path in paths)File.Copy(path,backup+"/"+Name(path));
            var written=new List<string>();var notes=new List<string>();
            try
            {
                foreach(var path in paths)
                {
                    var scene=EditorSceneManager.OpenScene(path);var world=World;var roots=scene.GetRootGameObjects();
                    world.settlementEdges=profilePaths.Select(Need<PcgSettlementEdgeProfile>).ToArray();
                    var boot=roots.SelectMany(r=>r.GetComponentsInChildren<PcgWorldBootstrap>(true)).Single();
                    if(boot.world!=world.world||boot.expectedPlaceFingerprint!=world.places.ContentFingerprint||boot.expectedLandscapeFingerprint!=world.landscape.ContentFingerprint)
                        throw new InvalidDataException("聚落林缘与现役场景版本不同："+path);
                    var root=roots.Single(r=>r.name=="白雪长途世界").transform;
                    PcgSettlementEdgeBuilder.BuildInto(root,world,map);EditorSceneManager.MarkSceneDirty(scene);written.Add(path);
                    if(!EditorSceneManager.SaveScene(scene))throw new IOException("林缘场景保存失败："+path);
                    notes.Add(path+": sites="+world.settlementEdges.Count(p=>p.enabled)+"; restored trees="+world.settlementEdges.Where(p=>p.enabled).Sum(p=>p.trees.Length));
                }
                File.WriteAllLines(backup+"/applied.txt",notes);
            }
            catch
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                foreach(var path in written){File.Copy(backup+"/"+Name(path),path,true);AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);}
                throw;
            }
            finally{EditorSceneManager.OpenScene(Main);}
            Debug.Log("自然林缘已接入主项目："+backup);
        }

        [MenuItem("Snowrail/聚落/查看城市与城镇自然林缘")]
        public static void Capture()=>WinterRegionalCityViews.CaptureSites(Keys.Select(k=>(k,AppearancePath(k))).ToArray(),"settlement-edges");
        static Vector2 Flat(Vector3 p)=>new Vector2(p.x,p.z);
        static float Distance(Bounds b,Vector3 p)
        {float x=Mathf.Max(0,Mathf.Max(b.min.x-p.x,p.x-b.max.x)),z=Mathf.Max(0,Mathf.Max(b.min.z-p.z,p.z-b.max.z));return Mathf.Sqrt(x*x+z*z);}
        static float Hash(Vector3 p,int seed)
        {unchecked{uint h=(uint)Mathf.RoundToInt(p.x*100)*73856093u^(uint)Mathf.RoundToInt(p.z*100)*19349663u^(uint)seed;h^=h>>16;h*=2246822519u;h^=h>>13;return(h&0xffffff)/16777216f;}}
        static T Need<T>(string path)where T:Object
        {var value=AssetDatabase.LoadAssetAtPath<T>(path);if(!value)throw new FileNotFoundException("缺少林缘来源："+path);return value;}
    }
}

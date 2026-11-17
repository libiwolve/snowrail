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
    internal static class WinterLocalRadiation
    {
        const string Main="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity";
        const string Folder="Assets/Art/WinterLocalRadiation";
        internal static string Output=>Path.GetFullPath("../../美术/主项目集成-2026-11-14/local-radiation");
        static PcgWorldPresentation World=>AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
        static void RequireScene()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorSceneManager.sceneCount!=1||EditorSceneManager.GetActiveScene().path!=Main||EditorSceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("请在单个已保存主沙盘编辑状态接入局部核污染。");
        }
        [MenuItem("Snowrail/聚落与沿线/制作弹坑局部污染与废弃住屋")]
        static void Configure()
        {
            RequireScene();Directory.CreateDirectory(Folder);Directory.CreateDirectory(Output);AssetDatabase.Refresh();
            var world=World;string path=Folder+"/LocalRadiation.asset";
            var source=AssetDatabase.LoadAssetAtPath<PcgLocalRadiationProfile>(path);
            if(!source)
            {
                source=ScriptableObject.CreateInstance<PcgLocalRadiationProfile>();source.terrainRevision=world.world.mapSource.Revision;
                source.source=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(WinterImpactRuins.Art+"/Appearance.asset");
                source.Validate();AssetDatabase.CreateAsset(source,path);
            }
            world.localRadiation=source;EditorUtility.SetDirty(world);AssetDatabase.SaveAssets();
            var map=world.world.LoadMapData();var rail=world.world.LoadFinalRail(map);var stations=world.world.LoadStations(map,rail);
            var landscape=world.landscape.Read(map,world.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
            var surface=new MapProtectedSurface(map,world.sharedSurface,landscape.Delta);
            PcgPlacePreparation.Apply(world.places,world.world,map,surface,rail.File.pHash,stations.SourceHash,world.landscape);
            PcgBranchPreparation.Apply(world.branches,world.world,map,rail,world.landscape);
            var notes=new List<string>();var changed=new List<PcgSettlementHabitationProfile>();
            string backup=Output+"/source-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");Directory.CreateDirectory(backup);
            foreach(var profile in world.habitation)
            {
                if(Vector2.Distance(new Vector2(profile.site.position.x,profile.site.position.z),new Vector2(source.Center.x,source.Center.z))>source.cautionRadius+120)continue;
                string profilePath=AssetDatabase.GetAssetPath(profile);File.Copy(profilePath,backup+"/"+profile.site.centerCell+"-before.asset");
                var root=PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(profile.site.prefab));
                try
                {
                    var positions=profile.houses.ToDictionary(h=>h.moduleName,h=>profile.site.position+Quaternion.Euler(profile.site.rotation)*
                        root.transform.InverseTransformPoint(root.GetComponentsInChildren<Transform>(true).Single(t=>t.name==h.moduleName).position));
                    int restricted=0;
                    foreach(var house in profile.houses)
                    {
                        if(source.AtMapLocal(positions[house.moduleName])!=PcgRadiationBand.Restricted)continue;
                        restricted++;house.condition=SettlementHouseCondition.Weathered;
                    }
                    if(restricted==0)continue;
                    // Keep a small inhabited remnant only on the city's side outside the restricted zone.
                    if(profile.houses.Length>=20&&!profile.houses.Any(h=>h.condition==SettlementHouseCondition.Maintained))
                    {
                        var survivor=profile.houses.Where(h=>source.AtMapLocal(positions[h.moduleName])!=PcgRadiationBand.Restricted)
                            .OrderByDescending(h=>Vector3.SqrMagnitude(positions[h.moduleName]-source.Center)).FirstOrDefault();
                        if(survivor!=null)survivor.condition=SettlementHouseCondition.Maintained;
                    }
                    changed.Add(profile);EditorUtility.SetDirty(profile);
                    notes.Add(profile.site.centerCell+": restricted houses="+restricted+"/"+profile.houses.Length+"; maintained="+profile.houses.Count(h=>h.condition==SettlementHouseCondition.Maintained)+". Exterior only; no population or supply-state mutation.");
                }
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            if(changed.Count>0)WinterSettlementHabitation.ApplyProfiles(changed.ToArray());
            var sign=WinterRadiationWarningArt.Sign();
            var crater=new WinterCraterPerimeterModels.CraterSurface(AssetDatabase.LoadAssetAtPath<Mesh>(WinterImpactRuins.Art+"/Crater.asset"),surface,source.Center);
            Attach(source.source,new[]{new Vector3(0,0,-32),new Vector3(28,0,0),new Vector3(-25,0,18)},
                p=>crater.Height(p.x,p.z),source,sign,backup);
            foreach(var profile in changed.Where(p=>p.houses.Length<=3&&!p.houses.Any(h=>h.condition==SettlementHouseCondition.Maintained)))
                Attach(profile.site,new[]{new Vector3(2.3f,0,0)},p=>
                {
                    var at=profile.site.position+p;if(!surface.TrySample(at.x,at.z,out float y))throw new InvalidOperationException("警示牌缺少地表。");return y-profile.site.position.y;
                },source,sign,backup);
            foreach(var edge in world.settlementEdges.Where(e=>changed.Any(p=>p.site==e.appearance)))
            {edge.sourceGeometryHash=AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(edge.appearance.prefab)).ToString();EditorUtility.SetDirty(edge);}
            CheckBands(source);AssetDatabase.SaveAssets();File.WriteAllLines(backup+"/applied.txt",notes);
            Debug.Log("局部污染来源与废弃住屋已接源资产；尚需将同一来源接入场景查询。"+backup);
        }
        static void Attach(PcgSiteAppearance site,Vector3[] points,Func<Vector3,float> height,PcgLocalRadiationProfile source,GameObject sign,string backup)
        {
            string path=AssetDatabase.GetAssetPath(site.prefab);var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                const string name="旧辐射警示 · 不阻挡通行";var old=root.transform.Find(name);
                if(old)
                {
                    if(old.GetComponent<PcgRadiationWarningMarker>()?.source!=source)throw new InvalidOperationException("保留已有不同来源警示牌。");return;
                }
                File.Copy(path,backup+"/"+site.centerCell+"-before-signs.prefab");
                var group=new GameObject(name);group.transform.SetParent(root.transform,false);group.AddComponent<PcgRadiationWarningMarker>().source=source;
                for(int i=0;i<points.Length;i++)
                {
                    var at=points[i];at.y=height(at);var go=(GameObject)PrefabUtility.InstantiatePrefab(sign,group.transform);
                    go.transform.SetLocalPositionAndRotation(at,Quaternion.Euler(i==1?6:0,i*120,i==0?-8:12));PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
                }
                var b=SettlementCompositionBaker.BoundsOf(group);b.center+=site.position;
                foreach(var r in group.GetComponentsInChildren<Renderer>())
                {
                    var bounds=r.bounds;bounds.center+=site.position;
                    if(!site.zones.Any(z=>bounds.min.x>=z.bounds.min.x&&bounds.max.x<=z.bounds.max.x&&bounds.min.z>=z.bounds.min.z&&bounds.max.z<=z.bounds.max.z))
                        throw new InvalidOperationException("警示牌超出既有占地，未保存："+site.centerCell);
                }
                if(!PrefabUtility.SaveAsPrefabAsset(root,path))throw new IOException(path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        static void CheckBands(PcgLocalRadiationProfile p)
        {
            var center=p.Center;
            if(p.AtMapLocal(center)!=PcgRadiationBand.Restricted||p.AtMapLocal(center+Vector3.right*(p.restrictedRadius+.1f))!=PcgRadiationBand.Caution||
                p.AtMapLocal(center+Vector3.right*(p.cautionRadius+.1f))!=PcgRadiationBand.OutsideLocalZone)
                throw new InvalidOperationException("局部污染边界读取错误。");
        }
        [MenuItem("Snowrail/聚落与沿线/接入局部污染查询到现役沙盘")]
        static void Apply()
        {
            RequireScene();var world=World;if(!world.localRadiation)throw new InvalidOperationException("先建立局部污染来源。");world.localRadiation.Validate();CheckBands(world.localRadiation);
            string backup=Output+"/scenes-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");Directory.CreateDirectory(backup);
            var paths=new[]{"Assets/LocalWinterFoodWorldV01","Assets/LocalWinterFoodRebuildV01"}.SelectMany(d=>new[]{"G1cSnowJourney","G1cClassroomDemo","G1cExplorationJourney","GrainDelivery"}.Select(n=>d+"/"+n+".unity")).ToArray();
            string Name(string path)=>Path.GetFileName(Path.GetDirectoryName(path))+"_"+Path.GetFileName(path);
            foreach(string path in paths)File.Copy(path,backup+"/"+Name(path));var changed=new List<string>();
            try
            {
                foreach(string path in paths)
                {
                    var scene=EditorSceneManager.OpenScene(path);world=World;var roots=scene.GetRootGameObjects();
                    var boot=roots.SelectMany(r=>r.GetComponentsInChildren<PcgWorldBootstrap>(true)).Single();
                    if(boot.world!=world.world||boot.expectedTerrainRevision!=world.world.mapSource.Revision||boot.expectedPlaceFingerprint!=world.places.ContentFingerprint)
                        throw new InvalidOperationException("污染场景来源不同，未保存。");
                    if(!roots.SelectMany(r=>r.GetComponentsInChildren<PcgRadiationWarningMarker>(true)).Any(m=>m.source==world.localRadiation))throw new InvalidOperationException("场景缺少同源警示外观。");
                    boot.localRadiation=world.localRadiation;boot.expectedRadiationFingerprint=world.localRadiation.ContentFingerprint;EditorUtility.SetDirty(boot);
                    EditorSceneManager.MarkSceneDirty(scene);changed.Add(path);if(!EditorSceneManager.SaveScene(scene))throw new IOException(path);
                }
                File.WriteAllLines(backup+"/applied.txt",changed);File.WriteAllText(backup+"/source-hash.txt",World.localRadiation.ContentFingerprint);
            }
            catch
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                foreach(string path in changed){File.Copy(backup+"/"+Name(path),path,true);AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);}throw;
            }
            finally{EditorSceneManager.OpenScene(Main);}
            Debug.Log("现役沙盘已接入同源局部核污染查询："+backup);
        }
        [MenuItem("Snowrail/聚落与沿线/查看局部污染废弃住屋")]
        static void Capture()
        {
            RequireScene();var world=World;var profiles=world.habitation.Where(p=>p.site.centerCell==676916||p.site.centerCell==806451);
            WinterRegionalCityViews.CaptureSites(profiles.Select(p=>(p.site.centerCell.ToString(),AssetDatabase.GetAssetPath(p.site))).ToArray(),"local-radiation");
            var go=new GameObject("临时辐射警示取景"){hideFlags=HideFlags.HideAndDontSave};var prior=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");Directory.CreateDirectory(Output+"/views");
            try
            {
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",Output+"/views");var cam=go.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;
                var at=world.localRadiation.Center+world.world.mapSource.RootOffset+new Vector3(0,0,-32);
                WinterTeamViews.Close(cam,Object.FindObjectsOfType<MapStreamChunk>(),"old-warning",at+new Vector3(5,3,-6),at+Vector3.up,55);
            }
            finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",prior);Object.DestroyImmediate(go);}
        }
    }
}

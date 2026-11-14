using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Small exterior clues with explicit footprints beside the existing railway, with no events or routing state.
    internal static class WinterRailRemnantSigns
    {
        const string Folder="Assets/Art/WinterRailRemnantSigns";
        const string Marker="旧岔线标识";
        const string Main="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity";
        static string Output=>Path.GetFullPath("../../美术/主项目集成-2026-11-14/rail-signs");
        static readonly string[] Profiles={"Assets/Art/WinterCoalSpur/Profile.asset","Assets/Art/WinterMilitaryRailConnection/Profile.asset"};
        static PcgWorldPresentation World=>AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
        static void RequireScene()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||scene.path!=Main||EditorSceneManager.sceneCount!=1)
                throw new InvalidOperationException("请在单个已保存主沙盘制作旧铁路标识。");
        }
        static float Distance(Vector3 p,Vector3 a,Vector3 b)
        {
            p.y=a.y=b.y=0;var d=b-a;float t=d.sqrMagnitude>0?Mathf.Clamp01(Vector3.Dot(p-a,d)/d.sqrMagnitude):0;return Vector3.Distance(p,a+t*d);
        }
        [MenuItem("Snowrail/聚落与沿线/补齐两处旧岔线标识")]
        static void Create()
        {
            RequireScene();Directory.CreateDirectory(Folder);Directory.CreateDirectory(Output);AssetDatabase.Refresh();
            var world=World;var map=world.world.LoadMapData();var rail=world.world.LoadFinalRail(map);var stations=world.world.LoadStations(map,rail);
            var landscape=world.landscape.Read(map,world.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
            var surface=new MapProtectedSurface(map,world.sharedSurface,landscape.Delta);
            PcgPlacePreparation.Apply(world.places,world.world,map,surface,rail.File.pHash,stations.SourceHash,world.landscape);
            PcgBranchPreparation.Apply(world.branches,world.world,map,rail,world.landscape);
            var mainPoints=PcgBranchPresentation.Points(rail.Curves.Single(c=>c.group=="trunk")).Select(p=>p-rail.RootOffset).ToArray();
            string backup=Output+"/source-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");Directory.CreateDirectory(backup);
            var notes=new System.Collections.Generic.List<string>();
            for(int kind=0;kind<Profiles.Length;kind++)
            {
                var profile=AssetDatabase.LoadAssetAtPath<PcgAbandonedRailProfile>(Profiles[kind]);var route=profile.Read();var prefab=WinterRailRemnantSignModels.Model(kind==1);
                string path=AssetDatabase.GetAssetPath(profile.appearance.prefab);File.Copy(path,backup+"/rail-"+kind+".prefab");
                var root=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if(root.transform.Find(Marker)){notes.Add(Profiles[kind]+": existing marker retained.");continue;}
                    var sign=(GameObject)PrefabUtility.InstantiatePrefab(prefab,root.transform);sign.name=Marker;
                    float arc=0;bool found=false;
                    for(int i=1;i+1<route.worldPoints.Length&&!found;i++)
                    {
                        arc+=Vector3.Distance(route.worldPoints[i-1],route.worldPoints[i]);if(arc<20)continue;if(arc>65)break;
                        if(route.bridgeSpans.Any(span=>arc>=span.x-2&&arc<=span.y+2))continue;
                        var point=route.worldPoints[i]-route.rootOffset;var heading=route.worldPoints[i+1]-route.worldPoints[i-1];heading.y=0;heading.Normalize();
                        foreach(float side in new[]{1f,-1f})
                        {
                            var at=point+Vector3.Cross(Vector3.up,heading)*(.83f*side);if(!surface.TrySample(at.x,at.z,out float y))continue;
                            var cell=SettlementCompositionBaker.CellAt(map,at.x,at.z);if(cell.HasWater||cell.IsLake)continue;
                            at.y=y+.02f;sign.transform.SetLocalPositionAndRotation(at,Quaternion.LookRotation(heading));
                            var bounds=SettlementCompositionBaker.BoundsOf(sign);
                            var cells=PcgFootprintCells.Cover(map,new[]{bounds},Array.Empty<int>());
                            if(cells.Any(id=>map.Layout.IsSettlementCell(id)))continue;
                            bool Overlaps(Bounds other)=>bounds.min.x<=other.max.x&&bounds.max.x>=other.min.x&&bounds.min.z<=other.max.z&&bounds.max.z>=other.min.z;
                            if(map.Layout.Appearances.Any(site=>site.zones.Any(z=>Overlaps(z.bounds))))continue;
                            if(world.abandonedRails.Where(p=>p&&p!=profile).Any(p=>p.appearance.zones.Any(z=>Overlaps(z.bounds))))continue;
                            float radius=new Vector2(bounds.extents.x,bounds.extents.z).magnitude;
                            if(mainPoints.Skip(1).Select((v,k)=>Distance(bounds.center,mainPoints[k],v)).Any(d=>d<profile.railSurface.HalfWidth+radius+.15f))continue;
                            if(route.worldPoints.Skip(1).Select((v,k)=>Distance(bounds.center,route.worldPoints[k]-route.rootOffset,v-route.rootOffset)).Any(d=>d<profile.railSurface.HalfWidth+radius+.12f))continue;
                            float lo=y,hi=y;bool supported=true;
                            for(int k=0;k<4;k++)
                            {
                                float x=(k&1)==0?bounds.min.x:bounds.max.x,z=(k&2)==0?bounds.min.z:bounds.max.z;
                                if(!surface.TrySample(x,z,out float ground)){supported=false;break;}lo=Mathf.Min(lo,ground);hi=Mathf.Max(hi,ground);
                            }
                            if(!supported||hi-lo>.12f)continue;
                            sign.transform.localPosition+=Vector3.up*(hi-y);PrefabUtility.RecordPrefabInstancePropertyModifications(sign.transform);
                            bounds=SettlementCompositionBaker.BoundsOf(sign);
                            profile.appearance.zones=profile.appearance.zones.Concat(new[]{new PcgSiteZone{purpose="旧岔线标识实际占地",bounds=bounds}}).ToArray();
                            profile.appearance.reservedCells=PcgFootprintCells.Cover(map,profile.appearance.zones.Select(z=>z.bounds),profile.appearance.reservedCells);
                            EditorUtility.SetDirty(profile.appearance);
                            notes.Add(Profiles[kind]+": marker at "+sign.transform.localPosition+", branchArc="+arc+"; explicit sign footprint="+bounds+"; original rail zones retained.");found=true;break;
                        }
                    }
                    if(!found)throw new InvalidOperationException("旧标识找不到不侵轨的位置："+profile.name);
                    if(!PrefabUtility.SaveAsPrefabAsset(root,path))throw new IOException(path);
                }
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            AssetDatabase.SaveAssets();File.WriteAllLines(backup+"/applied.txt",notes);Debug.Log("两处旧铁路标识源已保存："+backup);
        }
        [MenuItem("Snowrail/聚落与沿线/保存并查看旧岔线标识")]
        static void Capture()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorSceneManager.GetActiveScene().path!=Main)throw new InvalidOperationException("请回到主沙盘编辑状态。");
            var go=new GameObject("临时旧牌取景"){hideFlags=HideFlags.HideAndDontSave};string previous=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");Directory.CreateDirectory(Output+"/views");
            try
            {
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",Output+"/views");var camera=go.AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.enabled=false;var chunks=Object.FindObjectsOfType<MapStreamChunk>();
                for(int i=0;i<Profiles.Length;i++)
                {
                    var profile=AssetDatabase.LoadAssetAtPath<PcgAbandonedRailProfile>(Profiles[i]);var layer=Object.FindObjectsOfType<PcgAbandonedRailLayer>().Single(l=>l.profile==profile);
                    var sign=layer.GetComponentsInChildren<Transform>(true).Single(t=>t.name==Marker);var at=sign.position;var h=sign.forward;var side=sign.right;
                    string label=i==0?"coal-sign":"military-sign";
                    WinterTeamViews.Close(camera,chunks,label,at-h*3.2f+side*1.5f+Vector3.up*2,at+Vector3.up*.8f,49);
                    WinterTeamViews.Close(camera,chunks,label+"-context",at-h*14+side*12+Vector3.up*12,at,57);
                }
            }
            finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",previous);Object.DestroyImmediate(go);}
            if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()))throw new IOException("主沙盘保存失败。");
            File.WriteAllText(Output+"/views/saved.txt",Main+"; both markers present as nested prefab instances; no routes/events altered.");
        }
    }
}

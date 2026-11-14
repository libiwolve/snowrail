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
    // Sandbox exterior only: shallow sealed facade, exterior equipment, no excavation or interior scene.
    public static class WinterMineEntranceIntegration
    {
        const string Art="Assets/Art/WinterMineEntranceK1Surface",Local="Assets/LocalWinterMineEntranceK1";
        const string Source="Assets/LocalWinterRangeForestV04bSnow/RangeForestPreview.unity";
        const string Relative="WinterMineEntranceK1";
        static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
        [Serializable] sealed class Result
        {
            public string sourceSceneHash,scope="Sandbox entrance exterior only. Nearby surface coal evidence, no underground deposit or accessible interior. Source terrain/rail unchanged; shared entrance footprint filters existing forest.";
            public int cell,removedTrees,forestChunks;public Vector3 position;public float yaw;public Bounds footprint;
        }
        public static void Build()
        {
            try
            {
                if(Directory.Exists(Local)||Directory.Exists("Assets/StreamingAssets/WildernessChunks/"+Relative))throw new IOException("矿口场景已存在，保留现有修改。");
                Directory.CreateDirectory(Output);string sourceHash=PcgGenerationFingerprint.HashFile(Source);
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterMountainSnow/Presentation.asset");
                using(var hold=new PcgGenerationAssetLease(p))
                {
                    var scene=EditorSceneManager.OpenScene(Source);PcgSavedWorldScene.Verify(scene);
                    var map=p.world.LoadMapData();p.world.LoadFinalRail(map);
                    string deltaPath=Path.GetDirectoryName(Source)+"/delta.csv";
                    if(PcgGenerationFingerprint.HashFile(deltaPath)!="DBB01B9C1EA0D1E2AD84A4253F6F2D84FA14CFF10C1D3784FDDC98FF0E632982")throw new Exception("矿口需要已固定的V04b地表。");
                    var delta=File.ReadLines(deltaPath).Skip(1).Select(line=>line.Split(',')).ToDictionary(pair=>int.Parse(pair[0]),pair=>float.Parse(pair[1],System.Globalization.CultureInfo.InvariantCulture));
                    var surface=new MapProtectedSurface(map,p.sharedSurface,delta);
                    var cell=map.Cells[447432];float y=Height(surface,cell.X,cell.Z);
                    var forward=new Vector3(Height(surface,cell.X+1,cell.Z)-Height(surface,cell.X-1,cell.Z),0,
                        Height(surface,cell.X,cell.Z+1)-Height(surface,cell.X,cell.Z-1)).normalized;
                    if(forward.sqrMagnitude<.9f)throw new InvalidOperationException("K1口面缺少可辨坡向。");
                    var yaw=Quaternion.LookRotation(forward).eulerAngles.y;
                    var appearance=AssetDatabase.LoadAssetAtPath<PcgSiteAppearance>(Art+"/MineEntrance.asset");
                    if(!appearance)appearance=CreateAppearance(surface,cell.Index,new Vector3(cell.X,y,cell.Z),yaw);
                    using(var siteLease=new PcgGenerationAssetLease(appearance))
                    {
                        if(appearance.centerCell!=cell.Index||!appearance.prefab||appearance.zones.Length!=1)throw new InvalidOperationException("矿口配置不完整。");
                        var footprint=appearance.zones[0].bounds;
                        var ids=PcgFootprintCells.Cover(map,new[]{footprint},new int[0]);
                        foreach(int id in ids)
                        {
                            var c=map.Cells[id];
                            if(c.HasWater||c.IsLake||map.Layout.IsSettlementCell(id)||map.Placement.Blocks(c.X,c.Z,false))
                                throw new InvalidOperationException("矿口外观占地碰到水域/站轨保护："+id);
                        }
                        appearance.reservedCells=ids;EditorUtility.SetDirty(appearance);
                        var root=new GameObject("矿洞入口_K1_仅沙盘外观");root.transform.position=p.world.mapSource.RootOffset;
                        var go=(GameObject)PrefabUtility.InstantiatePrefab(appearance.prefab,root.transform);
                        go.transform.localPosition=appearance.position;go.transform.localRotation=Quaternion.Euler(appearance.rotation);
                        var binding=root.AddComponent<PcgMineEntranceLayer>();binding.appearance=appearance;
                        binding.revision=p.world.mapSource.Revision;binding.nearbySurfaceCoalOnly=true;
                        Directory.CreateDirectory(Local+"/Forest");AssetDatabase.Refresh();
                        var report=new Result{sourceSceneHash=sourceHash,cell=cell.Index,position=appearance.position,yaw=appearance.rotation.y,footprint=footprint};
                        foreach(var chunk in Object.FindObjectsOfType<MapStreamChunk>().Where(c=>c.forestInstances).ToArray())
                        {
                            var b=chunk.localBounds;
                            if(b.max.x<footprint.min.x-10||b.min.x>footprint.max.x+10||b.max.z<footprint.min.z-10||b.min.z>footprint.max.z+10)continue;
                            var data=MapForestFile.Read(Application.streamingAssetsPath+"/WildernessChunks/"+chunk.relativeFile,48L<<20,chunk.forestInstances.revision);
                            var trees=data.trees.Where(t=>!Touches(t,chunk.forestInstances,footprint)).ToList();
                            if(trees.Count==data.trees.Length)continue;
                            report.removedTrees+=data.trees.Length-trees.Count;report.forestChunks++;
                            if(trees.Count==0)
                            {
                                foreach(var stream in Object.FindObjectsOfType<MapStreamController>())stream.chunks=stream.chunks.Where(c=>c!=chunk).ToArray();
                                var patch=chunk.GetComponent<MapDetailPatch>();
                                foreach(var detail in Object.FindObjectsOfType<MapDetailController>())detail.patches=detail.patches.Where(q=>q!=patch).ToArray();
                                Object.DestroyImmediate(chunk.gameObject);continue;
                            }
                            var far=PcgForestAngleCards.Build(trees,chunk.name+"Overview");AssetDatabase.CreateAsset(far,Local+"/Forest/"+far.name+".asset");
                            chunk.relativeFile=Relative+"/Forest/"+chunk.name+".bytes";
                            chunk.meshBytes=MapForestWriter.Write(trees,chunk.forestInstances.revision,Application.streamingAssetsPath+"/WildernessChunks/"+chunk.relativeFile);
                            chunk.overview.GetComponent<MeshFilter>().sharedMesh=far;
                            // Original bounds are conservative for the retained subset.
                        }
                        AssetDatabase.SaveAssets();string target=Local+"/MineEntranceOnMap.unity";
                        if(!EditorSceneManager.SaveScene(scene,target,true))throw new IOException("矿口场景保存失败。");
                        EditorSceneManager.OpenScene(target);PcgSavedWorldScene.Verify(EditorSceneManager.GetActiveScene());
                        if(!Object.FindObjectOfType<PcgMineEntranceLayer>().appearance)throw new Exception("重开后矿口配置丢失。");
                        if(sourceHash!=PcgGenerationFingerprint.HashFile(Source))throw new Exception("原地图场景被修改。");
                        var camera=Camera.main;var chunks=Object.FindObjectsOfType<MapStreamChunk>();
                        var at=appearance.position+p.world.mapSource.RootOffset;var rotation=Quaternion.Euler(appearance.rotation);
                        WinterTeamViews.Close(camera,chunks,"mine-entrance",at+rotation*new Vector3(-13,7,-20),at+rotation*new Vector3(2,2,0),56);
                        WinterTeamViews.Close(camera,chunks,"mine-mouth",at+rotation*new Vector3(-3,2.8f,-9),at+rotation*new Vector3(0,1.8f,0),56);
                        camera.orthographic=true;camera.orthographicSize=65;
                        var offset=rotation*new Vector3(-65,95,-100);camera.transform.SetPositionAndRotation(at+offset,Quaternion.LookRotation(-offset));
                        WinterTeamViews.Save(camera,"mine-in-landscape",1600,1000);
                        File.WriteAllText(Path.Combine(Output,"result.json"),JsonUtility.ToJson(report,true));
                        File.WriteAllText(Path.Combine(Output,"saved.txt"),"Entrance-only facade and exterior equipment saved/reopened on actual K1 hillside. No terrain excavation, underground geometry or exploration logic. Candidate map still not a published driving world.");
                    }
                }
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        static PcgSiteAppearance CreateAppearance(IMapSurface surface,int cell,Vector3 at,float yaw)
        {
            if(Directory.Exists(Art))throw new IOException("入口源目录已存在但配方不完整，保留人工修改。");
            Directory.CreateDirectory(Art+"/Facade");AssetDatabase.Refresh();
            var facade=new GameObject("矿洞浅入口_无内部");new WinterMineModels(facade.transform,Art+"/Facade").Portal(true);
            // Entrance-only source has no approach/exploration anchor or deep tunnel marker.
            foreach(var t in facade.GetComponentsInChildren<Transform>().Where(t=>t!=facade.transform&&
                (t.name.StartsWith("地形接口")||t.name.StartsWith("接近点"))).ToArray())Object.DestroyImmediate(t.gameObject);
            var portal=PrefabUtility.SaveAsPrefabAsset(facade,Art+"/Facade/Entrance.prefab");Object.DestroyImmediate(facade);
            var assembly=new GameObject("煤矿入口与外部设备");var rotation=Quaternion.Euler(0,yaw,0);
            float Ground(Vector3 local){var q=at+rotation*local;return Height(surface,q.x,q.z)-at.y;}
            var face=(GameObject)PrefabUtility.InstantiatePrefab(portal,assembly.transform);
            foreach(var f in face.GetComponentsInChildren<MeshFilter>().Where(f=>f.name.StartsWith("洞侧碎岩")))
            {var c=f.sharedMesh.bounds.center;f.transform.localPosition+=Vector3.up*Ground(c);}
            var loading=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/WinterMineTemplate/装矿架/装矿架.prefab"),assembly.transform);
            var loadingAt=new Vector3(8.7f,0,-1.7f);loadingAt.y=Ground(loadingAt);loading.transform.localPosition=loadingAt;
            var cart=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/WinterMineTemplate/废矿车/废矿车.prefab"),assembly.transform);
            var cartAt=new Vector3(0,0,-4.4f);cartAt.y=Ground(cartAt)+.10f;cart.transform.localPosition=cartAt;
            var iron=AssetDatabase.LoadAssetAtPath<Material>(Art+"/Facade/铁件.mat");var wood=AssetDatabase.LoadAssetAtPath<Material>(Art+"/Facade/老木支护.mat");
            for(int i=0;i<9;i++)
            {
                float z=-7+i*.85f;var local=new Vector3(0,0,z);local.y=Ground(local)+.04f;
                Box(assembly.transform,"外部废矿轨木枕",local,new Vector3(1.55f,.11f,.2f),wood);
            }
            foreach(float x in new[]{-.47f,.47f})for(int i=0;i<9;i++)
            {
                var a=new Vector3(x,0,-7+i*.8f);var b=a+Vector3.forward*.8f;a.y=Ground(a)+.13f;b.y=Ground(b)+.13f;
                var beam=Box(assembly.transform,"外部废矿轨",(a+b)*.5f,new Vector3(.08f,.12f,Vector3.Distance(a,b)),iron);beam.transform.localRotation=Quaternion.LookRotation(b-a);
            }
            var prefab=PrefabUtility.SaveAsPrefabAsset(assembly,Art+"/MineEntranceK1.prefab");Object.DestroyImmediate(assembly);
            var bounds=PcgLandmarkPlacement.PrefabBounds(prefab);var worldBounds=new Bounds(at,Vector3.zero);
            for(int i=0;i<8;i++)worldBounds.Encapsulate(at+rotation*(bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));
            worldBounds.Expand(new Vector3(1.6f,0,1.6f));
            var profile=ScriptableObject.CreateInstance<PcgSiteAppearance>();profile.centerCell=cell;profile.prefab=prefab;profile.position=at;profile.rotation=new Vector3(0,yaw,0);
            profile.zones=new[]{new PcgSiteZone{purpose="矿口与外部设备统一占地_不含地下",bounds=worldBounds}};
            AssetDatabase.CreateAsset(profile,Art+"/MineEntrance.asset");AssetDatabase.SaveAssets();return profile;
        }
        static GameObject Box(Transform parent,string name,Vector3 at,Vector3 size,Material material)
        {
            var box=GameObject.CreatePrimitive(PrimitiveType.Cube);box.name=name;box.transform.SetParent(parent,false);box.transform.localPosition=at;box.transform.localScale=size;
            Object.DestroyImmediate(box.GetComponent<Collider>());box.GetComponent<Renderer>().sharedMaterial=material;return box;
        }
        static float Height(IMapSurface surface,float x,float z){if(!surface.TrySample(x,z,out float y))throw new InvalidOperationException("矿口超出有效地表。");return y;}
        static bool Touches(PcgForestTree tree,MapForestInstanceSet models,Bounds footprint)
        {
            var b=models.Model(tree.palette,tree.variant).bounds;float radius=new Vector2(Mathf.Abs(b.center.x)+b.extents.x,Mathf.Abs(b.center.z)+b.extents.z).magnitude*tree.height/models.referenceHeight;
            float dx=Mathf.Max(0,Mathf.Max(footprint.min.x-tree.position.x,tree.position.x-footprint.max.x));
            float dz=Mathf.Max(0,Mathf.Max(footprint.min.z-tree.position.z,tree.position.z-footprint.max.z));return dx*dx+dz*dz<=radius*radius;
        }
        [MenuItem("Snowrail/地标/打开地图上的矿洞入口")]
        public static void Open(){if(!Application.isPlaying&&EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(Local+"/MineEntranceOnMap.unity");}
    }
}

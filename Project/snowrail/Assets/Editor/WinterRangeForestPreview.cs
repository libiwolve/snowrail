using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Persisted visual candidate, deliberately not published as a playable authoritative world.
    public static class WinterRangeForestPreview
    {
        static string Source=>Environment.GetEnvironmentVariable("SNOWRAIL_RANGE_SOURCE")??"Assets/LocalWinterSettledStations/G1cSnowJourney.unity";
        static string Version {
            get {
                string value=Environment.GetEnvironmentVariable("SNOWRAIL_RANGE_VERSION")??"V02";
                if(!System.Text.RegularExpressions.Regex.IsMatch(value,@"^V[0-9]{2}([A-Za-z][A-Za-z0-9]*)?$"))
                    throw new ArgumentException("山林候选版本需为V02或V03等独立标识。");
                return value;
            }
        }
        static string Local=>"Assets/LocalWinterRangeForest"+Version;
        static string Relative=>"WinterRangeForest"+Version;
        static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
        [Serializable] sealed class Binding {public string revision,curveHash,stationHash,csvSha256;}
        [Serializable] sealed class Report
        {
            public string csvHash,scope,presentation,sourceScene,sourceSceneHash;
            public int changedCells,terrainChunks,forestChunks,treesReviewed,treesRaised,protectedCellsChecked;
            public long sharedPaletteVertices;
            public float maximumTreeRaise;
        }
        public static void Build()
        {
            try
            {
                if(Directory.Exists(Local)||Directory.Exists("Assets/StreamingAssets/WildernessChunks/"+Relative))throw new IOException("保留已有山林候选。");
                Directory.CreateDirectory(Output);
                string csv=Environment.GetEnvironmentVariable("SNOWRAIL_SPUR_CSV"),manifest=Environment.GetEnvironmentVariable("SNOWRAIL_SPUR_MANIFEST");
                var binding=JsonUtility.FromJson<Binding>(File.ReadAllText(manifest));var hash=PcgGenerationFingerprint.HashFile(csv);
                if(binding==null||hash!=binding.csvSha256)throw new Exception("候选文件与绑定不符。");
                var sourceHash=PcgGenerationFingerprint.HashFile(Source);
                string presentation=Environment.GetEnvironmentVariable("SNOWRAIL_RANGE_PRESENTATION")??"Assets/Art/WinterSettledStations/Presentation.asset";
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(presentation);
                using(var hold=new PcgGenerationAssetLease(p))
                {
                    var scene=EditorSceneManager.OpenScene(Source);PcgSavedWorldScene.Verify(scene);
                    var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var station=p.world.LoadStations(map,rail);
                    if(binding.revision!=p.world.mapSource.Revision||binding.curveHash!=rail.File.pHash||binding.stationHash!=station.SourceHash)throw new Exception("山形不是当前世界输入。");
                    var delta=new Dictionary<int,float>();var seen=new HashSet<int>();var lines=File.ReadAllLines(csv);
                    if(lines.Length<2||lines[0].Trim().TrimStart('\uFEFF')!="cell,delta")throw new Exception("候选CSV格式错误。");
                    for(int i=1;i<lines.Length;i++)
                    {
                        var parts=lines[i].Split(',');
                        if(parts.Length!=2||!int.TryParse(parts[0],out int id)||id<0||id>=map.Cells.Length||
                            !float.TryParse(parts[1],NumberStyles.Float,CultureInfo.InvariantCulture,out float d)||float.IsNaN(d)||float.IsInfinity(d)||d<0||!seen.Add(id))throw new Exception("候选行无效："+i);
                        if(d>0)delta.Add(id,d);
                    }
                    Debug.Log("山林候选：构建共同地表 "+Version);
                    var baseline=new MapProtectedSurface(map,p.sharedSurface);var surface=new MapProtectedSurface(map,p.sharedSurface,delta);
                    var report=new Report{csvHash=hash,changedCells=delta.Count,scope="Saved visual candidate only. Existing tree identities/XZ/species preserved and regrounded on candidate surface. Climate/ecology/hydrology not recomputed. Train/bootstrap disabled; no authoritative publication."};
                    report.presentation=presentation;
                    report.sourceScene=Source;report.sourceSceneHash=sourceHash;
                    // Check every protected cell, including cells outside the changed neighborhood.
                    foreach(var cell in map.Cells)if(baseline.IsProtected(cell.Index))
                    {
                        report.protectedCellsChecked++;
                        if(baseline.Centre(cell.Index)!=surface.Centre(cell.Index))throw new Exception("受保护格中心改变。");
                        for(int k=0;k<6;k++)if(baseline.Corner(cell.Index,k)!=surface.Corner(cell.Index,k))throw new Exception("受保护格角点改变。");
                    }
                    var ring=new HashSet<int>(delta.Keys);
                    bool reuse=Environment.GetEnvironmentVariable("SNOWRAIL_RANGE_REUSE_TERRAIN")=="1";
                    if(reuse)
                    {
                        // Explicitly selected prior visual candidate with the same palette. Include
                        // removed elevations as well as new ones when rebuilding its affected blocks.
                        string priorCsv=Path.Combine(Path.GetDirectoryName(Source),"delta.csv");
                        string priorManifest=Path.Combine(Path.GetDirectoryName(Source),"candidate.json");
                        var prior=JsonUtility.FromJson<Binding>(File.ReadAllText(priorManifest));
                        if(prior.revision!=binding.revision||prior.curveHash!=binding.curveHash||prior.stationHash!=binding.stationHash||
                            PcgGenerationFingerprint.HashFile(priorCsv)!=prior.csvSha256)throw new Exception("前一候选不是同源地形。");
                        foreach(var line in File.ReadAllLines(priorCsv).Skip(1))ring.Add(int.Parse(line.Split(',')[0],CultureInfo.InvariantCulture));
                        string expected=Environment.GetEnvironmentVariable("SNOWRAIL_RANGE_BASE_SCENE_HASH");
                        if(string.IsNullOrEmpty(expected)||expected!=sourceHash||
                            Environment.GetEnvironmentVariable("SNOWRAIL_RANGE_PALETTE_HASH")!=PcgGenerationFingerprint.HashFile(AssetDatabase.GetAssetPath(p.slopePalette))||
                            Environment.GetEnvironmentVariable("SNOWRAIL_RANGE_PRESENTATION_HASH")!=PcgGenerationFingerprint.HashFile(presentation))
                            throw new Exception("复用地形需要显式固定前一场景和同一配色配方。");
                    }
                    Debug.Log("山林候选：受保护格核对完成 "+report.protectedCellsChecked);
                    for(int step=0;step<3;step++)foreach(int id in ring.ToArray())foreach(int n in map.Cells[id].Neighbours)ring.Add(n);
                    int size=p.chunkCells,cols=Mathf.CeilToInt(map.Cols/(float)size);
                    var tiles=new HashSet<int>(ring.Select(id=>((id/map.Cols)/size)*cols+(id%map.Cols)/size));
                    Directory.CreateDirectory(Local+"/Terrain");Directory.CreateDirectory(Local+"/Forest");AssetDatabase.Refresh();
                    File.Copy(csv,Local+"/delta.csv");File.Copy(manifest,Local+"/candidate.json");
                    if(PcgGenerationFingerprint.HashFile(Local+"/delta.csv")!=hash)throw new IOException("输入在读取时改变，停止保存候选。");
                    var chunks=Object.FindObjectsOfType<MapStreamChunk>();
                    foreach(var chunk in chunks.Where(c=>c.relativeFile.Contains("/Terrain/")))
                    {
                        // A global palette change must cover every block, including unchanged heights.
                        int tile=int.Parse(chunk.name.Substring("Terrain".Length));if((!p.slopePalette||reuse)&&!tiles.Contains(tile))continue;
                        int col=tile%cols*size,row=tile/cols*size;float floor=map.MinHeight-p.world.settings.terrain.skirtDepth;
                        var near=PcgProtectedTerrainGeometry.Detail(surface,col,row,size,floor,chunk.name);
                        var far=PcgProtectedTerrainOverview.Build(surface,p.sharedSurface,col,row,size,floor,chunk.name+"Overview",out _);
                        var halo=PcgProtectedTerrainGeometry.Detail(surface,Mathf.Max(0,col-2),Mathf.Max(0,row-2),size+4,floor,"halo");
                        var normals=new PcgTerrainNormalField(new[]{halo});Object.DestroyImmediate(halo);
                        foreach(var mesh in new[]{near,far}){PcgTerrainMeshAppearance.Apply(mesh,map,p,normals);normals.Apply(mesh);PcgTerrainMeshAppearance.Compact(mesh);}
                        if(p.slopePalette)report.sharedPaletteVertices+=WinterSlopePaletteReview.CheckSharedColors(near,far);
                        AssetDatabase.CreateAsset(far,Local+"/Terrain/"+far.name+".asset");
                        chunk.relativeFile=Relative+"/Terrain/"+chunk.name+".bytes";
                        chunk.meshBytes=MapMeshWriter.Write(near,Application.streamingAssetsPath+"/WildernessChunks/"+chunk.relativeFile);
                        chunk.overview.GetComponent<MeshFilter>().sharedMesh=far;chunk.localBounds=near.bounds;var bounds=chunk.localBounds;bounds.Encapsulate(far.bounds);bounds.Expand(.002f);chunk.localBounds=bounds;
                        Object.DestroyImmediate(near);report.terrainChunks++;
                        if(report.terrainChunks%10==0)Debug.Log("山林候选：地形块 "+report.terrainChunks);
                    }
                    foreach(var chunk in chunks.Where(c=>c.forestInstances))
                    {
                        int tile=int.Parse(chunk.name.Substring("Forest".Length));if(!tiles.Contains(tile))continue;
                        var data=MapForestFile.Read(Application.streamingAssetsPath+"/WildernessChunks/"+chunk.relativeFile,48L<<20,chunk.forestInstances.revision);
                        var grounded=PcgForestScatter.Ground(map,data.trees,p.vegetation,surface);
                        for(int i=0;i<grounded.Count;i++)
                        {
                            var a=data.trees[i];var b=grounded[i];report.treesReviewed++;
                            if(a.cellId!=b.cellId||a.position.x!=b.position.x||a.position.z!=b.position.z||a.variant!=b.variant||a.palette!=b.palette||a.height!=b.height||a.colorJitter!=b.colorJitter)throw new Exception("候选重落地改变树身份/外观。");
                            float rise=b.position.y-a.position.y;if(Mathf.Abs(rise)>.0001f)report.treesRaised++;report.maximumTreeRaise=Mathf.Max(report.maximumTreeRaise,rise);
                        }
                        var far=PcgForestAngleCards.Build(grounded,chunk.name+"Overview");AssetDatabase.CreateAsset(far,Local+"/Forest/"+far.name+".asset");
                        chunk.relativeFile=Relative+"/Forest/"+chunk.name+".bytes";
                        chunk.meshBytes=MapForestWriter.Write(grounded,chunk.forestInstances.revision,Application.streamingAssetsPath+"/WildernessChunks/"+chunk.relativeFile);
                        chunk.overview.GetComponent<MeshFilter>().sharedMesh=far;var bounds=far.bounds;
                        foreach(var tree in grounded){var b=chunk.forestInstances.Model(tree.palette,tree.variant).bounds;float scale=tree.height/chunk.forestInstances.referenceHeight;bounds.Encapsulate(new Bounds(tree.position+b.center*scale,b.size*scale));}
                        chunk.localBounds=bounds;report.forestChunks++;
                    }
                    var boot=Object.FindObjectOfType<PcgWorldBootstrap>();boot.consumers.SetActive(false);boot.enabled=false;
                    foreach(var camera in Object.FindObjectsOfType<PcgTrainJourneyCamera>())camera.enabled=false;
                    new GameObject("候选预览_生态未更新_不可当作正式行车世界");
                    AssetDatabase.SaveAssets();
                    string target=Local+"/RangeForestPreview.unity";
                    if(!EditorSceneManager.SaveScene(scene,target,true))throw new IOException("山林预览保存失败。");
                    EditorSceneManager.OpenScene(target);PcgSavedWorldScene.Verify(EditorSceneManager.GetActiveScene());
                    if(Object.FindObjectOfType<PcgWorldBootstrap>().enabled)throw new Exception("候选不应启动正式世界。");
                    if(sourceHash!=PcgGenerationFingerprint.HashFile(Source))throw new Exception("原双站场景被修改。");
                    File.WriteAllText(Path.Combine(Output,"result.json"),JsonUtility.ToJson(report,true));
                    Capture();
                    File.WriteAllText(Path.Combine(Output,"saved.txt"),"Candidate saved/reopened with actual terrain and forest files. Original scene unchanged. Preview only; no driving or ecology acceptance.");
                }
                EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        static void Capture()
        {
            var cam=Camera.main;var chunks=Object.FindObjectsOfType<MapStreamChunk>();
            foreach(var view in new[]{("A",new Vector3(1650,20,800)),("B",new Vector3(1690,18,116)),("C",new Vector3(1662,20,478))})
            {
                var boot=Object.FindObjectOfType<PcgWorldBootstrap>();var centre=view.Item2+boot.world.mapSource.RootOffset;
                cam.orthographic=true;cam.orthographicSize=130;var off=new Vector3(90,200,-210);cam.transform.SetPositionAndRotation(centre+off,Quaternion.LookRotation(-off));
                WinterTeamViews.Save(cam,"range-"+view.Item1,1600,1000);
            }
            var world=Object.FindObjectOfType<PcgWorldBootstrap>().world;
            var curve=JsonUtility.FromJson<RailCurveFile>(File.ReadAllText(Application.streamingAssetsPath+"/"+world.curveFile)).curves.Single();
            var points=Enumerable.Range(0,curve.p.Length/3).Select(i=>new Vector3(curve.p[3*i],curve.p[3*i+1]+RailCurveContract.RailTopOffset,curve.p[3*i+2])).ToArray();
            var spline=new TrainRailSpline(points,curve.step,1,0,0,0);
            var cars=Object.FindObjectOfType<PcgTrainJourney>(true).profile.cars;
            foreach(float arc in new[]{2096f,2343f,2516f})
            {
                var at=spline.PositionAt(arc);var forward=(spline.PositionAt(arc+cars.bogieHalf)-spline.PositionAt(arc-cars.bogieHalf)).normalized;
                foreach(int sign in new[]{-1,1})
                {
                    var side=Vector3.Cross(Vector3.up,forward).normalized*sign;var eye=at+side*(cars.width*.5f+.12f)+Vector3.up*(cars.floorClearance+cars.height*.65f);
                    WinterTeamViews.Close(cam,chunks,"window-"+arc+(sign<0?"-left":"-right"),eye,eye+side+forward*.18f-Vector3.up*.035f,64);
                }
            }
        }
        [MenuItem("Snowrail/山系/打开山林候选V02（非行车版）")]
        public static void Open(){OpenVersion("V02");}
        [MenuItem("Snowrail/山系/打开山林候选V03早期快照（非行车版）")]
        public static void OpenV03(){OpenVersion("V03");}
        [MenuItem("Snowrail/山系/打开山林候选V03冻结版（非行车版）")]
        public static void OpenV03Frozen(){OpenVersion("V03Frozen");}
        [MenuItem("Snowrail/山系/打开V03坡面积雪预览（非行车版）")]
        public static void OpenV03Snow(){OpenVersion("V03Snow");}
        [MenuItem("Snowrail/山系/打开V04b坡面积雪预览（非行车版）")]
        public static void OpenV04bSnow(){OpenVersion("V04bSnow");}
        static void OpenVersion(string version){if(!Application.isPlaying&&EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene("Assets/LocalWinterRangeForest"+version+"/RangeForestPreview.unity");}
    }
}

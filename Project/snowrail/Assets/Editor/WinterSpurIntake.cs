using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Globalization;
using UnityEngine;using UnityEditor;using UnityEditor.SceneManagement;using Snowrail.Map.Presentation;using Snowrail.Train;using Object=UnityEngine.Object;
namespace Snowrail.ArtTools {
 public static class WinterSpurIntake {
    [Serializable]sealed class Binding{public string revision,curveHash,stationHash,csvSha256;}
    [Serializable]sealed class Result{public string csvHash,revision,curveHash,stationHash;public int changed,nearbyCells,protectedChecked,protectedDifferences,tiles;public float maxDelta,maxNeighbourHeightDifference,baselineMaxNeighbourHeightDifference;public bool structuralPreflight;}
    const string Scene="Assets/LocalWinterHighlands/G1cSnowJourney.unity";
    static string D=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
    public static void Run(){try{Inspect();EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(D,"failure.txt"),e.ToString());EditorApplication.Exit(1);}}
    static void Inspect(){
        string path=Environment.GetEnvironmentVariable("SNOWRAIL_SPUR_CSV"),meta=Environment.GetEnvironmentVariable("SNOWRAIL_SPUR_MANIFEST");
        if(!File.Exists(path)||!File.Exists(meta))throw new IOException("需要显式指定DS候选CSV和manifest。");
        var binding=JsonUtility.FromJson<Binding>(File.ReadAllText(meta));var digest=PcgGenerationFingerprint.HashFile(path);
        if(binding==null||digest!=binding.csvSha256)throw new Exception("候选字节与manifest不符。");
        
        string sceneHash=PcgGenerationFingerprint.HashFile(Scene);PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(Scene));
        var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterHighlands/Presentation.asset");
        using(var lease=new PcgGenerationAssetLease(p)){
            var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var stations=p.world.LoadStations(map,rail);
            if(binding.revision!=p.world.mapSource.Revision||binding.curveHash!=rail.File.pHash||binding.stationHash!=stations.SourceHash)throw new Exception("候选不是此世界的同源数据。");
            var oldSurface=new MapProtectedSurface(map,p.sharedSurface);var delta=new Dictionary<int,float>();var seen=new HashSet<int>();
            var lines=File.ReadAllLines(path);if(lines.Length<2||lines[0].Trim().TrimStart('﻿')!="cell,delta")throw new Exception("列名应为cell,delta");
            var clear=p.world.settings.clearance;float margin=clear.trackHalfWidth+clear.lowPlantMargin+map.CellW/Mathf.Sqrt(3)+p.sharedSurface.extraProtectionMargin;
            for(int i=1;i<lines.Length;i++){
                var parts=lines[i].Trim().Split(',');if(parts.Length!=2||!int.TryParse(parts[0],out var id)||id<0||id>=map.Cells.Length||!seen.Add(id)||!float.TryParse(parts[1],NumberStyles.Float,CultureInfo.InvariantCulture,out float d)||float.IsNaN(d)||float.IsInfinity(d))throw new Exception("无效候选行 "+i);
                if(d<0)throw new Exception("短山肩候选不可包含未约定的挖方 "+id);if(d==0)continue;var c=map.Cells[id];
                if(oldSurface.IsProtected(id)||c.HasWater||c.IsLake||map.Layout.IsSettlementCell(id)||map.Placement.RailDistance(c.X,c.Z,margin)<margin)throw new Exception("候选修改了保护格 "+id);
                delta.Add(id,d);
            }
            if(delta.Count==0)throw new Exception("候选没有形态改变");
            var ground=new MapProtectedSurface(map,p.sharedSurface,delta);
            var ring=new HashSet<int>(delta.Keys);for(int pass=0;pass<2;pass++)foreach(int i in ring.ToArray())foreach(int n in map.Cells[i].Neighbours)ring.Add(n);
            var report=new Result{csvHash=digest,revision=binding.revision,curveHash=binding.curveHash,stationHash=binding.stationHash,changed=delta.Count,nearbyCells=ring.Count,maxDelta=delta.Values.Max()};
            foreach(int id in ring){
                if(oldSurface.IsProtected(id)){
                    report.protectedChecked++;
                    if(Vector3.Distance(oldSurface.Centre(id),ground.Centre(id))>.00001f)report.protectedDifferences++;
                    for(int k=0;k<6;k++)if(Vector3.Distance(oldSurface.Corner(id,k),ground.Corner(id,k))>.00001f)report.protectedDifferences++;
                }
                foreach(int n in map.Cells[id].Neighbours){
                    report.maxNeighbourHeightDifference=Mathf.Max(report.maxNeighbourHeightDifference,Mathf.Abs(ground.Centre(id).y-ground.Centre(n).y));
                    report.baselineMaxNeighbourHeightDifference=Mathf.Max(report.baselineMaxNeighbourHeightDifference,Mathf.Abs(oldSurface.Centre(id).y-oldSurface.Centre(n).y));
                }
            }
            report.structuralPreflight=report.protectedDifferences==0;
            File.WriteAllText(Path.Combine(D,"surface-preflight.json"),JsonUtility.ToJson(report,true));
            if(!report.structuralPreflight)throw new Exception("新共同地表改变了邻接保护格角点。");
            var tiles=new HashSet<int>();int size=p.chunkCells,cols=Mathf.CeilToInt(map.Cols/(float)size);
            foreach(int id in ring)tiles.Add(((id/map.Cols)/size)*cols+(id%map.Cols)/size);
            report.tiles=tiles.Count;
            var chunks=Object.FindObjectsOfType<MapStreamChunk>();var terrain=chunks.Where(c=>c.relativeFile.Contains("/Terrain/")).ToArray();
            var neutral=new Material(Shader.Find("Universal Render Pipeline/Lit"));neutral.SetColor("_BaseColor",new Color(.72f,.77f,.79f));neutral.SetFloat("_Smoothness",0);
            foreach(var c in terrain)c.overview.sharedMaterial=neutral;
            foreach(var c in chunks.Where(c=>c.forestInstances))c.overview.enabled=false;
            // A geometric-only comparison: both arms hide the same vegetation and use the same material.
            var cr=rail.Curves.Single();var points=Enumerable.Range(0,cr.p.Length/3).Select(i=>new Vector3(cr.p[3*i],cr.p[3*i+1]+rail.RailTopOffset,cr.p[3*i+2])).ToArray();
            var track=new TrainRailSpline(points,Mathf.Max(.2f,cr.step),1,0,0,0);
            var projected=delta.Keys.Select(i=>track.Project(oldSurface.Centre(i)+rail.RootOffset)).ToArray();
            var car=Object.FindObjectOfType<PcgTrainJourney>(true).profile.cars;
            float projectedLo=projected.Min(),projectedHi=projected.Max();
            if(!float.TryParse(Environment.GetEnvironmentVariable("SNOWRAIL_SPUR_ARC_START"),NumberStyles.Float,CultureInfo.InvariantCulture,out float lo)||!float.TryParse(Environment.GetEnvironmentVariable("SNOWRAIL_SPUR_ARC_END"),NumberStyles.Float,CultureInfo.InvariantCulture,out float hi)||lo<0||hi<=lo||hi>track.Length)throw new Exception("必须明确候选所在路线弧段，避免弯道邻线投影选错镜头。");
            float mid=(lo+hi)*.5f;
            using(var csv=new StreamWriter(Path.Combine(D,"cross-sections.csv"))){
                csv.WriteLine("arc,offset,oldY,newY,eyeY,complete");
                foreach(float s in new[]{lo,mid,hi}){
                    var at=track.PositionAt(s);var f=(track.PositionAt(s+car.bogieHalf)-track.PositionAt(s-car.bogieHalf)).normalized;var side=Vector3.Cross(Vector3.up,f).normalized;
                    for(int offset=-160;offset<=160;offset+=2){
                        var pos=at+side*offset-rail.RootOffset;bool a=oldSurface.TrySample(pos.x,pos.z,out float before);bool b=ground.TrySample(pos.x,pos.z,out float after);
                        csv.WriteLine(FormattableString.Invariant($"{s:F3},{offset},{before+rail.RootOffset.y:F5},{after+rail.RootOffset.y:F5},{at.y+car.floorClearance+car.height*.65f:F5},{(a&&b?1:0)}"));
                    }
                }
            }
            
            var meshes=new List<Mesh>();var objects=new List<GameObject>();var cam=Camera.main;cam.nearClipPlane=.04f;cam.farClipPlane=6000;
            foreach(bool revised in new[]{false,true}){
                foreach(var o in objects)Object.DestroyImmediate(o);objects.Clear();
                foreach(var m in meshes)Object.DestroyImmediate(m);meshes.Clear();
                foreach(int tile in tiles){
                    var chunk=terrain.Single(c=>c.name=="Terrain"+tile.ToString("D4"));chunk.overview.enabled=false;
                    var mesh=PcgProtectedTerrainGeometry.Detail(revised?ground:oldSurface,tile%cols*size,tile/cols*size,size,map.MinHeight-p.world.settings.terrain.skirtDepth,"review");var halo=PcgProtectedTerrainGeometry.Detail(revised?ground:oldSurface,Mathf.Max(0,tile%cols*size-2),Mathf.Max(0,tile/cols*size-2),size+4,map.MinHeight-p.world.settings.terrain.skirtDepth,"normal halo");
                    new PcgTerrainNormalField(new[]{halo}).Apply(mesh);Object.DestroyImmediate(halo);meshes.Add(mesh);
                    var go=new GameObject("Unsaved candidate tile");go.transform.SetParent(chunk.transform.parent,false);go.transform.localPosition=chunk.transform.localPosition;go.transform.localRotation=chunk.transform.localRotation;go.transform.localScale=chunk.transform.localScale;go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=neutral;objects.Add(go);
                }
                string prefix=revised?"new":"old";int view=0;
                foreach(float arc in new[]{Mathf.Max(0,lo-30),mid,Mathf.Min(track.Length,hi+30)}){
                    var at=track.PositionAt(arc);var f=(track.PositionAt(arc+car.bogieHalf)-track.PositionAt(arc-car.bogieHalf)).normalized;var side=Vector3.Cross(Vector3.up,f).normalized;
                    foreach(int sign in new[]{-1,1}){
                        var eye=at+side*sign*(car.width*.5f+.12f)+Vector3.up*(car.floorClearance+car.height*.65f);
                        cam.orthographic=false;cam.fieldOfView=64;cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(side*sign+f*.18f-Vector3.up*.035f));
                        WinterTeamViews.Save(cam,prefix+"-"+view+(sign<0?"-left":"-right"),1600,900);
                    }view++;
                }
                var atMid=track.PositionAt(mid);cam.orthographic=true;cam.orthographicSize=Mathf.Max(80,(hi-lo)*.75f);var off=new Vector3(60,180,-160);
                cam.transform.SetPositionAndRotation(atMid+off,Quaternion.LookRotation(-off));WinterTeamViews.Save(cam,prefix+"-oblique",1800,1200);cam.transform.SetPositionAndRotation(atMid+Vector3.up*300,Quaternion.LookRotation(Vector3.down,Vector3.forward));WinterTeamViews.Save(cam,prefix+"-plan",1800,1200);
            }
            File.WriteAllText(Path.Combine(D,"surface-preflight.json"),JsonUtility.ToJson(report,true));
            if(sceneHash!=PcgGenerationFingerprint.HashFile(Scene))throw new Exception("原场景被改写。");
            File.WriteAllText(Path.Combine(D,"view-scope.txt"),FormattableString.Invariant($"Neutral unsaved terrain-only prototype; both arms hide vegetation, no game view acceptance. Explicit candidate route interval {lo:F2}..{hi:F2}; global nearest projections {projectedLo:F2}..{projectedHi:F2} are NOT used for camera selection; views at {Mathf.Max(0,lo-30):F2}, {mid:F2}, {Mathf.Min(track.Length,hi+30):F2}. Exact shared surface; protected neighbour centres/corners checked. Terrain is not published; forests not re-grounded or runtime-integrated. Scene SHA {sceneHash} unchanged."));
            foreach(var o in objects)Object.DestroyImmediate(o);foreach(var m in meshes)Object.DestroyImmediate(m);Object.DestroyImmediate(neutral);
        }
    }
 }
}

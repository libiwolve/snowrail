using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Globalization;
using UnityEngine;using UnityEditor;using UnityEditor.SceneManagement;using Snowrail.Map.Presentation;using Snowrail.Train;using Object=UnityEngine.Object;
namespace Snowrail.ArtTools {
 public static class WinterBroadRangeReview {
    [Serializable]sealed class Binding{public string revision,curveHash,stationHash,csvSha256;}
    [Serializable]sealed class Zone{public string name;public Vector3 centre;public float size;}
    [Serializable]sealed class Views{public float start,end;public float[] arcs;public Zone[] zones;}
    [Serializable]sealed class Result{public string csvHash,revision,curveHash,stationHash;public int changed,nearbyCells,protectedChecked,protectedDifferences,tiles;public float maxDelta,maxNeighbourHeightDifference,baselineMaxNeighbourHeightDifference;public bool structuralPreflight;}
    const string Scene="Assets/LocalWinterHighlands/G1cSnowJourney.unity";
    static string D=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
    public static void Run(){try{Inspect();EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(D,"failure.txt"),e.ToString());EditorApplication.Exit(1);}}
    static void Inspect(){
        string path=Environment.GetEnvironmentVariable("SNOWRAIL_SPUR_CSV"),meta=Environment.GetEnvironmentVariable("SNOWRAIL_SPUR_MANIFEST");
        if(!File.Exists(path)||!File.Exists(meta))throw new IOException("需要显式指定DS候选CSV和manifest。");
        var binding=JsonUtility.FromJson<Binding>(File.ReadAllText(meta));var digest=PcgGenerationFingerprint.HashFile(path);
        if(binding==null||digest!=binding.csvSha256)throw new Exception("候选字节与manifest不符。");
        var viewPath=Environment.GetEnvironmentVariable("SNOWRAIL_RANGE_VIEWS");
        var views=string.IsNullOrEmpty(viewPath)?null:JsonUtility.FromJson<Views>(File.ReadAllText(viewPath));
        if(views!=null&&(views.arcs==null||views.arcs.Length==0||views.zones==null||views.zones.Length==0||views.end<=views.start))throw new Exception("山形取景配置不完整");
        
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
            var cr=rail.Curves.Single();var points=Enumerable.Range(0,cr.p.Length/3).Select(i=>new Vector3(cr.p[3*i],cr.p[3*i+1]+rail.RailTopOffset,cr.p[3*i+2])).ToArray();
            var track=new TrainRailSpline(points,Mathf.Max(.2f,cr.step),1,0,0,0);
            var journey=Object.FindObjectOfType<PcgTrainJourney>(true);var car=journey.profile.cars;
            var camera=Camera.main;var terrainBounds=terrain[0].WorldBounds;foreach(var t in terrain)terrainBounds.Encapsulate(t.WorldBounds);
            if(views==null)CompareFraming(camera,track.PositionAt(1289.8f),journey.profile.viewDirection,journey.profile.farSize,terrainBounds);
            var neutral=new Material(Shader.Find("Universal Render Pipeline/Lit"));neutral.SetColor("_BaseColor",new Color(.72f,.77f,.79f));neutral.SetFloat("_Smoothness",0);
            foreach(var c in terrain)c.overview.sharedMaterial=neutral;
            foreach(var c in chunks.Where(c=>c.forestInstances))c.overview.enabled=false;
            using(var data=new StreamWriter(Path.Combine(D,"horizon.csv"))){
                data.WriteLine("arc,side,ray,oldAngle,newAngle,samples,total");
                for(float s=views==null?600:views.start;s<=(views==null?1980:views.end);s+=8){
                    var at=track.PositionAt(s);var f=(track.PositionAt(s+car.bogieHalf)-track.PositionAt(s-car.bogieHalf)).normalized;var side=Vector3.Cross(Vector3.up,f).normalized;
                    foreach(int sign in new[]{-1,1})foreach(int angle in new[]{-18,0,18}){
                        var eye=at+side*sign*(car.width*.5f+.12f)+Vector3.up*(car.floorClearance+car.height*.65f);var vec=Quaternion.AngleAxis(angle,Vector3.up)*side*sign;
                        float a=-90,b=-90;int valid=0,total=0;
                        for(int dist=24;dist<=280;dist+=4){total++;var pt=eye+vec*dist-rail.RootOffset;
                            if(oldSurface.TrySample(pt.x,pt.z,out float y0)&&ground.TrySample(pt.x,pt.z,out float y1)){
                                a=Mathf.Max(a,Mathf.Rad2Deg*Mathf.Atan2(y0+rail.RootOffset.y-eye.y,dist));b=Mathf.Max(b,Mathf.Rad2Deg*Mathf.Atan2(y1+rail.RootOffset.y-eye.y,dist));valid++;}}
                        data.WriteLine(FormattableString.Invariant($"{s},{sign},{angle},{a:F5},{b:F5},{valid},{total}"));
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
                foreach(float arc in views==null?new[]{690f,760f,850f,906f,975f,1700f,1762f,1820f}:views.arcs){
                    var at=track.PositionAt(arc);var f=(track.PositionAt(arc+car.bogieHalf)-track.PositionAt(arc-car.bogieHalf)).normalized;var side=Vector3.Cross(Vector3.up,f).normalized;
                    foreach(int sign in new[]{-1,1}){
                        var eye=at+side*sign*(car.width*.5f+.12f)+Vector3.up*(car.floorClearance+car.height*.65f);
                        cam.orthographic=false;cam.fieldOfView=64;cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(side*sign+f*.18f-Vector3.up*.035f));
                        WinterTeamViews.Save(cam,prefix+"-"+arc.ToString("F0")+(sign<0?"-left":"-right"),1600,900);
                    }view++;
                }
                var zones=views==null?new[]{("A-B",new Vector3(750,12,358),210f),("C",new Vector3(1365,12,315),126f)}:views.zones.Select(z=>(z.name,z.centre,z.size)).ToArray();
                foreach(var zone in zones){
                    var target=zone.Item2+rail.RootOffset;
                    var off=new Vector3(35,230,-200);cam.orthographic=true;cam.orthographicSize=zone.Item3;
                    cam.transform.SetPositionAndRotation(target+off*2,Quaternion.LookRotation(-off));WinterTeamViews.Save(cam,prefix+"-"+zone.Item1+"-oblique",1600,1050);
                }
            }
            File.WriteAllText(Path.Combine(D,"surface-preflight.json"),JsonUtility.ToJson(report,true));
            if(sceneHash!=PcgGenerationFingerprint.HashFile(Scene))throw new Exception("原场景被改写。");
            File.WriteAllText(Path.Combine(D,"view-scope.txt"),($"Fixed-window and oblique neutral geometry comparison only. No forests, no saved overlay or runtime validation. Scene SHA {sceneHash} unchanged."));
            foreach(var o in objects)Object.DestroyImmediate(o);foreach(var m in meshes)Object.DestroyImmediate(m);Object.DestroyImmediate(neutral);
        }
    }
    static void CompareFraming(Camera cam,Vector3 focus,Vector3 view,float size,Bounds bounds){
        cam.orthographic=true;cam.orthographicSize=size;cam.aspect=16f/9;cam.farClipPlane=6000;
        cam.transform.SetPositionAndRotation(focus+view.normalized*size*2.6f,Quaternion.LookRotation(-view));
        var start=cam.transform.position;
        WinterTeamViews.Save(cam,"frame-baseline",1600,900);
        float minX=float.PositiveInfinity,maxX=float.NegativeInfinity,minZ=minX,maxZ=maxX;
        foreach(float u in new[]{0f,1f})foreach(float v in new[]{0f,1f})foreach(float h in new[]{bounds.min.y,bounds.max.y}){
            var ray=cam.ViewportPointToRay(new Vector3(u,v,0));var pt=ray.origin+ray.direction*((h-ray.origin.y)/ray.direction.y);
            minX=Mathf.Min(minX,pt.x);maxX=Mathf.Max(maxX,pt.x);minZ=Mathf.Min(minZ,pt.z);maxZ=Mathf.Max(maxZ,pt.z);
        }
        float pad=3,xlo=bounds.min.x+pad-minX,xhi=bounds.max.x-pad-maxX,zlo=bounds.min.z+pad-minZ,zhi=bounds.max.z-pad-maxZ;
        if(xlo>xhi||zlo>zhi)throw new Exception("完整画幅大于世界");
        var shift=new Vector3(Mathf.Clamp(0,xlo,xhi),0,Mathf.Clamp(0,zlo,zhi));cam.transform.position=start+shift;
        var uv=cam.WorldToViewportPoint(focus);if(uv.z<=0||uv.x<0||uv.x>1||uv.y<0||uv.y>1)throw new Exception("构图丢失列车位置");
        WinterTeamViews.Save(cam,"frame-inset",1600,900);
        File.WriteAllText(Path.Combine(D,"framing.txt"),FormattableString.Invariant($"Arc 1289.8; map half-height {size:F3}; world shift {shift.x:F3},{shift.z:F3}; focus viewport {uv.x:F4},{uv.y:F4}; unchanged scale and orientation. Camera comparison in saved baseline, not a running train. Full terrain bounds {bounds}."));
    }
 }
}

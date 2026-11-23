using System;using System.IO;using System.Linq;using UnityEngine;using UnityEditor;using UnityEditor.SceneManagement;using Snowrail.Map.Presentation;using Snowrail.Train;using Object=UnityEngine.Object;
namespace Snowrail.ArtTools{
 public static class WinterBridgeValleyEntry{
    const string Scene="Assets/LocalWinterHighlands/G1cSnowJourney.unity";
    static string D=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
    static string F(float v)=>v.ToString("F5",System.Globalization.CultureInfo.InvariantCulture);
    public static void Run(){try{Survey();EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(D,"failure.txt"),e.ToString());EditorApplication.Exit(1);}}
    static void Survey(){
        string hash=PcgGenerationFingerprint.HashFile(Scene);PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(Scene));
        var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterHighlands/Presentation.asset");
        using(var hold=new PcgGenerationAssetLease(p)){
            var m=p.world.LoadMapData();var rail=p.world.LoadFinalRail(m);var stations=p.world.LoadStations(m,rail);
            var surface=new MapProtectedSurface(m,p.sharedSurface);var spans=PcgBridgeInput.Read(p.world,rail,out var sourceHash);
            var matches=spans.crossings.Select((v,i)=>(v,i)).Where(x=>x.v.sStart<=355&&x.v.sEnd>=355).ToArray();
            if(matches.Length!=1||matches[0].v.kind!="bridge")throw new Exception("弧长355不对应单座已发布桥梁。");
            var j=Object.FindObjectOfType<PcgTrainJourney>(true);var car=j.profile.cars;var c=rail.Curves.Single();
            var pts=Enumerable.Range(0,c.p.Length/3).Select(i=>new Vector3(c.p[3*i],c.p[3*i+1]+rail.RailTopOffset,c.p[3*i+2])).ToArray();
            var track=new TrainRailSpline(pts,Mathf.Max(.2f,c.step),1,0,0,0);
            var root=rail.RootOffset;var chunks=Object.FindObjectsOfType<MapStreamChunk>();
            var bridge=chunks.Single(x=>x.relativeFile.EndsWith("/Crossing"+matches[0].i.ToString("D2")+".bytes"));
            int below=0,samples=0,water=0;float minGap=float.PositiveInfinity,maxGap=float.NegativeInfinity;
            using(var csv=new StreamWriter(Path.Combine(D,"centreline.csv"))){
                csv.WriteLine("arc,x,railTopY,z,surfaceY,railMinusSurface,hasWater,isLake,surfaceProtected");
                for(float s=320;s<=402;s+=.5f){
                    var at=track.PositionAt(s);var local=at-root;var cell=PcgWorldTerrainGeometry.SampleCell(m,local.x,local.z);
                    if(!surface.TrySample(local.x,local.z,out var h))throw new Exception("桥入口中心线表面未采到");
                    float gap=at.y-(h+root.y);samples++;if(gap>=0)below++;if(cell.HasWater)water++;
                    minGap=Mathf.Min(minGap,gap);maxGap=Mathf.Max(maxGap,gap);
                    csv.WriteLine(string.Join(",",new[]{F(s),F(at.x),F(at.y),F(at.z),F(h+root.y),F(gap),cell.HasWater?"1":"0",cell.IsLake?"1":"0",surface.IsProtected(cell.Index)?"1":"0"}));
                }
            }
            using(var csv=new StreamWriter(Path.Combine(D,"cross-sections.csv"))){
                csv.WriteLine("arc,sideDistance,worldX,worldZ,surfaceY,railY,complete");
                foreach(float s in new[]{328f,355f,382f,442.35f}){
                    track.Sample(s,out var at,out var f);var side=Vector3.Cross(Vector3.up,f).normalized;
                    for(int d=-120;d<=120;d+=2){var pos=at+side*d;bool ok=surface.TrySample(pos.x-root.x,pos.z-root.z,out float h);
                        csv.WriteLine(string.Join(",",new[]{F(s),d.ToString(),F(pos.x),F(pos.z),ok?F(h+root.y):"",F(at.y),ok?"1":"0"}));}
                }
            }
            var cam=Camera.main;
            foreach(float s in new[]{328f,355f,382f}){
                var at=track.PositionAt(s);var forward=(track.PositionAt(s+car.bogieHalf)-track.PositionAt(s-car.bogieHalf)).normalized;
                var right=Vector3.Cross(Vector3.up,forward).normalized;
                foreach(int sign in new[]{-1,1}){
                    var side=right*sign;var eye=at+side*(car.width*.5f+.12f)+Vector3.up*(car.floorClearance+car.height*.65f);
                    WinterTeamViews.Close(cam,chunks,s.ToString("F0")+(sign<0?"-left":"-right"),eye,eye+side+forward*.18f-Vector3.up*.035f,64);
                }
                var eyeFront=at+forward*(car.length*.5f)+Vector3.up*(car.floorClearance+car.height*.65f);
                WinterTeamViews.Close(cam,chunks,s.ToString("F0")+"-forward",eyeFront,eyeFront+forward-Vector3.up*.03f,68);
            }
            var b=track.PositionAt(355);var fw=(track.PositionAt(356)-track.PositionAt(354)).normalized;
            var sideb=Vector3.Cross(Vector3.up,fw).normalized;
            WinterTeamViews.Close(cam,chunks,"bridge-oblique",b+sideb*14-fw*11+Vector3.up*9,b,57);
            cam.orthographic=true;cam.orthographicSize=70;cam.transform.SetPositionAndRotation(b+Vector3.up*250,Quaternion.LookRotation(Vector3.down,Vector3.forward));WinterTeamViews.Save(cam,"plan",1800,1200);
            if(hash!=PcgGenerationFingerprint.HashFile(Scene))throw new Exception("原场景被更改");
            File.WriteAllText(Path.Combine(D,"verified.txt"),FormattableString.Invariant($"Published {matches[0].v.kind} interval {matches[0].v.sStart:F3}..{matches[0].v.sEnd:F3}; chunk {bridge.relativeFile}; publication SHA {sourceHash}; terrain {p.world.mapSource.Revision}; rail {rail.File.pHash}; station {stations.SourceHash}. Samples {samples}, rail >= shared surface {below}, HasWater {water}, gap range {minGap:F5}..{maxGap:F5}. Height field and exact generated bridge inspected; does not certify tunnel navigation or underground space. Saved scene SHA {hash} unchanged. Fixed model-derived window/forward poses, not actual driving."));
        }
    }
 }
}

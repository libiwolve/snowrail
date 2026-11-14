using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;
using Snowrail.Train;

namespace Snowrail.ArtTools
{
    // Compare terrain under the actual shipped spans, including their banks.
    // A preserved contact means unchanged relative fit, not a new structural approval.
    public static class PcgRiverCrossingContact
    {
        [Serializable] sealed class Payload{public string file,sha256;}
        [Serializable] sealed class Manifest{public bool published;public string pHash,terrainRevision,stationHash,sourceHash;public Payload[] payloads;}
        [Serializable] sealed class Span{public string kind;public float start,end,maxContactChange,maxApronChange;public int vertices,contactPoints,changedContacts,apronPoints,changedApron,offMapApron;}
        [Serializable] sealed class Report{public string curveHash,engineeringInput,candidateProfile;public Span[] spans;}
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("P1_RIVER_CONTACT");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent audit only");
                var presentation=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                var profile=AssetDatabase.LoadAssetAtPath<PcgTerrainSurfaceProfile>("Assets/LocalSandboxCache/RiverForestReview/RiverWithShoreOverview.asset");
                if(!profile||profile.world!=presentation.world||!profile.continuousRivers||!profile.preserveRiverOverview)throw new Exception("Unbound candidate");
                var world=presentation.world;var map=world.LoadMapData();var rail=world.LoadFinalRail(map);var stations=world.LoadStations(map,rail);
                var decl=PcgBridgeInput.Read(world,rail,out var sourceHash);
                var manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText("Assets/LocalP1World/RailEngineering/manifest.json"));
                if(!manifest.published||manifest.pHash!=rail.File.pHash||manifest.sourceHash!=sourceHash||manifest.terrainRevision!=world.mapSource.Revision||manifest.stationHash!=stations.SourceHash)throw new Exception("Engineering manifest mismatch");
                var curve=rail.Curves.Single();var points=new Vector3[curve.p.Length/3];
                for(int i=0;i<points.Length;i++)points[i]=new Vector3(curve.p[i*3],curve.p[i*3+1],curve.p[i*3+2])-rail.RootOffset;
                var spline=new TrainRailSpline(points,curve.step,1,0,0,0);
                var original=new MapProtectedSurface(map,presentation.sharedSurface);var candidate=new MapProtectedSurface(map,profile);
                var report=new Report{curveHash=rail.File.pHash,engineeringInput=sourceHash,candidateProfile=AssetDatabase.GetAssetPath(profile),spans=new Span[decl.crossings.Length]};
                for(int i=0;i<report.spans.Length;i++){
                    var d=decl.crossings[i];var s=report.spans[i]=new Span{kind=d.kind,start=d.sStart,end=d.sEnd};
                    string rel="P1Engineering/Crossing"+i.ToString("D2")+".bytes",path=Path.Combine(Application.streamingAssetsPath,"WildernessChunks",rel);
                    if(MapNativeMeshBaker.HashFile(path)!=manifest.payloads.Single(p=>p.file==rel).sha256)throw new Exception("Engineering mesh changed");
                    var mesh=MapMeshFile.Read(path);s.vertices=mesh.vertices.Length;
                    foreach(var v in mesh.vertices)Sample(v,true);
                    // Sample inside faces as well as the pier/deck vertices to catch
                    // movement in the area between the corners of a broad support.
                    for(int j=0;j<mesh.triangles.Length;j+=3)Sample((mesh.vertices[mesh.triangles[j]]+mesh.vertices[mesh.triangles[j+1]]+mesh.vertices[mesh.triangles[j+2]])/3f,true);
                    foreach(float edge in new[]{s.start,s.end})
                        for(int along=-8;along<=8;along++)for(int across=-10;across<=10;across++){
                            float arc=spline.Clamp(edge+along*.5f);Sample(spline.PositionAt(arc)+PcgBridgeGeometry.Side(spline,arc)*(across*.5f),false);
                        }
                    void Sample(Vector3 v,bool contact){
                        bool was=original.TrySample(v.x,v.z,out float old),now=candidate.TrySample(v.x,v.z,out float next);
                        if(!was||!now)
                        {
                            var nearest=PcgWorldTerrainGeometry.SampleCell(map,v.x,v.z);
                            bool InHex(int id){
                                var cell=map.Cells[id];float dx=Mathf.Abs(cell.X-v.x),dz=Mathf.Abs(cell.Z-v.z);
                                return dx<=map.CellW*.5f+.0002f&&dz<=(map.CellW-dx)/Mathf.Sqrt(3)+.0002f;
                            }
                            if(contact||was!=now||InHex(nearest.Index)||nearest.Neighbours.Any(InHex))throw new Exception("Missing in-domain or mesh-footprint sample "+v);
                            s.offMapApron++;return;
                        }
                        float delta=Mathf.Abs(old-next);
                        if(contact){s.contactPoints++;s.maxContactChange=Mathf.Max(s.maxContactChange,delta);if(delta>.0002f)s.changedContacts++;}
                        else{s.apronPoints++;s.maxApronChange=Mathf.Max(s.maxApronChange,delta);if(delta>.0002f)s.changedApron++;}
                    }
                }
                File.WriteAllText(Path.Combine(output,"contacts.json"),JsonUtility.ToJson(report,true));EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}

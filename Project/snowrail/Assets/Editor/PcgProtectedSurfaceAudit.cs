using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgProtectedSurfaceAudit
    {
        const string ProfilePath="Assets/Settings/ArtGuides/P1ProtectedSurface.asset";
        [Serializable] sealed class Area {public string name;public int samples;public float maxDelta;}
        [Serializable] sealed class Report
        {
            public string scope,revision,curveHash;public int protectedCells,appearances,zones,meshChunks,topFaces,stepFaces,rays,seamRays;
            public float maxRayError,maxWildernessChange;public Area[] preserved;
        }
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("P1_PROTECTED_SURFACE_AUDIT");
            try
            {
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||string.IsNullOrEmpty(output))throw new Exception("Independent project and output required");
                Directory.CreateDirectory(output);
                var world=AssetDatabase.LoadAssetAtPath<PcgWorldRecipe>(PcgWorldTowns.WorldPath);
                if(!world||world.settings.siteAppearances==null||world.settings.siteAppearances.Length==0)
                    throw new Exception("Actual persisted town footprint recipe required, no base-world fallback.");
                var profile=AssetDatabase.LoadAssetAtPath<PcgTerrainSurfaceProfile>(ProfilePath);
                if(!profile)
                {
                    profile=ScriptableObject.CreateInstance<PcgTerrainSurfaceProfile>();profile.world=world;
                    AssetDatabase.CreateAsset(profile,ProfilePath);AssetDatabase.SaveAssets();
                }
                profile.Validate();if(profile.world!=world)throw new Exception("Audit profile must consume the persisted town world.");
                var map=world.LoadMapData();var rail=world.LoadFinalRail(map);world.LoadStations(map,rail);
                var surface=new MapProtectedSurface(map,profile);
                var report=new Report{scope="Candidate protected hex-fan surface consuming persisted town appearance bounds and verified final rail. Local meshes only; no production profile switch, scene save, full world regeneration, LOD or journey acceptance.",
                    revision=world.mapSource.Revision,curveHash=rail.File.pHash,protectedCells=surface.ProtectedCount,appearances=map.Layout.Appearances.Count()};
                var railArea=new Area{name="railVerticesAndMids"};var towns=new Area{name="actualAppearanceZoneInteriorGrid"};
                var shores=new Area{name="waterDryNeighbourQuarterPoints"};var centres=new Area{name="allCellCentres"};
                report.preserved=new[]{railArea,towns,shores,centres};
                var patches=new List<int>();
                foreach(var curve in rail.Curves)for(int i=0;i<curve.p.Length/3;i++)
                {
                    var p=new Vector3(curve.p[i*3],curve.p[i*3+1],curve.p[i*3+2])-rail.RootOffset;Check(railArea,p.x,p.z);
                    if(i>0){var q=new Vector3(curve.p[(i-1)*3],curve.p[(i-1)*3+1],curve.p[(i-1)*3+2])-rail.RootOffset;Check(railArea,(p.x+q.x)*.5f,(p.z+q.z)*.5f);}
                    if(i==curve.p.Length/6)patches.Add(PcgWorldTerrainGeometry.SampleCell(map,p.x,p.z).Index);
                }
                foreach(var site in map.Layout.Appearances)
                {
                    patches.Add(site.centerCell);
                    foreach(var zone in site.zones)
                    {
                        report.zones++;var b=zone.bounds;
                        int nx=Mathf.Max(1,Mathf.CeilToInt(b.size.x/.5f)),nz=Mathf.Max(1,Mathf.CeilToInt(b.size.z/.5f));
                        for(int z=0;z<=nz;z++)for(int x=0;x<=nx;x++)Check(towns,Mathf.Lerp(b.min.x,b.max.x,x/(float)nx),Mathf.Lerp(b.min.z,b.max.z,z/(float)nz));
                    }
                }
                int wetEdge=-1,wilderness=-1;float change=0;
                foreach(var cell in map.Cells)
                {
                    Check(centres,cell.X,cell.Z);
                    if(cell.HasWater)foreach(int n in cell.Neighbours)
                    {
                        var other=map.Cells[n];if(other.HasWater)continue;
                        foreach(float t in new[]{.25f,.5f,.75f})Check(shores,Mathf.Lerp(cell.X,other.X,t),Mathf.Lerp(cell.Z,other.Z,t));
                        if(wetEdge<0&&Mathf.Abs(MapContinuousSurface.Elevation(cell)-MapContinuousSurface.Elevation(other))>.5f)wetEdge=cell.Index;
                    }
                    else if(!surface.IsProtected(cell.Index))
                    {
                        float d=Mathf.Abs(surface.Corner(cell.Index,0).y-MapContinuousSurface.Elevation(cell));
                        if(d>change){change=d;wilderness=cell.Index;}
                    }
                }
                report.maxWildernessChange=change;
                if(wetEdge>=0)patches.Add(wetEdge);if(wilderness>=0)patches.Add(wilderness);
                if(change<.01f)throw new Exception("Candidate did not change wilderness slopes.");
                if(surface.TrySample(-100,-100,out _)||surface.TrySample(float.NaN,1,out _))throw new Exception("Outside query clamped.");
                foreach(int id in patches.Distinct())CheckPatch(id);
                File.WriteAllText(Path.Combine(output,"report.json"),JsonUtility.ToJson(report,true));
                File.WriteAllText(Path.Combine(output,"verified.txt"),$"PASS: {report.appearances} actual town appearances/{report.zones} zones; {surface.ProtectedCount} protected cells; {report.rays} collider/query checks incl {report.seamRays} chunk seams, max error {report.maxRayError:R}m. Production LOD/presentation integration and driving remain unverified.\n");
                AssetDatabase.ImportAsset(ProfilePath,ImportAssetOptions.ForceUpdate);
                var reopened=AssetDatabase.LoadAssetAtPath<PcgTerrainSurfaceProfile>(ProfilePath);
                if(!reopened||reopened.world!=world)throw new Exception("Saved profile lost world reference.");
                EditorApplication.Exit(0);

                void Check(Area area,float x,float z)
                {
                    float old=PcgWorldTerrainGeometry.Surface(PcgWorldTerrainGeometry.SampleCell(map,x,z));
                    if(!surface.TrySample(x,z,out float h))throw new Exception(area.name+" missing surface at "+x+","+z);
                    float delta=Mathf.Abs(h-old);area.samples++;area.maxDelta=Mathf.Max(area.maxDelta,delta);
                    if(delta>.0002f)throw new Exception(area.name+" changed by "+delta+" at "+x+","+z);
                }
                void CheckPatch(int seed)
                {
                    int col=Mathf.Clamp(seed%map.Cols/32*32,0,map.Cols-64),row=Mathf.Clamp(seed/map.Cols/32*32,0,map.Rows-32);
                    var meshes=new Mesh[2];var gos=new GameObject[2];var colliders=new MeshCollider[2];
                    try
                    {
                        for(int m=0;m<2;m++)
                        {
                            meshes[m]=PcgProtectedTerrainGeometry.Detail(surface,col+32*m,row,32,map.MinHeight-5,"Protected surface audit");
                            gos[m]=new GameObject("Unsaved protected surface");colliders[m]=gos[m].AddComponent<MeshCollider>();colliders[m].sharedMesh=meshes[m];report.meshChunks++;
                        }
                        Physics.SyncTransforms();
                        foreach(var mesh in meshes)
                        {
                            var vertices=mesh.vertices;var indices=mesh.triangles;
                            for(int i=0;i<indices.Length;i+=3)
                            {
                                var a=vertices[indices[i]];var b=vertices[indices[i+1]];var c=vertices[indices[i+2]];
                                float up=Vector3.Cross(b-a,c-a).y;
                                if(Mathf.Abs(up)<1e-7f){report.stepFaces++;continue;}
                                if(up<0)throw new Exception("Downward top face");report.topFaces++;
                                if(i%39==0){var p=a*.23f+b*.31f+c*.46f;RayCheck(p.x,p.z,false);}
                            }
                        }
                        for(int r=row+1;r<row+31;r++)
                        {
                            int aId=r*map.Cols+col+31;
                            for(int k=0;k<6;k++)
                            {
                                int bId=surface.NeighbourAcross(aId,k);if(bId<0||bId%map.Cols!=col+32)continue;
                                var a=surface.Corner(aId,k);var b=surface.Corner(aId,(k+1)%6);
                                var oppositeA=surface.Corner(bId,(k+4)%6);var oppositeB=surface.Corner(bId,(k+3)%6);
                                if(a.x!=oppositeA.x||a.z!=oppositeA.z||b.x!=oppositeB.x||b.z!=oppositeB.z)throw new Exception("Chunk boundary XZ mismatch");
                                if(!surface.IsProtected(aId)&&!surface.IsProtected(bId)&&(a.y!=oppositeA.y||b.y!=oppositeB.y))throw new Exception("Wilderness corner mismatch");
                                var midpoint=(a+b)*.5f;
                                foreach(int side in new[]{aId,bId})
                                {
                                    var p=Vector3.Lerp(midpoint,surface.Centre(side),.03f);RayCheck(p.x,p.z,true);
                                }
                            }
                        }
                        void RayCheck(float x,float z,bool seam)
                        {
                            if(!surface.TrySample(x,z,out float h))throw new Exception("Ray query missing");
                            float actual=float.NegativeInfinity;
                            foreach(var collider in colliders)if(collider.Raycast(new Ray(new Vector3(x,map.MaxHeight+100,z),Vector3.down),out var hit,10000))actual=Mathf.Max(actual,hit.point.y);
                            if(float.IsNegativeInfinity(actual))throw new Exception("Mesh hole");
                            float delta=Mathf.Abs(actual-h);report.maxRayError=Mathf.Max(report.maxRayError,delta);
                            if(delta>.002f)throw new Exception("Query/collider mismatch "+delta);
                            report.rays++;if(seam)report.seamRays++;
                        }
                    }
                    finally{foreach(var go in gos)if(go)Object.DestroyImmediate(go);foreach(var mesh in meshes)if(mesh)Object.DestroyImmediate(mesh);}
                }
            }
            catch(Exception e){Debug.LogException(e);if(output!=null)File.WriteAllText(Path.Combine(output,"verified.txt"),"FAIL\n"+e);EditorApplication.Exit(1);}
        }
    }
}

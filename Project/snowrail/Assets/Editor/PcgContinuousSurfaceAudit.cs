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
    public static class PcgContinuousSurfaceAudit
    {
        [Serializable] sealed class Area
        {
            public string name;public int samples,changed,missing;public float minDelta,maxDelta,maxAbs;
            public Vector3 worst;
            public void Add(float x,float z,float before,bool found,float after)
            {
                samples++;if(!found){missing++;return;}float d=after-before;
                minDelta=Mathf.Min(minDelta,d);maxDelta=Mathf.Max(maxDelta,d);
                if(Mathf.Abs(d)>.0001f)changed++;
                if(Mathf.Abs(d)>maxAbs){maxAbs=Mathf.Abs(d);worst=new Vector3(x,after,z);}
            }
        }
        [Serializable] sealed class Report
        {
            public string scope,revision,curveHash;public Area[] areas;
            public int sourceCells,triangleChecks,rayChecks,seamRayChecks;public float maxRayError,maxCentreError;
        }
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("P1_CONTINUOUS_AUDIT");
            try
            {
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||string.IsNullOrEmpty(output))throw new Exception("Independent project and output required");
                Directory.CreateDirectory(output);
                var profile=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
                var map=profile.world.LoadMapData();var rail=profile.world.LoadFinalRail(map);var surface=new MapContinuousSurface(map);
                var report=new Report{scope="Actual prepared frozen world, continuous centre-triangle candidate versus current stepped Surface. Read/prepare only; no persistent mesh generation, scene save, publication or train run. Compatibility deltas are not accepted as safe.",
                    revision=profile.world.mapSource.Revision,curveHash=rail.File.pHash,sourceCells=map.Cells.Length};
                var railArea=new Area{name="actualRailVerticesAndMidpoints"};
                foreach(var curve in rail.Curves)for(int i=0;i<curve.p.Length/3;i++)
                {
                    var p=new Vector3(curve.p[i*3],curve.p[i*3+1],curve.p[i*3+2])-rail.RootOffset;Check(railArea,p.x,p.z);
                    if(i>0){var previous=new Vector3(curve.p[(i-1)*3],curve.p[(i-1)*3+1],curve.p[(i-1)*3+2])-rail.RootOffset;var midpoint=(p+previous)*.5f;Check(railArea,midpoint.x,midpoint.z);}
                }
                var towns=new Area{name="settlementInteriorOffsets"};
                float radius=map.CellW/Mathf.Sqrt(3);
                foreach(var cell in map.Cells)if(map.Layout.IsSettlementCell(cell.Index))
                {
                    Check(towns,cell.X,cell.Z);
                    for(int k=0;k<6;k++){float angle=k*Mathf.PI/3;Check(towns,cell.X+Mathf.Cos(angle)*radius*.45f,cell.Z+Mathf.Sin(angle)*radius*.45f);}
                }
                var shores=new Area{name="lakeToDryLandQuarterPoints"};
                foreach(var cell in map.Cells)if(cell.IsLake)foreach(int id in cell.Neighbours)
                {
                    var neighbour=map.Cells[id];if(neighbour.HasWater)continue;
                    foreach(float t in new[]{.25f,.5f,.75f})Check(shores,Mathf.Lerp(cell.X,neighbour.X,t),Mathf.Lerp(cell.Z,neighbour.Z,t));
                }
                var centres=new Area{name="allAuthoritativeCentres"};
                foreach(var cell in map.Cells)
                {
                    bool found=surface.TrySample(cell.X,cell.Z,out float h);centres.Add(cell.X,cell.Z,MapContinuousSurface.Elevation(cell),found,h);
                }
                report.areas=new[]{railArea,towns,shores,centres};report.maxCentreError=centres.maxAbs;
                if(centres.missing!=0||centres.maxAbs>.0001f)throw new Exception("Candidate changed authoritative centre heights.");
                if(surface.TrySample(-100,-100,out _)||surface.TrySample(float.NaN,2,out _))throw new Exception("Out-of-world query was silently clamped.");
                foreach(var area in new[]{railArea,towns,shores})
                {
                    var cell=PcgWorldTerrainGeometry.SampleCell(map,area.worst.x,area.worst.z);
                    int col=Mathf.Clamp(cell.Index%map.Cols/32*32,0,map.Cols-64),row=Mathf.Clamp(cell.Index/map.Cols/32*32,0,map.Rows-32);
                    var meshes=new[]{PcgConnectedTerrainGeometry.Detail(map,col,row,32,"Candidate A"),PcgConnectedTerrainGeometry.Detail(map,col+32,row,32,"Candidate B")};
                    var objects=new GameObject[2];var colliders=new MeshCollider[2];
                    try
                    {
                        for(int m=0;m<2;m++){objects[m]=new GameObject("Unsaved continuous audit");colliders[m]=objects[m].AddComponent<MeshCollider>();colliders[m].sharedMesh=meshes[m];}
                        Physics.SyncTransforms();
                        for(int m=0;m<2;m++)
                        {
                            var points=meshes[m].vertices;var indices=meshes[m].triangles;
                            for(int i=0;i<indices.Length;i+=3)
                            {
                                var a=points[indices[i]];var b=points[indices[i+1]];var c=points[indices[i+2]];
                                if(Vector3.Cross(b-a,c-a).y<=0)throw new Exception("Non-upward candidate face");report.triangleChecks++;
                                if(i%21!=0)continue;
                                var p=a*.23f+b*.31f+c*.46f;VerifyRay(p.x,p.z,false);
                            }
                        }
                        // Query through the adjoining ownership boundary. Both colliders participate.
                        for(int r=row+1;r<Mathf.Min(row+31,map.Rows-1);r++)for(int k=0;k<4;k++)
                        {
                            float z=map.Cells[r*map.Cols].Z+k*.3f;
                            float x=(col+32+(r&1)*.5f)*map.CellW;VerifyRay(x,z,true);
                        }
                        void VerifyRay(float x,float z,bool seam)
                        {
                            if(!surface.TrySample(x,z,out float h))throw new Exception("Interior query has no face");
                            var ray=new Ray(new Vector3(x,map.MaxHeight+100,z),Vector3.down);float actual=float.NegativeInfinity;
                            foreach(var collider in colliders)if(collider.Raycast(ray,out var hit,10000))actual=Mathf.Max(actual,hit.point.y);
                            if(float.IsNegativeInfinity(actual))throw new Exception("Candidate mesh seam/hole at "+x+","+z);
                            float delta=Mathf.Abs(actual-h);report.maxRayError=Mathf.Max(report.maxRayError,delta);
                            if(delta>.002f)throw new Exception("Renderer/query height disagreement: "+delta);
                            report.rayChecks++;if(seam)report.seamRayChecks++;
                        }
                    }
                    finally{foreach(var go in objects)if(go)Object.DestroyImmediate(go);foreach(var mesh in meshes)Object.DestroyImmediate(mesh);}
                }
                File.WriteAllText(Path.Combine(output,"report.json"),JsonUtility.ToJson(report,true));
                File.WriteAllText(Path.Combine(output,"verified.txt"),$"PASS: {centres.samples} centre heights preserved; {report.triangleChecks} upward faces; {report.rayChecks} physics-ray/query matches including {report.seamRayChecks} adjoining-chunk samples; max error {report.maxRayError:R}m. Compatibility deltas in report are NOT accepted as production safe.\n");
                EditorApplication.Exit(0);
                void Check(Area area,float x,float z){float before=PcgWorldTerrainGeometry.Surface(PcgWorldTerrainGeometry.SampleCell(map,x,z));bool found=surface.TrySample(x,z,out float after);area.Add(x,z,before,found,after);}
            }
            catch(Exception e){Debug.LogException(e);if(output!=null)File.WriteAllText(Path.Combine(output,"verified.txt"),"FAIL\n"+e);EditorApplication.Exit(1);}
        }
    }
}

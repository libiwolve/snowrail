using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Measures published rail against actual saved terrain triangles, including hex tops and water.</summary>
    public static class PcgTerrainRailClearanceValidation
    {
        public static void Run()
        {
            const string output="Library/P1TerrainRailClearance";Directory.CreateDirectory(output);
            try
            {
                if(!Application.isBatchMode)throw new InvalidOperationException("Use independent validation project.");
                EditorSceneManager.OpenScene(PcgWorldTerrainReview.ScenePath);
                var profile=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
                var map=profile.world.LoadMapData();var source=profile.world.LoadFinalRail(map);var curve=source.Curves[0];
                var points=new Vector3[curve.p.Length/3];var arcs=new float[points.Length];
                for(int i=0;i<points.Length;i++){points[i]=new Vector3(curve.p[i*3],curve.p[i*3+1],curve.p[i*3+2]);if(i>0)arcs[i]=arcs[i-1]+Vector3.Distance(points[i],points[i-1]);}
                var probes=new Vector3[points.Length*2];var heights=Enumerable.Repeat(float.NegativeInfinity,probes.Length).ToArray();
                for(int i=0;i<points.Length;i++)
                {
                    var direction=points[Math.Min(i+1,points.Length-1)]-points[Math.Max(0,i-1)];direction.y=0;
                    var side=Vector3.Cross(Vector3.up,direction.normalized)*profile.railSurface.train.gauge*.5f;
                    probes[2*i]=points[i]+side+Vector3.up*source.RailTopOffset;probes[2*i+1]=points[i]-side+Vector3.up*source.RailTopOffset;
                }
                int chunks=0;
                foreach(var chunk in Object.FindObjectOfType<MapStreamController>().chunks)
                {
                    var bounds=chunk.WorldBounds;
                    var indices=Enumerable.Range(0,probes.Length).Where(i=>probes[i].x>=bounds.min.x-.001f && probes[i].x<=bounds.max.x+.001f && probes[i].z>=bounds.min.z-.001f && probes[i].z<=bounds.max.z+.001f).ToArray();
                    if(indices.Length==0)continue;
                    var data=MapMeshFile.Read(Path.Combine(Application.streamingAssetsPath,"WildernessChunks",chunk.relativeFile));
                    Mesh mesh=null;var holder=new GameObject("Actual terrain clearance collider");
                    try
                    {
                        using(var upload=new MapMeshUpload(data,"Actual saved terrain")){while(!upload.Step()){}mesh=upload.Take();}
                        holder.transform.SetPositionAndRotation(chunk.transform.position,chunk.transform.rotation);holder.transform.localScale=chunk.transform.lossyScale;
                        var collider=holder.AddComponent<MeshCollider>();collider.sharedMesh=mesh;Physics.SyncTransforms();
                        foreach(int i in indices)
                        {
                            var p=probes[i];var ray=new Ray(new Vector3(p.x,bounds.max.y+100,p.z),Vector3.down);
                            if(collider.Raycast(ray,out var hit,1000))heights[i]=Mathf.Max(heights[i],hit.point.y);
                        }
                        chunks++;
                    }
                    finally{Object.DestroyImmediate(holder);if(mesh)Object.DestroyImmediate(mesh);}
                }
                int missing=0,buried=0;float worst=0;int worstIndex=0;
                using(var writer=new StreamWriter(output+"/samples.csv"))
                {
                    writer.WriteLine("point,s,side,x,z,railTopY,terrainY,terrainAboveRail");
                    for(int i=0;i<probes.Length;i++)
                    {
                        if(float.IsNegativeInfinity(heights[i]))missing++;
                        float delta=heights[i]-probes[i].y;if(delta>.01f)buried++;if(delta>worst){worst=delta;worstIndex=i;}
                        writer.WriteLine(string.Join(",",new[]{(double)(i/2),arcs[i/2],i%2,probes[i].x,probes[i].z,probes[i].y,heights[i],delta}.Select(v=>v.ToString("F5",CultureInfo.InvariantCulture))));
                    }
                }
                File.WriteAllText(output+"/verified.txt",$"Actual saved near-terrain MeshCollider raycasts against both rails at every published point.\nSamples={probes.Length}\nTerrainChunks={chunks}\nMissingHits={missing}\nTerrainAboveRailOver1cm={buried}\nWorstBurial={worst:F5}\nWorstS={arcs[worstIndex/2]:F5}\n"+(missing==0 && buried==0?"PASS":"NOT ACCEPTED: terrain and visible track require integration repair."));
                EditorApplication.Exit(0);
            }
            catch(Exception error){File.WriteAllText(output+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }
    }
}

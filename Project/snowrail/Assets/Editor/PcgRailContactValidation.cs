using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Raycasts actual persisted near meshes at configured wheel tracks, in translated world coordinates.</summary>
    public static class PcgRailContactValidation
    {
        public static void Run()
        {
            const string output="Library/P1RailContactEvidence"; Directory.CreateDirectory(output);
            var meshes=new List<Mesh>(); GameObject root=null;
            try
            {
                if(!Application.isBatchMode)throw new InvalidOperationException("Use the independent validation project.");
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var presentation=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
                var map=presentation.world.LoadMapData();var source=presentation.world.LoadFinalRail(map);
                var prefab=PcgWorldRailSurface.BuildLocal(presentation,out string reuse);
                root=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
                root.transform.position=source.RootOffset;
                foreach(var chunk in root.GetComponentsInChildren<MapStreamChunk>())
                {
                    var data=MapMeshFile.Read(Path.Combine(Application.streamingAssetsPath,"WildernessChunks",chunk.relativeFile));
                    var mesh=new Mesh {name="Contact "+chunk.name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
                    mesh.vertices=data.vertices;mesh.triangles=data.triangles;mesh.RecalculateBounds();meshes.Add(mesh);
                    chunk.gameObject.AddComponent<MeshCollider>().sharedMesh=mesh;
                }
                Physics.SyncTransforms();int samples=0,centerChecks=0;float maxHeightError=0;
                foreach(var curve in source.Curves)
                {
                    var points=new Vector3[curve.p.Length/3];
                    for(int i=0;i<points.Length;i++)points[i]=new Vector3(curve.p[i*3],curve.p[i*3+1],curve.p[i*3+2]);
                    // Test vertices and segment midpoints, covering every generated seam and the full route.
                    for(int i=0;i<points.Length;i++)
                    for(int mode=0;mode<(i==points.Length-1?1:2);mode++)
                    {
                        var position=mode==0?points[i]:(points[i]+points[i+1])*.5f;
                        var forward=mode==0?points[Math.Min(points.Length-1,i+1)]-points[Math.Max(0,i-1)]:points[i+1]-points[i];
                        var side=Vector3.Cross(Vector3.up,forward).normalized;
                        // End-cap edges are numerically ambiguous to rays: sample a fraction inward.
                        if(i==0&&mode==0)position=Vector3.Lerp(points[0],points[1],.001f);
                        if(i==points.Length-1)position=Vector3.Lerp(points[i],points[i-1],.001f);
                        foreach(int sign in new[]{-1,1})
                        {
                            var wheel=position+side*(sign*presentation.railSurface.train.gauge*.5f)+Vector3.up*source.RailTopOffset;
                            if(!Physics.Raycast(wheel+Vector3.up*.25f,Vector3.down,out var hit,.5f))
                                throw new InvalidOperationException($"Missing rail under wheel: point={i}, mode={mode}, side={sign}, position={wheel}");
                            float error=Mathf.Abs(hit.point.y-wheel.y);maxHeightError=Mathf.Max(maxHeightError,error);
                            if(error>.003f || hit.normal.y<.8f)throw new InvalidOperationException($"Wheel/rail height mismatch: point={i}, side={sign}, error={error}");
                            samples++;
                        }
                        var center=position+Vector3.up*source.RailTopOffset;
                        if(Physics.Raycast(center+Vector3.up*.25f,Vector3.down,out var middle,.5f) && middle.point.y>center.y-.025f)
                            throw new InvalidOperationException("Visible steel intrudes into the gap between rails at point "+i);
                        centerChecks++;
                    }
                }
                File.WriteAllText(output+"/verified.txt",$"PASS: actual persisted near meshes raycast under both configured wheel tracks, at every source knot and midpoint, with actual world root offset; center gap excludes steel.\nWheelSamples={samples}\nCenterChecks={centerChecks}\nMaximumHeightError={maxHeightError:F6}\nGauge={presentation.railSurface.train.gauge}\nPHash={source.File.pHash}\nStatic rail contact only; not wheel flange, bridge support or real-time train acceptance.\n"+reuse);
                EditorApplication.Exit(0);
            }
            catch(Exception error){File.WriteAllText(output+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
            finally{if(root)Object.DestroyImmediate(root);foreach(var mesh in meshes)if(mesh)Object.DestroyImmediate(mesh);}
        }
    }
}

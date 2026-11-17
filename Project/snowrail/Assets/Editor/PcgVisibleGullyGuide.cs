using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Snowrail.ArtTools
{
    public static class PcgVisibleGullyGuide
    {
        [Serializable] sealed class Node{public string id;public int face;public float[] pixel;public Vector3 point;public float targetHeight,cutDepth,halfWidth;}
        [Serializable] sealed class Guide{public string cropSha256;public Node[] nodes;}
        [Serializable] sealed class Report{public int nodes;public float maxHitDistance,maxPixelError,maxPlaneError;public string scope;}
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("P1_GULLY_GUIDE");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent graphics review required");
                var guide=JsonUtility.FromJson<Guide>(File.ReadAllText(Path.Combine(output,"guide.json")));
                string crop=Path.Combine(output,"../ds-e7/after/crop.bin");
                if(!PcgGenerationFingerprint.HashFile(crop).Equals(guide.cropSha256,StringComparison.OrdinalIgnoreCase))throw new Exception("Guide crop identity mismatch");
                var scene=EditorSceneManager.OpenScene("Assets/LocalSandboxCache/DSReview/RidgeE9P/RidgeE9PReview.unity");
                var roots=scene.GetRootGameObjects();var land=roots.Single(g=>g.GetComponent<MeshFilter>()&&g.name=="E7 reference");
                foreach(var g in roots.Where(g=>g.GetComponent<MeshFilter>()))g.SetActive(g==land);
                var camera=roots.Select(g=>g.GetComponent<Camera>()).Single(c=>c&&c.name.StartsWith("Window 03"));
                camera.aspect=1280f/720;
                var collider=land.GetComponent<MeshCollider>();Physics.SyncTransforms();
                var mesh=collider.sharedMesh;var vertices=mesh.vertices;var indices=mesh.triangles;
                var report=new Report{scope="Independent Python ray-picks compared to actual persisted E7 MeshCollider and Window03 Camera. Control lines only, no terrain edit or scene save."};
                foreach(var n in guide.nodes){
                    var screen=new Vector3((n.pixel[0]+.5f)/1280,1-(n.pixel[1]+.5f)/720,0);
                    if(!collider.Raycast(camera.ViewportPointToRay(screen),out var hit,950))throw new Exception("Missing visible slope "+n.id);
                    float delta=Vector3.Distance(hit.point,n.point);
                    var p=camera.WorldToViewportPoint(n.point);
                    float pixels=Vector2.Distance(new Vector2(p.x*1280,(1-p.y)*720),new Vector2(n.pixel[0]+.5f,n.pixel[1]+.5f));
                    // Python groups first/second triangles; Unity interleaves them.
                    int pairs=indices.Length/6,index=(2*(n.face%pairs)+n.face/pairs)*3;
                    var a=vertices[indices[index]];var b=vertices[indices[index+1]];var c=vertices[indices[index+2]];
                    float plane=Mathf.Abs(Vector3.Dot(n.point-a,Vector3.Cross(b-a,c-a).normalized));
                    report.maxPlaneError=Mathf.Max(report.maxPlaneError,plane);
                    if(plane>.0003f||pixels>.05f)throw new Exception("Guide source triangle/projection mismatch "+n.id+" "+plane+" "+pixels);
                    // PhysX cooked collision can differ from the source triangle.
                    // Record rather than conceal that discrepancy.
                    if(n.halfWidth<=0||n.cutDepth<0||Mathf.Abs(n.targetHeight-(n.point.y-n.cutDepth))>.001f)throw new Exception("Invalid depth "+n.id);
                    report.nodes++;report.maxHitDistance=Mathf.Max(report.maxHitDistance,delta);report.maxPixelError=Mathf.Max(report.maxPixelError,pixels);
                }
                PcgShoreSurfaceReview.Capture(camera,Path.Combine(output,"unity-base.png"));
                File.WriteAllText(Path.Combine(output,"unity-source-check.json"),JsonUtility.ToJson(report,true));EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}

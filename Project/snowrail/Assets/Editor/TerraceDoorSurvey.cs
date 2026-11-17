using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace Snowrail.ArtTools
{
    public static class TerraceDoorSurvey
    {
        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects);
            var root = new GameObject("Module survey");
            var lines = new List<string> { "module,x,y,z,u,v" };
            int n=0;
            foreach(int index in new[]{0,2,5,3,1,6,8})
            {
                string key="dwelling"+index;
                var obj=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(TerraceTownReview.Root+"/Modules/"+key+".prefab"),root.transform);
                foreach(var f in obj.GetComponentsInChildren<MeshFilter>())
                {
                    var mesh=f.sharedMesh;
                    for(int i=0;i<mesh.vertexCount;i++)
                    {
                        var p=obj.transform.InverseTransformPoint(f.transform.TransformPoint(mesh.vertices[i]));
                        var uv=mesh.uv[i]; lines.Add(FormattableString.Invariant($"{key},{p.x},{p.y},{p.z},{uv.x},{uv.y}"));
                    }
                }
                obj.transform.position=new Vector3(n++*4,0,0);
            }
            Directory.CreateDirectory(TerraceTownReview.ReviewOutput);
            File.WriteAllLines(Path.Combine(TerraceTownReview.ReviewOutput,"module-vertices.csv"),lines);
            TerraceTownReview.Capture(root.transform,new Vector3(12,1,0),10,"modules-front.png",-36);
            TerraceTownReview.Capture(root.transform,new Vector3(12,1,0),10,"modules-back.png",144);
        }
    }
}

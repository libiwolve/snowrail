using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class ValleyWindowProbe
    {
        public static void Inspect(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台取景。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var view=Object.FindObjectOfType<RegionAtlasView>();
            var edge=plan.railNetwork.edges.Single(e=>e.id=="edge-8");float arc=140;
            var front=AtlasRailGeometry.At(edge.points,arc-.6f);var back=AtlasRailGeometry.At(edge.points,arc+.6f);
            var camera=view.windowCamera;camera.aspect=16f/9;RegionAtlasView.WindowPose((front+back)*.5f,Quaternion.LookRotation(front-back),out var eye,out var look);
            camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look));
            var notes=new List<string>{"camera="+camera.transform.position+" near="+camera.nearClipPlane+" far="+camera.farClipPlane};
            var pixels=new[]{new Vector2(250,400),new Vector2(450,400),new Vector2(650,500),new Vector2(400,550)};
            foreach(var pixel in pixels){
                var ray=camera.ViewportPointToRay(new Vector3(pixel.x/1920f,1-pixel.y/1080f,0));float nearest=float.PositiveInfinity;MeshFilter hit=null;Vector3 normal=default;
                foreach(var f in Object.FindObjectsOfType<MeshFilter>()){
                    var renderer=f.GetComponent<Renderer>();if(!renderer||!renderer.enabled||!f.gameObject.activeInHierarchy||(camera.cullingMask&(1<<f.gameObject.layer))==0||!renderer.bounds.IntersectRay(ray))continue;
                    var v=f.sharedMesh.vertices;var triangles=f.sharedMesh.triangles;var matrix=f.transform.localToWorldMatrix;
                    for(int i=0;i<triangles.Length;i+=3){
                        var a=matrix.MultiplyPoint3x4(v[triangles[i]]);var b=matrix.MultiplyPoint3x4(v[triangles[i+1]]);var c=matrix.MultiplyPoint3x4(v[triangles[i+2]]);
                        var ab=b-a;var ac=c-a;var h=Vector3.Cross(ray.direction,ac);float det=Vector3.Dot(ab,h);if(Mathf.Abs(det)<.000001f)continue;
                        var s=ray.origin-a;float u=Vector3.Dot(s,h)/det;if(u<0||u>1)continue;
                        var q=Vector3.Cross(s,ab);float v2=Vector3.Dot(ray.direction,q)/det;if(v2<0||u+v2>1)continue;
                        float t=Vector3.Dot(ac,q)/det;if(t<0||t>=nearest)continue;
                        nearest=t;hit=f;normal=Vector3.Cross(ab,ac).normalized;
                    }
                }
                if(hit){var pos=ray.GetPoint(nearest);plan.Coordinates(pos,out int ri,out int col,out int row);
                    notes.Add($"pixel={pixel} object={hit.name} root={hit.transform.parent.name} point={pos:F5} normal={normal} region={ri} cell={col},{row} material={hit.GetComponent<Renderer>().sharedMaterial.name}");}
            }
            File.WriteAllLines("../../美术/地区远征-高地到河谷/window-probe.txt",notes);Debug.Log("VALLEY_WINDOW_PROBED "+string.Join("; ",notes));
        }
    }
}

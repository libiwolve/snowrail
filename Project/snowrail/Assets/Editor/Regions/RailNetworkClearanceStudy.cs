using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class RailNetworkClearanceStudy
    {
        public static void Inspect(){
            string output=RailNetworkCandidate.Output()+"/junctions";
            EditorSceneManager.OpenScene(File.ReadAllText(RailNetworkCandidate.Output()+"/candidate.txt").Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var field=new RegionAtlasField(plan,world.profile);var edge=plan.railNetwork.edges.Single(e=>e.id=="edge-13");
            var line=AtlasNetworkNavigation.Orient(edge,"633931,11153,294000");
            var journey=Object.FindObjectOfType<RegionAtlasJourney>();var notes=new List<string>();var root=new GameObject("雪台余量取景");
            using(var lease=new PcgGenerationAssetLease(world.profile)){
                plan.Coordinates(line[0],out int region,out _,out _);
                var data=field.Generate(region);var build=RegionAtlasVisuals.Build(plan,world.profile,data,field,root.transform);while(build.MoveNext()){}
                var colliders=new List<MeshCollider>();
                foreach(var f in root.GetComponentsInChildren<MeshFilter>()){
                    if(!f.sharedMesh)continue;
                    var col=f.gameObject.AddComponent<MeshCollider>();col.sharedMesh=f.sharedMesh;colliders.Add(col);
                }
                for(int i=0;i<journey.cars.Length;i++){
                    float arc=12-i*journey.spacing;var front=AtlasRailGeometry.At(line,arc+journey.bogieHalf);var back=AtlasRailGeometry.At(line,arc-journey.bogieHalf);
                    journey.cars[i].SetPositionAndRotation((front+back)*.5f,Quaternion.LookRotation(front-back));
                }
                var camera=Camera.main;camera.cullingMask&=~(1<<31);RegionSceneCapture.Frame(camera,journey.cars[1].position,14);
                Physics.SyncTransforms();Physics.queriesHitBackfaces=true;
                foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>().Concat(journey.GetComponentsInChildren<MeshRenderer>())){
                    if(!renderer.name.StartsWith("雪地")&&renderer.name!="Body")continue;
                    var mat=renderer.sharedMaterial;notes.Add($"material {renderer.name} {mat.name} shader={mat.shader.name} queue={mat.renderQueue} zwrite={(mat.HasProperty("_ZWrite")?mat.GetFloat("_ZWrite"):-1)} ztest={(mat.HasProperty("_ZTest")?mat.GetFloat("_ZTest"):-1)}");
                }
                notes.Add($"camera near={camera.nearClipPlane} far={camera.farClipPlane} position={camera.transform.position}");
                foreach(var car in journey.cars){
                    foreach(float x in new[]{-.33f,0,.33f})foreach(float z in new[]{-.7f,0,.7f}){
                        var roof=car.TransformPoint(new Vector3(x,.755f,z));var ray=new Ray(roof+Vector3.up*100,Vector3.down);
                        foreach(var collider in colliders)if(collider.Raycast(ray,out var hit,200)&&hit.point.y>car.position.y-.1f)notes.Add($"vertical {car.name} root={car.position} roof={roof} mesh={collider.name} parent={collider.transform.parent.name} hit={hit.point}");
                        var viewRay=camera.ViewportPointToRay(camera.WorldToViewportPoint(roof));float dist=Vector3.Dot(roof-viewRay.origin,viewRay.direction);
                        foreach(var collider in colliders)if(collider.Raycast(viewRay,out var hit,dist))notes.Add($"view {car.name} root={car.position} roof={roof} mesh={collider.name} parent={collider.transform.parent.name} hit={hit.point}");
                    }
                }
                for(float arc=1;arc<24;arc+=.25f){
                    var p=AtlasRailGeometry.At(line,arc);var tangent=AtlasRailGeometry.At(line,arc+.1f)-AtlasRailGeometry.At(line,arc-.1f);var right=Vector3.Cross(Vector3.up,tangent.normalized);
                    foreach(float lateral in new[]{-.7f,-.35f,0,.35f,.7f}){
                        var q=p+right*lateral;plan.Coordinates(q,out int ri,out int c,out int r);var cell=field.Sample(ri,c,r);
                        if(cell.height>p.y-.05f)notes.Add($"body arc={arc} side={lateral} rail={p} cell={c},{r} height={cell.height} site={cell.siteId} trace={cell.traceId}");
                    }
                }
                RegionSceneCapture.Capture(camera,output+"/clearance-reproduction.png");
                foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>())if(renderer.name.StartsWith("雪地")||renderer.name.StartsWith("山体"))renderer.enabled=false;
                RegionSceneCapture.Capture(camera,output+"/clearance-no-terrain.png");
                foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>())if(renderer.name.StartsWith("雪地")||renderer.name.StartsWith("山体"))renderer.enabled=true;
                var diagnostic=new Material(Shader.Find("Universal Render Pipeline/Unlit"));diagnostic.color=Color.magenta;diagnostic.SetColor("_BaseColor",Color.magenta);
                foreach(var renderer in journey.GetComponentsInChildren<MeshRenderer>())renderer.sharedMaterial=diagnostic;
                RegionSceneCapture.Capture(camera,output+"/clearance-colored-body.png");
                foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>())if(renderer.name.StartsWith("雪地")||renderer.name.StartsWith("山体"))renderer.enabled=false;
                RegionSceneCapture.Capture(camera,output+"/clearance-colored-no-terrain.png");
                Object.DestroyImmediate(diagnostic);
                File.WriteAllLines(output+"/clearance-probe.txt",notes);
                foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>())owner.transient=false;
            }
            Debug.Log("CLEARANCE_PROBE_DONE "+notes.Count);
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgRiverCrossingView
    {
        const string Folder="Assets/LocalSandboxCache/RiverCrossingView";
        [Serializable] sealed class Shot{public int crossing;public float arc,maxBankChange;public Vector3 worstBankPoint,eye,target;public int existingMeshes;}
        [Serializable] sealed class Report{public string scope;public Shot[] shots;}
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("P1_RIVER_CROSSING_VIEW");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||Directory.Exists(Folder)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("New independent review required.");
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                var config=AssetDatabase.LoadAssetAtPath<PcgTerrainSurfaceProfile>("Assets/LocalSandboxCache/RiverForestReview/RiverWithShoreOverview.asset");
                if(config.world!=p.world||!config.continuousRivers)throw new Exception("Missing river configuration");
                var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);
                var spans=PcgBridgeInput.Read(p.world,rail,out _).crossings;
                var curve=rail.Curves.Single();var pts=new Vector3[curve.p.Length/3];
                for(int i=0;i<pts.Length;i++)pts[i]=new Vector3(curve.p[i*3],curve.p[i*3+1],curve.p[i*3+2])-rail.RootOffset;
                var spline=new TrainRailSpline(pts,curve.step,1,0,0,0);
                var surfaces=new[]{new MapProtectedSurface(map,p.sharedSurface),new MapProtectedSurface(map,config)};
                EditorSceneManager.OpenScene(PcgLandmarkScene.ScenePath);
                var actual=Object.FindObjectsOfType<MapStreamChunk>().Where(c=>c.relativeFile.StartsWith("P1Engineering/")||c.relativeFile.StartsWith("P1RailSurfaceLocal/")).ToArray();
                if(actual.Any(c=>c.transform.localToWorldMatrix!=Matrix4x4.identity))throw new Exception("Review needs explicit engineering transform support");
                var files=actual.Select(c=>(file:c.relativeFile,bounds:c.WorldBounds)).ToArray();
                var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
                var light=new GameObject("Reference sun").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.3f;light.transform.rotation=Quaternion.Euler(38,-45,0);
                RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.36f,.36f,.36f);
                var camera=new GameObject("Bank contact camera").AddComponent<Camera>();camera.orthographic=true;camera.orthographicSize=10;camera.aspect=1280f/720;camera.farClipPlane=1000;
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.67f,.75f,.80f);
                var report=new Report{scope="Two actual declared crossings, four endpoints. Existing streamed rail/engineering payloads, locally generated old/new terrain and shared top normals. No world regeneration, no bridge or rail generation, no daily scene save, no visual structural acceptance from hashes alone.",shots=new Shot[4]};
                GameObject previous=null;int shot=0;
                foreach(int id in new[]{0,5})
                foreach(float arc in new[]{spans[id].sStart,spans[id].sEnd})
                {
                    if(previous)previous.SetActive(false);
                    var root=new GameObject("Crossing "+id+" endpoint "+shot);previous=root;
                    Vector3 center=spline.PositionAt(arc),side=PcgBridgeGeometry.Side(spline,arc),forward=Vector3.Cross(side,Vector3.up);
                    var record=report.shots[shot]=new Shot{crossing=id,arc=arc};
                    for(int a=-8;a<=8;a++)for(int b=-10;b<=10;b++){
                        float s=spline.Clamp(arc+a*.5f);var point=spline.PositionAt(s)+PcgBridgeGeometry.Side(spline,s)*(b*.5f);
                        if(surfaces[0].TrySample(point.x,point.z,out float old)&&surfaces[1].TrySample(point.x,point.z,out float next)){
                            float change=Mathf.Abs(old-next);if(change>record.maxBankChange){record.maxBankChange=change;record.worstBankPoint=new Vector3(point.x,next,point.z);}
                        }
                    }
                    if(record.maxBankChange>0)center=(center+record.worstBankPoint)*.5f;
                    foreach(var f in files.Where(f=>f.bounds.SqrDistance(center)<35*35)){
                        var data=MapMeshFile.Read(Path.Combine(Application.streamingAssetsPath,"WildernessChunks",f.file));
                        var mesh=new Mesh{name="Existing"+shot+"-"+Path.GetFileNameWithoutExtension(f.file),indexFormat=IndexFormat.UInt32};
                        mesh.vertices=data.vertices;mesh.normals=data.normals;mesh.colors32=data.colors;mesh.uv=data.uv;mesh.triangles=data.triangles;mesh.RecalculateBounds();
                        Place(root,mesh,p.railSurface.material);record.existingMeshes++;
                    }
                    var cell=PcgWorldTerrainGeometry.SampleCell(map,center.x,center.z);
                    int col=Mathf.Clamp(cell.Index%map.Cols-24,0,map.Cols-48),row=Mathf.Clamp(cell.Index/map.Cols-24,0,map.Rows-48);
                    record.eye=center+side*18-forward*12+Vector3.up*16;record.target=center;
                    camera.transform.position=record.eye;camera.transform.LookAt(center);
                    GameObject land=null;
                    for(int arm=0;arm<2;arm++){
                        if(land)land.SetActive(false);
                        var mesh=PcgProtectedTerrainGeometry.Detail(surfaces[arm],col,row,48,map.MinHeight-5,"Terrain"+shot+"-"+arm);
                        PcgTerrainMeshAppearance.Apply(mesh,map,p);new PcgTerrainNormalField(new[]{mesh}).Apply(mesh);PcgTerrainMeshAppearance.Compact(mesh);
                        land=Place(root,mesh,p.terrainMaterial);
                        PcgShoreSurfaceReview.Capture(camera,Path.Combine(output,"contact-"+shot+"-"+(arm==0?"old":"river")+".png"));
                    }
                    shot++;
                }
                AssetDatabase.SaveAssets();if(!EditorSceneManager.SaveScene(scene,Folder+"/RiverCrossingView.unity"))throw new Exception("Save failed");
                File.WriteAllText(Path.Combine(output,"views.json"),JsonUtility.ToJson(report,true));EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
        static GameObject Place(GameObject root,Mesh mesh,Material material){
            AssetDatabase.CreateAsset(mesh,Folder+"/"+mesh.name+".asset");
            var go=new GameObject(mesh.name);go.transform.SetParent(root.transform,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=material;return go;
        }
    }
}

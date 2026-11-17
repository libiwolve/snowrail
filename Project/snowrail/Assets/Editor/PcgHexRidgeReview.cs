using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools
{
    public static class PcgHexRidgeReview
    {
        const string Folder="Assets/LocalSandboxCache/G1cHexRidgeV2";
        [Serializable]sealed class Pose{public float arc;public Vector3 eye,side;}
        [Serializable]sealed class Input{public string revision,sha,patch;public Pose[] views;}
        public static void Run(){
            string output=Environment.GetEnvironmentVariable("P1_HEX_RIDGE");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||Directory.Exists(Folder))throw new Exception("Fresh independent output required");
                var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var input=JsonUtility.FromJson<Input>(File.ReadAllText(Path.Combine(output,"input.json")));
                var fn=Path.Combine(output,"g1c-window.bin");
                if(!PcgGenerationFingerprint.HashFile(fn).Equals(input.sha,StringComparison.OrdinalIgnoreCase))throw new Exception("Crop changed");
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                if(p.world.mapSource.Revision!=input.revision)throw new Exception("Wrong P1 baseline");
                var map=p.world.LoadMapData();p.world.LoadFinalRail(map);
                var delta=new Dictionary<int,float>();
                using(var b=new BinaryReader(File.OpenRead(fn))){
                    if(b.ReadInt32()!=map.Cols)throw new Exception("Grid changed");int x=b.ReadInt32(),z=b.ReadInt32(),w=b.ReadInt32(),h=b.ReadInt32();
                    if(b.ReadInt32()!=1)throw new Exception("Crop format");
                    for(int r=z;r<z+h;r++)for(int c=x;c<x+w;c++){
                        int id=b.ReadInt32();float px=b.ReadSingle(),pz=b.ReadSingle(),baseline=b.ReadSingle(),patched=b.ReadSingle();bool water=b.ReadBoolean();
                        var cell=map.Cells[id];if(id!=r*map.Cols+c||Math.Abs(cell.X-px)>.001f||Math.Abs(cell.Z-pz)>.001f||Math.Abs(cell.Height-baseline)>.00002f||cell.HasWater!=water)throw new Exception("Wrong baseline cell "+id);
                        if(patched!=baseline)delta.Add(id,patched-baseline);
                    }
                    if(b.BaseStream.Position!=b.BaseStream.Length||delta.Count!=10248)throw new Exception("Incomplete patch");
                }
                var source=AssetDatabase.LoadAssetAtPath<PcgTerrainSurfaceProfile>(PcgNaturalWaterWorld.Folder+"/NaturalWaterSurface.asset");
                var common=new MapProtectedSurface(map,source,delta);
                
                Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
                var study=new GameObject("G1c - select terrain style").AddComponent<PcgHexRidgeStudy>();
                var names=new[]{"Platform","Facets","Continuous"};
                study.recipes=new PcgTerrainSurfaceProfile[3];study.terrain=new GameObject[3];
                var mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="RidgeSnowClay"};mat.SetColor("_BaseColor",new Color(.78f,.83f,.86f));mat.SetFloat("_Smoothness",0);
                AssetDatabase.CreateAsset(mat,Folder+"/RidgeSnowClay.mat");
                var sun=new GameObject("Winter side light").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.35f;sun.transform.rotation=Quaternion.Euler(34,-46,0);
                RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.36f,.39f,.42f);
                var cam=new GameObject("Same camera for all treatments").AddComponent<Camera>();cam.aspect=16f/9;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.56f,.66f,.73f);cam.nearClipPlane=.06f;cam.farClipPlane=950;
                for(int i=0;i<3;i++){
                    var recipe=Object.Instantiate(AssetDatabase.LoadAssetAtPath<PcgTerrainSurfaceProfile>(PcgNaturalWaterWorld.Folder+"/NaturalWaterSurface.asset"));recipe.name=names[i];recipe.hexFaceBias=new[]{1f,.42f,0f}[i];recipe.maxHexCornerOffset=new[]{64f,.14f,0f}[i];
                    AssetDatabase.CreateAsset(recipe,Folder+"/"+recipe.name+".asset");
                    var ground=common.WithHexStyle(recipe);
                    var holder=new GameObject(names[i]);holder.transform.SetParent(study.transform,false);study.terrain[i]=holder;study.recipes[i]=recipe;
                    // The bounded diagnostic crop is not a replacement world or a signed new train route.
                    for(int r=285;r<445;r+=32)for(int c=915;c<1139;c+=32){
                        var mesh=PcgProtectedTerrainGeometry.Detail(ground,c,r,32,map.MinHeight-2,names[i]+r+"_"+c);
                        var normals=new PcgTerrainNormalField(new[]{mesh});normals.Apply(mesh);PcgTerrainMeshAppearance.Compact(mesh);
                        AssetDatabase.CreateAsset(mesh,Folder+"/"+mesh.name+".asset");
                        var obj=new GameObject(mesh.name);obj.transform.SetParent(holder.transform,false);obj.AddComponent<MeshFilter>().sharedMesh=mesh;obj.AddComponent<MeshRenderer>().sharedMaterial=mat;
                    }
                    holder.SetActive(false);
                }
                void SetPose(int k){
                    cam.orthographic=k<2;
                    if(k<2){
                        var point=k==0?new Vector3(1803,12,570):new Vector3(1832,18,592);
                        var axis=new Vector3(.48f,k==0?1.58f:.84f,-.88f).normalized;cam.transform.SetPositionAndRotation(point+axis*220,Quaternion.LookRotation(-axis));
                        cam.orthographicSize=k==0?78:24;
                    }else{var pose=input.views[k-2];cam.transform.SetPositionAndRotation(pose.eye,Quaternion.LookRotation(pose.side,Vector3.up));cam.fieldOfView=Camera.HorizontalToVerticalFieldOfView(86,cam.aspect);}
                }
                for(int i=0;i<3;i++){study.Show(i);for(int k=0;k<5;k++){SetPose(k);PcgShoreSurfaceReview.Capture(cam,Path.Combine(output,names[i]+"-"+k+".png"));}}
                study.Show(1);SetPose(1);AssetDatabase.SaveAssets();string path=Folder+"/EastRidge.unity";
                if(!EditorSceneManager.SaveScene(scene,path))throw new IOException("Cannot save");
                EditorSceneManager.OpenScene(path);var reopened=Object.FindObjectOfType<PcgHexRidgeStudy>();
                if(!reopened||!reopened.terrain[1].activeSelf||reopened.terrain.Count(g=>g.activeSelf)!=1||reopened.terrain.Any(g=>g.GetComponentsInChildren<MeshFilter>(true).Length!=35)||reopened.recipes.Any(v=>!v))throw new IOException("Cannot reopen comparison");
                File.WriteAllText(Path.Combine(output,"verified.txt"),$"Reopened {path}; 3 terrain treatments of the same c76 + G1c heights, 35 chunks each, 5 matched views. 10248 nonzero height offsets checked against signed baseline, water and actual placement protection. Facets: bias .42 with each free corner shift capped .14m, newly introduced dry-to-dry edge gap at most .28m. Camera views static; not a re-signed railway, runnable journey or portable package.");EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}


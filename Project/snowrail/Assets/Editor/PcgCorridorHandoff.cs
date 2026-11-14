using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Disposable, writable review scene for the artist's connected Editor. The
// delivered scene uses only standard Unity components; this script is not copied.
public static class PcgCorridorHandoff
{
    [Serializable] sealed class Pose {public float arc;public Vector3 eye,side;}
    [Serializable] sealed class Input {public Pose[] views;public string cropSha256;}
    public static void Build()
    {
        string window=Environment.GetEnvironmentVariable("P1_HANDOFF_WINDOW");
        string candidate=Environment.GetEnvironmentVariable("P1_HANDOFF_CANDIDATE")??"e7";
        string reference=Environment.GetEnvironmentVariable("P1_HANDOFF_REFERENCE")??"e3";
        try
        {
            if(!Application.isBatchMode||string.IsNullOrEmpty(window)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent Editor and archived crop required.");
            if(!System.Text.RegularExpressions.Regex.IsMatch(candidate,"^(e[0-9]+p?|g[0-9]+v[0-9]+)$")||!System.Text.RegularExpressions.Regex.IsMatch(reference,"^e[0-9]+p?$")||candidate==reference)throw new ArgumentException("Distinct archive versions required.");
            string Folder="Assets/LocalSandboxCache/DSReview/Ridge"+candidate.ToUpperInvariant();
            if(Directory.Exists(Folder))throw new IOException("Refusing to overwrite writable review assets.");
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)throw new Exception("Missing Universal Lit shader.");
            var mat=new Material(shader){name="RidgeClay"};mat.SetColor("_BaseColor",new Color(.55f,.55f,.55f));mat.SetFloat("_Smoothness",0);
            AssetDatabase.CreateAsset(mat,Folder+"/RidgeClay.mat");
            Input input=null;
            foreach(string version in new[]{reference,candidate})
            {
                string source=Path.Combine(window,"ds-"+version,"after");
                var data=JsonUtility.FromJson<Input>(File.ReadAllText(source+"/input.json"));
                if(!Snowrail.ArtTools.PcgGenerationFingerprint.HashFile(source+"/crop.bin").Equals(data.cropSha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Crop identity changed: "+version);
                if(input!=null&&(input.views.Length!=data.views.Length||input.views.Where((p,i)=>JsonUtility.ToJson(p)!=JsonUtility.ToJson(data.views[i])).Any()))throw new InvalidDataException("Review camera changed.");
                input=data;var mesh=PcgCorridorWindowReview.MakeMesh(source+"/crop.bin");mesh.name="Ridge"+version.ToUpperInvariant();
                AssetDatabase.CreateAsset(mesh,Folder+"/"+mesh.name+".asset");var land=new GameObject(version.ToUpperInvariant()+(version==candidate?" candidate":" reference"));
                land.AddComponent<MeshFilter>().sharedMesh=mesh;land.AddComponent<MeshRenderer>().sharedMaterial=mat;land.AddComponent<MeshCollider>().sharedMesh=mesh;land.SetActive(version==candidate);
            }
            var light=new GameObject("Reference sun").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.3f;light.transform.rotation=Quaternion.Euler(38,-45,0);
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.36f,.36f,.36f);
            for(int i=0;i<input.views.Length;i++)
            {
                var pose=input.views[i];var cam=new GameObject("Window 0"+(i+1)+" - arc "+pose.arc.ToString("F1",System.Globalization.CultureInfo.InvariantCulture)).AddComponent<Camera>();
                cam.transform.SetPositionAndRotation(pose.eye,Quaternion.LookRotation(pose.side,Vector3.up));cam.fieldOfView=Camera.HorizontalToVerticalFieldOfView(86,1280f/720);cam.nearClipPlane=.06f;cam.farClipPlane=950;
                cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.43f,.52f,.61f);cam.enabled=i==2;
            }
            string path=Folder+"/Ridge"+candidate.ToUpperInvariant()+"Review.unity";AssetDatabase.SaveAssets();if(!EditorSceneManager.SaveScene(scene,path))throw new IOException("Review save failed");
            scene=EditorSceneManager.OpenScene(path);var all=scene.GetRootGameObjects();var lands=all.Where(g=>g.GetComponent<MeshFilter>()).ToArray();
            if(lands.Length!=2||lands.Count(g=>g.activeSelf)!=1||!lands.Single(g=>g.activeSelf).name.StartsWith(candidate.ToUpperInvariant())||lands.Any(g=>!g.GetComponent<MeshCollider>().sharedMesh||g.GetComponent<MeshFilter>().sharedMesh!=g.GetComponent<MeshCollider>().sharedMesh||!g.GetComponent<MeshRenderer>().sharedMaterial))throw new Exception("Review mesh bindings changed on reopen.");
            var cameras=all.Select(g=>g.GetComponent<Camera>()).Where(c=>c).OrderBy(c=>c.name).ToArray();
            if(cameras.Length!=3||!cameras[2].enabled||cameras.Count(c=>c.enabled)!=1)throw new Exception("Bad review camera set.");
            for(int i=0;i<3;i++)if(Vector3.Distance(cameras[i].transform.position,input.views[i].eye)>.001f||Vector3.Angle(cameras[i].transform.forward,input.views[i].side)>.04f)throw new Exception("Review camera pose changed.");
            var deps=AssetDatabase.GetDependencies(path,true);if(deps.Any(p=>p.StartsWith("Assets/")&&!p.StartsWith(Folder+"/")))throw new Exception("Review scene unexpectedly depends on a production asset.");
            if(Environment.GetEnvironmentVariable("P1_HANDOFF_RENDER")=="1")
            {
                if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)throw new Exception("Rendered comparison requires graphics.");
                string output=Path.Combine(window,"ds-"+candidate,"comparison");Directory.CreateDirectory(output);
                var target=RenderTexture.GetTemporary(1280,720,24);
                var previous=RenderTexture.active;
                foreach(var land in lands)
                {
                    foreach(var other in lands)other.SetActive(other==land);
                    foreach(var camera in cameras)
                    {
                        camera.targetTexture=target;camera.aspect=1280f/720;camera.Render();camera.Render();
                        RenderTexture.active=target;
                        var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
                        image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();
                        File.WriteAllBytes(Path.Combine(output,land.name.Split(' ')[0]+"-"+camera.name.Substring(7,2)+".png"),image.EncodeToPNG());
                        UnityEngine.Object.DestroyImmediate(image);camera.targetTexture=null;
                    }
                }
                RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);
                EditorSceneManager.OpenScene(path); // Discard temporary active-state changes.
                File.WriteAllText(Path.Combine(output,"captured.txt"),"Six rendered frames: identical persisted cameras, mesh construction, material and light; one terrain version active per frame. No world generation. Not final-world integration or driving acceptance.");
            }
            File.WriteAllText(Path.Combine(window,"ds-"+candidate+"/handoff-verified.txt"),$"PASS: reopened writable review scene; {candidate} active / {reference} reference inactive; meshes, clay material, colliders and three original camera poses valid. No script component, no game scene dependency. Camera 03 enabled. Rendering and artistic evaluation belong to DS.");EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
